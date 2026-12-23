using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace KemyPay.AspNetCore
{
    /// <summary>A verified KemyPay webhook endpoint in one line, for minimal APIs.</summary>
    public static class WebhookEndpointExtensions
    {
        /// <summary>Largest webhook body read (1 MiB). KemyPay events are a few kilobytes.</summary>
        public const int MaxBodyBytes = 1024 * 1024;

        /// <summary>
        /// Maps <c>POST {pattern}</c>: reads the RAW body, verifies the <c>X-KemyPay-Signature</c> header with
        /// <see cref="KemyPayOptions.WebhookSecret"/> (HMAC-SHA256, constant-time comparison, 5-minute tolerance), then
        /// calls your handler with the typed event and answers <c>200 {"received":true}</c>. A delivery that cannot be
        /// verified gets <c>400</c> and never reaches your handler. If your handler throws, KemyPay gets a 500 and sends
        /// the event again later.
        /// </summary>
        /// <remarks>
        /// The event <c>Id</c> is the same on every retry: store it and process each event once. Check <c>IsLive</c> before
        /// delivering a real order.
        /// </remarks>
        /// <example>
        /// <code>
        /// app.MapKemyPayWebhook("/webhooks/kemypay", async (evt, http) =&gt;
        /// {
        ///     if (evt.Type == EventTypes.PaymentSessionCompleted) { var session = evt.AsPaymentSession(); /* … */ }
        /// });
        /// </code>
        /// </example>
        public static IEndpointConventionBuilder MapKemyPayWebhook(this IEndpointRouteBuilder endpoints, string pattern, Func<KemyPayEvent, HttpContext, Task> handler)
        {
            if (handler is null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            return endpoints.MapPost(pattern, async (HttpContext http) =>
            {
                var options = http.RequestServices.GetRequiredService<IOptions<KemyPayOptions>>().Value;
                var logger = http.RequestServices.GetService<ILoggerFactory>()?.CreateLogger("KemyPay.Webhooks");
                KemyPayEvent evt;
                try
                {
                    evt = await http.Request.ReadKemyPayEventAsync(options.WebhookSecret, options.WebhookTolerance, http.RequestAborted).ConfigureAwait(false);
                }
                catch (KemyPayException e)
                {
                    logger?.LogWarning("KemyPay webhook refused: {Reason}", e.Message);
                    return Results.Json(new { error = "Invalid KemyPay webhook" }, statusCode: StatusCodes.Status400BadRequest);
                }
                catch (KemyPayArgumentException e)
                {
                    logger?.LogError("KemyPay webhook refused: {Reason} Set KemyPay:WebhookSecret.", e.Message);
                    return Results.Json(new { error = "Webhook secret not configured" }, statusCode: StatusCodes.Status400BadRequest);
                }

                await handler(evt, http).ConfigureAwait(false);
                return Results.Json(new { received = true });
            }).DisableAntiforgery();
        }

        /// <summary>Same as <see cref="MapKemyPayWebhook(IEndpointRouteBuilder, string, Func{KemyPayEvent, HttpContext, Task})"/> with a handler that only needs the event.</summary>
        public static IEndpointConventionBuilder MapKemyPayWebhook(this IEndpointRouteBuilder endpoints, string pattern, Func<KemyPayEvent, Task> handler)
        {
            if (handler is null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            return endpoints.MapKemyPayWebhook(pattern, (evt, _) => handler(evt));
        }

        /// <summary>
        /// Reads the RAW body of a webhook request and verifies it (for controllers, or your own endpoint). Throws
        /// <see cref="SignatureVerificationException"/> or <see cref="InvalidWebhookPayloadException"/>: answer 400.
        /// </summary>
        public static async Task<KemyPayEvent> ReadKemyPayEventAsync(this HttpRequest request, string webhookSecret, TimeSpan? tolerance = null, CancellationToken cancellationToken = default)
        {
            if (request is null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (request.ContentLength > MaxBodyBytes)
            {
                throw new InvalidWebhookPayloadException("The webhook body is too large.");
            }

            using var buffer = new MemoryStream();
            var chunk = new byte[16 * 1024];
            int read;
            while ((read = await request.Body.ReadAsync(chunk.AsMemory(0, chunk.Length), cancellationToken).ConfigureAwait(false)) > 0)
            {
                if (buffer.Length + read > MaxBodyBytes)
                {
                    throw new InvalidWebhookPayloadException("The webhook body is too large.");
                }

                buffer.Write(chunk, 0, read);
            }

            var payload = Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
            var header = request.Headers[Webhook.SignatureHeader].ToString();
            return Webhook.ConstructEvent(payload, header.Length == 0 ? null : header, webhookSecret, tolerance);
        }
    }
}
