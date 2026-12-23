// KemyPay checkout example: a tiny shop in ASP.NET Core (minimal API), using the KemyPay library on the server and
// kemypay.js in the browser.
//
//   POST /api/checkout       creates a payment session with your SECRET key (server side only).
//                            Optional JSON body: { "currency": "USD" | "XAF", "methods": ["crypto"] | ["mobile_money"] }
//   GET  /api/config         the PUBLISHABLE key and the product, for the page
//   GET  /api/orders/{ref}   order status, confirmed by the webhook and by the API (never by the browser)
//   POST /webhooks/kemypay   receives and verifies KemyPay webhooks (MapKemyPayWebhook)
//   GET  /                   the payment page (wwwroot/), which uses kemypay.js with your publishable key
//
// Keys: environment variables KemyPay__SecretKey, KemyPay__PublishableKey, KemyPay__WebhookSecret
// (or `dotnet user-secrets set "KemyPay:SecretKey" "sk_test_…"`). Never in appsettings.json.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using AcmeShop;
using KemyPay;
using KemyPay.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

// KemyPayClient as a typed client of IHttpClientFactory, settings from the "KemyPay" section.
builder.Services.AddKemyPay(builder.Configuration);
builder.Services.AddSingleton<OrderStore>();

var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();

var log = app.Logger;

// What this demo shop sells. The amount is always a string, in the currency's unit.
// The PRICE IS SET HERE, ON THE SERVER: the browser only picks the currency, never the amount.
const string ProductName = "Premium T-shirt";
var prices = new Dictionary<string, string> { ["USD"] = "9.00", ["XAF"] = "5000" }; // both offer crypto AND mobile money
var allowedMethods = new[] { PaymentMethods.Crypto, PaymentMethods.MobileMoney };

app.MapGet("/api/config", (IOptions<KemyPayOptions> options) =>
{
    // The publishable key is public by design: it only works from your allowed domains.
    // PublishableKey.Check() refuses a secret key here, so it can never reach the browser by mistake.
    string publishableKey;
    try
    {
        publishableKey = PublishableKey.Check(options.Value.PublishableKey);
    }
    catch (KemyPayArgumentException e)
    {
        return Results.Json(new { error = "KemyPay:PublishableKey: " + e.Message }, statusCode: 500);
    }

    return Results.Json(new
    {
        publishableKey,
        apiBase = options.Value.ApiBase,
        product = new { name = ProductName, amount = prices["USD"], currency = "USD" },
        prices,
    });
});

app.MapPost("/api/checkout", async (HttpRequest request, KemyPayClient kemypay, OrderStore orders) =>
{
    if (kemypay.IsLive)
    {
        return Results.BadRequest(new { error = "Set KemyPay:SecretKey to your TEST secret key (sk_test_…). This example never uses live keys." });
    }

    var input = await ReadJson(request);
    var currency = input.TryGetProperty("currency", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString()! : "USD";
    if (!prices.ContainsKey(currency))
    {
        return Results.BadRequest(new { error = "Unknown currency. Use one of: " + string.Join(", ", prices.Keys) + "." });
    }

    List<string>? methods = null; // null = crypto AND mobile money (the default)
    if (input.TryGetProperty("methods", out var m) && m.ValueKind != JsonValueKind.Null)
    {
        methods = m.ValueKind == JsonValueKind.Array ? m.EnumerateArray().Select(x => x.GetString() ?? "").ToList() : new List<string>();
        if (methods.Count == 0 || methods.Distinct().Count() != methods.Count || methods.Any(x => !allowedMethods.Contains(x)))
        {
            return Results.BadRequest(new { error = "`methods` must be [\"crypto\"], [\"mobile_money\"] or [\"crypto\", \"mobile_money\"], or be left out." });
        }
    }

    var baseUrl = $"{request.Scheme}://{request.Host}";
    var reference = $"order-{DateTime.UtcNow:yyyyMMddHHmmss}-{Convert.ToHexString(RandomNumberGenerator.GetBytes(3)).ToLowerInvariant()}";
    try
    {
        var session = await kemypay.PaymentSessions.CreateAsync(new PaymentSessionCreateOptions
        {
            Amount = prices[currency],  // a string, from the server
            Currency = currency,
            Description = ProductName,
            Reference = reference,      // makes the call idempotent: a retry with the same body returns the same session
            Methods = methods,
            ReturnUrl = $"{baseUrl}/thanks.html?order={Uri.EscapeDataString(reference)}",
            CancelUrl = $"{baseUrl}/",
            Metadata = new Dictionary<string, string> { ["product"] = ProductName },
        }, cancellationToken: request.HttpContext.RequestAborted);

        orders.Save(new Order(reference, session.Id, "pending", null));

        // Only the client_secret and the hosted page url go to the browser. Never the secret key.
        return Results.Json(new { order = reference, client_secret = session.ClientSecret, url = session.Url, expires_at = session.ExpiresAt });
    }
    catch (ApiException e)
    {
        // Every API error has a stable code, a message and a request id (quote it to support). Never a key.
        log.LogWarning("KemyPay error {Code} (HTTP {Status}, request {RequestId}): {Message}", e.Code, e.HttpStatus, e.RequestId, e.Message);
        return Results.Json(new { error = e.Message, code = e.Code }, statusCode: e.HttpStatus is >= 400 and < 500 ? 400 : 502);
    }
});

app.MapGet("/api/orders/{reference}", async (string reference, KemyPayClient kemypay, OrderStore orders) =>
{
    var order = orders.Find(reference);
    if (order is null)
    {
        return Results.NotFound(new { error = "Unknown order" });
    }

    if (order.Status == "pending")
    {
        // The webhook is the main signal; reading the session with the secret key is the safety net.
        var session = await kemypay.PaymentSessions.GetAsync(order.SessionId);
        if (session.IsCompleted)
        {
            Fulfil(orders, reference, "api");
        }
        else if (session.Status is PaymentSession.StatusExpired or PaymentSession.StatusCancelled)
        {
            orders.Save(order with { Status = session.Status });
        }

        order = orders.Find(reference)!;
    }

    return Results.Json(new { order = order.Reference, status = order.Status, paid_at = order.PaidAt });
});

// One line: reads the RAW body, checks the signature and the age of the delivery (5 minutes), then calls this handler.
// A delivery that cannot be verified gets a 400 and never reaches it.
app.MapKemyPayWebhook("/webhooks/kemypay", (evt, http) =>
{
    var orders = http.RequestServices.GetRequiredService<OrderStore>();
    if (!orders.MarkEventProcessed(evt.Id))
    {
        return Task.CompletedTask; // duplicate delivery, already processed
    }

    var session = evt.AsPaymentSession();
    if (session is null)
    {
        return Task.CompletedTask; // this shop only listens to payment_session.* events
    }

    log.LogInformation("Webhook {Type} ({Mode}) for {Reference}", evt.Type, evt.Mode, session.Reference);
    var order = session.Reference is null ? null : orders.Find(session.Reference);
    switch (evt.Type)
    {
        case EventTypes.PaymentSessionCompleted:
            // Crypto: paid / paid_over = the full amount arrived. wrong_amount (less than asked) and paid_late also
            // complete the session (the money is on your balance): decide yourself, here we only flag it.
            if (session.Payment is { IsFullyPaid: false } payment)
            {
                log.LogWarning("Order {Reference}: crypto payment {Status}. Check the amount received before shipping.", session.Reference, payment.CryptoStatus);
            }

            if (order is not null)
            {
                Fulfil(orders, order.Reference, "webhook");
            }

            break;
        case EventTypes.PaymentSessionExpired:
        case EventTypes.PaymentSessionCancelled:
            if (order is { Status: "pending" })
            {
                orders.Save(order with { Status = session.Status });
            }

            break;
        case EventTypes.PaymentSessionPaymentFailed:
            // A mobile money attempt failed: the session stays open, the customer can try again.
            break;
    }

    return Task.CompletedTask;
});

app.Run();

void Fulfil(OrderStore orders, string reference, string source)
{
    if (orders.MarkPaid(reference))
    {
        log.LogInformation("Order {Reference} paid (confirmed by {Source}). Ship it!", reference, source);
    }
}

static async Task<JsonElement> ReadJson(HttpRequest request)
{
    try
    {
        using var doc = await JsonDocument.ParseAsync(request.Body);
        if (doc.RootElement.ValueKind == JsonValueKind.Object)
        {
            return doc.RootElement.Clone();
        }
    }
    catch (JsonException)
    {
        // an empty or invalid body: use the defaults
    }

    using var empty = JsonDocument.Parse("{}");
    return empty.RootElement.Clone();
}
