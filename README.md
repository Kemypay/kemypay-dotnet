# KemyPay for .NET

**Get paid in crypto by customers anywhere in the world, and by mobile money where that is how they pay. From your
.NET server, in a few lines, with typed records, async calls and verified webhooks.**

`KemyPay` is the official .NET library of the [KemyPay](https://kemypay.com) API, for your server. It creates payments
with your **secret key** and verifies the webhooks KemyPay sends you. `KemyPay.AspNetCore` adds `AddKemyPay()` and a
one-line webhook endpoint. In the browser, use [kemypay.js](https://docs.kemypay.com/guides/kemypay-js) with your
publishable key.

- **Crypto, worldwide**: stablecoins (USDT, USDC) and major coins on the networks your customers already use. You get
  the deposit address, the exact amount to send and a hosted page.
- **Mobile money**, in the countries where people pay from their phone: the customer approves on their phone.
- **Payment sessions**: one payment, crypto and mobile money, on your own page (kemypay.js) or on the KemyPay hosted
  page, in 38 languages.
- **Idiomatic .NET**: `async` / `await` with `CancellationToken`, immutable records, nullable annotations,
  `IAsyncEnumerable` pagination, `IHttpClientFactory` friendly. .NET 8+ and .NET Standard 2.0.
- **Safe by default**: amounts are strings (checked before sending), reads are retried for you, writes are never sent
  twice, your keys never appear in an exception message.
- **Light**: no dependency on .NET 8 (System.Text.Json only on .NET Standard 2.0).

```csharp
using KemyPay;

var kemypay = new KemyPayClient(Environment.GetEnvironmentVariable("KEMYPAY_SECRET_KEY")!);

// One payment, crypto (worldwide) and mobile money: send the customer to the hosted page
var session = await kemypay.PaymentSessions.CreateAsync(new PaymentSessionCreateOptions
{
    Amount = "49.00",          // always a string
    Currency = "USD",
    Reference = "order-1042",  // idempotent: a retry never creates a second payment
});
return Results.Redirect(session.Url!);
```

> **See it running first:** the [checkout example](#the-checkout-example) (ASP.NET Core minimal API, kemypay.js in the
> page, verified webhooks) runs on your machine in 5 minutes.
>
> **Full documentation:** [docs.kemypay.com](https://docs.kemypay.com).

<p align="center"><img src="https://raw.githubusercontent.com/Kemypay/kemypay-dotnet/main/docs/screenshots/hosted-page-choice.png" alt="KemyPay hosted page: the customer chooses crypto or mobile money" width="720"></p>
<p align="center"><sub>One payment session, two ways to pay: crypto from anywhere, or mobile money. Hosted by KemyPay, in 38 languages.</sub></p>

---

## Contents

- [What you can collect](#what-you-can-collect)
- [Install](#install)
- [Quick start](#quick-start)
  - [Payment sessions (crypto and mobile money)](#1-payment-sessions-crypto-and-mobile-money)
  - [Crypto payments](#2-crypto-payments)
  - [Mobile money](#3-mobile-money)
- [ASP.NET Core](#aspnet-core)
- [The checkout example](#the-checkout-example)
- [Webhooks](#webhooks)
- [Errors](#errors)
- [Retries and idempotency](#retries-and-idempotency)
- [Objects, raw JSON and pagination](#objects-raw-json-and-pagination)
- [Configuration](#configuration)
- [Test mode](#test-mode)
- [Going live](#going-live)
- [Security](#security)
- [API coverage](#api-coverage)
- [Development](#development)
- [Support](#support)

## What you can collect

You price in **your** currency (USD by default, EUR or another one), and the customer pays the way they already pay.

### Crypto, from customers anywhere in the world

Stablecoins and major coins, on the networks people already use. KemyPay converts your price, gives the exact amount
to send (network fee included), the address and a QR code, watches the network and tells you when the money is in.

| Network | Cryptos |
|---|---|
| Tron | USDT, TRX |
| Ethereum | USDC, ETH, USDT |
| Base | USDC, ETH |
| Arbitrum | USDC, ETH, USDT |
| Optimism | USDC, ETH, USDT |
| BNB Chain | BNB, USDT, USDC |
| Polygon | USDC, POL, USDT |
| Solana | USDC, SOL, USDT |
| TON | TON, USDT |
| Bitcoin, Litecoin, Dogecoin | BTC, LTC, DOGE |

This is the catalog: pairs are opened one by one. The pairs open for your key right now come from
`kemypay.CryptoAssets.ListAsync()` (and, inside a session, from kemypay.js): never hard-code them. Crypto is offered
for amounts worth at least 1 USD, in any currency with a daily exchange rate. Details:
[Crypto payments](https://docs.kemypay.com/guides/crypto/overview).

### Mobile money, where that is how people pay

The customer types their phone number and approves the payment on their phone. **12 countries, 24 operators**:

| Country | Operators | Currency |
|---|---|---|
| Benin | MTN, Moov | XOF |
| Cameroon | MTN, Orange | XAF |
| Congo - Brazzaville | MTN, Airtel | XAF |
| Congo - Kinshasa | Vodacom M-Pesa, Orange, Airtel | CDF, USD |
| Côte d'Ivoire | MTN, Orange | XOF |
| Gabon | Airtel, Moov | XAF |
| Kenya | M-Pesa (Safaricom) | KES |
| Rwanda | MTN, Airtel | RWF |
| Senegal | Orange, Free | XOF |
| Sierra Leone | Orange | SLE |
| Uganda | MTN, Airtel | UGX |
| Zambia | MTN, Airtel, Zamtel | ZMW |

Operators open, close and change their limits: the live list, with limits and decimals per operator, is in
[Supported countries](https://docs.kemypay.com/supported-countries/mobile-money) and
`GET /v1/mobile-money/countries`.

## Install

```bash
dotnet add package KemyPay
dotnet add package KemyPay.AspNetCore   # optional: AddKemyPay() and MapKemyPayWebhook()
```

Requires .NET 8 or newer, or any runtime of .NET Standard 2.0 (.NET Framework 4.6.2+, Mono, Unity). A KemyPay
business account: test mode works right away; live payments need a business verified by our team.

Get your keys in **Developers → API keys** of your KemyPay space. Every key comes as a pair:

| Key | Where | Used by |
|---|---|---|
| `sk_test_…` / `sk_live_…` | **Your server only** | this library |
| `pk_test_…` / `pk_live_…` | Web page, mobile app | kemypay.js and the mobile SDKs |

Test keys (`sk_test_…`) work from any IP address, your laptop included. With the IP allowlist turned on, your live
secret key works only from the public IP addresses of your servers. Keep it in an environment variable or a secrets
vault (user secrets, Azure Key Vault…), never in your code or in `appsettings.json`.

## Quick start

```csharp
using KemyPay;

var kemypay = new KemyPayClient(secretKey); // sk_test_… → test mode, sk_live_… → live
```

Create the client once and reuse it: it is thread-safe. Every method is `async` and takes an optional
`CancellationToken`.

### 1. Payment sessions (crypto and mobile money)

A payment session fixes the amount, the currency and your reference, then lets the customer pay **by crypto or mobile
money**, for 15 minutes. By default it offers both; set `Methods` to offer only one.

```csharp
var session = await kemypay.PaymentSessions.CreateAsync(new PaymentSessionCreateOptions
{
    Amount = "49.00",                    // a string in the unit of the currency, never a number
    Currency = "USD",
    Reference = "order-1042",            // your order id: makes the call idempotent
    Description = "Acme Pro, 1 year",    // shown to the customer
    ReturnUrl = "https://acmeshop.example/orders/1042/thanks",
    CancelUrl = "https://acmeshop.example/cart",
    Metadata = new Dictionary<string, string> { ["order_id"] = "1042" }, // returned in the API and the webhooks
    // Methods = new[] { PaymentMethods.Crypto },  // leave out for crypto AND mobile money
});

session.Id;          // "6f1c0c3e-8f0a-4a57-9a0e-1f4c3b2a9d10"
session.Methods;     // ["crypto", "mobile_money"]
session.ExpiresAt;   // "2026-12-22T10:20:00+00:00"
```

Then either:

- **Hosted page** (nothing to build): `Results.Redirect(session.Url!)`. Add `&lang=fr` for another language.
- **Your own page**: send **only** `session.ClientSecret` to the page, and let
  [kemypay.js](https://docs.kemypay.com/guides/kemypay-js) show crypto (address, exact amount, QR code) and mobile
  money with your publishable key.

```csharp
// Safety net next to the webhook: read the session with your secret key, never trust the browser alone
var paid = await kemypay.PaymentSessions.GetAsync(sessionId);
if (paid.IsCompleted && paid.Payment is { IsFullyPaid: true })
{
    // deliver the order (once)
}

await kemypay.PaymentSessions.CancelAsync(sessionId); // only an open session
```

`Payment.Method` is `crypto` or `mobile_money`. For crypto, `Payment.CryptoStatus` is `paid` or `paid_over` when
the full amount arrived; `wrong_amount` (less than asked) and `paid_late` also complete the session, and
`IsFullyPaid` is `false` for them: decide yourself what to deliver. Guide:
[Accept a payment](https://docs.kemypay.com/guides/checkout/accept-a-payment).

### 2. Crypto payments

Direct crypto payments, without a session: you choose the crypto and the network, you get the address and the exact
amount.

```csharp
// The pairs open for your key right now: the only source of truth
foreach (var asset in await kemypay.CryptoAssets.ListAsync())
{
    Console.WriteLine($"{asset.Pair} {asset.Name} ({asset.Decimals} decimals)"); // USDT:TRON Tether USD (TRC-20) (6 decimals)
}

var payment = await kemypay.CryptoPayments.CreateAsync(new CryptoPaymentCreateOptions
{
    Amount = "25.00",                        // in the crypto, as a string: never wei / sun / satoshi
    Currency = "USDT",
    Network = "TRON",
    OrderId = "order-2026-12-20-0001",       // idempotent, used forever
    ExpiresInMinutes = 30,                   // 5 to 1440
    UnderpaidTolerancePercent = "0.5",       // a string, "0" to "5"
});

payment.Address;      // where the customer sends the money
payment.AmountToPay;  // "26.000000" = amount + network fee (paid by the customer)
payment.Memo;         // TON only: ALWAYS show it, a transfer without it cannot be matched
payment.CheckoutUrl;  // or send the customer to the hosted page

payment = await kemypay.CryptoPayments.GetAsync(payment.Id); // with Transfers and History
payment.IsPaid;       // true for "paid" and "paid_over"

await kemypay.CryptoPayments.CancelAsync(payment.Id); // only while nothing was received
```

Guides: [Create a crypto payment](https://docs.kemypay.com/guides/crypto/create-payment),
[statuses](https://docs.kemypay.com/guides/crypto/statuses).

### 3. Mobile money

```csharp
// Ask the customer to pay from their phone; the result arrives by webhook
var collection = await kemypay.MobileMoneyCollections.CreateAsync(new MobileMoneyCollectionCreateOptions
{
    Service = "019a8f2e-4c1b-7d3a-9e55-2b6f0c1d8a47", // your service code
    Amount = "1000",                                  // a string; respect the operator decimals
    Currency = "XAF",
    PhoneNumber = "237670000789",                     // with the country code
    Reference = "order-2026-10-29-0001",              // the same request again returns the same payment
});
collection.Status;     // "processing" (or "pending")

collection = await kemypay.MobileMoneyCollections.GetAsync(collection.Code);
collection.NetAmount;  // credited to the balance of the service once completed

// A payment page to share (WhatsApp, SMS, email): fixed amount, paid once, valid 24 hours
var link = await kemypay.MobileMoneyPaymentLinks.CreateAsync(new MobileMoneyPaymentLinkCreateOptions
{
    Service = "019a8f2e-4c1b-7d3a-9e55-2b6f0c1d8a47",
    Amount = "5000",
    Currency = "XAF",
    Description = "Order 1042: 2 pairs of shoes",
});
Console.WriteLine(link.Url);

await kemypay.MobileMoneyPaymentLinks.DisableAsync(link.Code);
```

Guides: [Collections](https://docs.kemypay.com/guides/collections),
[Payment links](https://docs.kemypay.com/guides/payment-links).

## ASP.NET Core

`KemyPay.AspNetCore` registers `KemyPayClient` as a typed client of `IHttpClientFactory` (pooled connections, no
redirect followed) and maps a verified webhook endpoint in one line.

```csharp
using KemyPay;
using KemyPay.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddKemyPay(builder.Configuration); // section "KemyPay"
var app = builder.Build();

app.MapPost("/checkout", async (KemyPayClient kemypay) =>
{
    var session = await kemypay.PaymentSessions.CreateAsync(new PaymentSessionCreateOptions
    {
        Amount = "49.00", Currency = "USD", Reference = "order-1042",
    });
    return Results.Redirect(session.Url!);
});

app.MapKemyPayWebhook("/webhooks/kemypay", async (evt, http) =>
{
    if (evt.Type == EventTypes.PaymentSessionCompleted)
    {
        var session = evt.AsPaymentSession()!;
        // fulfil session.Reference, once per evt.Id
    }
});

app.Run();
```

Settings (`KemyPayOptions`), with the secrets in environment variables or a vault:

```bash
KemyPay__SecretKey=sk_test_...
KemyPay__WebhookSecret=whsec_...
KemyPay__PublishableKey=pk_test_...   # optional, for your page
```

Or in code: `builder.Services.AddKemyPay(o => o.SecretKey = …)`. `AddKemyPay` returns the `IHttpClientBuilder`, so
you can add your own handlers (logging, proxy). In a controller, `await Request.ReadKemyPayEventAsync(secret)` reads
and verifies the raw body.

## The checkout example

[`examples/Checkout`](examples/Checkout) is a complete one-product shop, **Acme Shop**, in an ASP.NET Core minimal
API: no database, about 200 lines of C#. It runs in test mode.

**What it does**

1. `Program.cs` sets the price **on the server** (`9.00 USD`, or `5000 XAF` as a second example) and creates a
   payment session with your secret key (`KemyPayClient` from `AddKemyPay()`).
2. The page gets only the session's `client_secret` and your publishable key, and lets the customer pay with
   [kemypay.js](https://docs.kemypay.com/guides/kemypay-js): **crypto first** (network, exact amount, address, QR code,
   live status), or **mobile money** (country, operator, phone number, approval on the phone). Or it sends the customer
   to the KemyPay hosted page.
3. The signed `payment_session.completed` webhook (`MapKemyPayWebhook`) marks the order paid, **once**. The thank-you
   page asks the server, never the browser.

**Run it**

```bash
cd examples/Checkout
export KemyPay__SecretKey=sk_test_...
export KemyPay__PublishableKey=pk_test_...
export KemyPay__WebhookSecret=whsec_...        # step 4 of its README
dotnet run --urls http://localhost:4242
```

Open [http://localhost:4242](http://localhost:4242), click **Pay now**, then **Show the payment address**. Step by
step, with test phone numbers and webhooks through a tunnel: [examples/Checkout/README.md](examples/Checkout/README.md).

**Your page, built with kemypay.js** (desktop and phone):

<p align="center"><img src="https://raw.githubusercontent.com/Kemypay/kemypay-dotnet/main/docs/screenshots/example-crypto.png" alt="Acme Shop example: USDT on Tron, exact amount, address and QR code" width="720"></p>
<p align="center"><sub>Crypto: the customer picks a network and a crypto, and gets the exact amount, the address and a QR code. The page follows the payment by itself.</sub></p>

<p align="center"><img src="https://raw.githubusercontent.com/Kemypay/kemypay-dotnet/main/docs/screenshots/example-crypto-mobile.png" alt="The same crypto step on a phone" width="300"></p>
<p align="center"><sub>The same step on a phone (390 px).</sub></p>

<p align="center"><img src="https://raw.githubusercontent.com/Kemypay/kemypay-dotnet/main/docs/screenshots/example-mobile-money.png" alt="Acme Shop example: mobile money with country, operator and phone number" width="720"></p>
<p align="center"><sub>Mobile money, here in XAF: country, operator, phone number. The customer approves on their phone.</sub></p>

<p align="center"><img src="https://raw.githubusercontent.com/Kemypay/kemypay-dotnet/main/docs/screenshots/example-thanks.png" alt="Thank-you page: the order is paid" width="720"></p>
<p align="center"><sub>The thank-you page: the order is confirmed by your server (webhook, and the API as a safety net), never by the browser.</sub></p>

**Or the KemyPay hosted page** (`Results.Redirect(session.Url)`), with nothing to build:

<p align="center"><img src="https://raw.githubusercontent.com/Kemypay/kemypay-dotnet/main/docs/screenshots/hosted-page-crypto.png" alt="Hosted page, crypto step: USDT on Tron, QR code and countdown" width="720"></p>
<p align="center"><sub>Crypto on the hosted page: exact amount, address, QR code, countdown and live status.</sub></p>

<p align="center"><img src="https://raw.githubusercontent.com/Kemypay/kemypay-dotnet/main/docs/screenshots/hosted-page-mobile-money.png" alt="Hosted page, mobile money step: choose your country" width="720"></p>
<p align="center"><sub>Mobile money on the hosted page: the customer picks their country and operator, then approves on their phone.</sub></p>

<sub>Screenshots taken in test mode. The example screenshots use a local stand-in for the API; the address shown is not a real one.</sub>

## Webhooks

KemyPay `POST`s a signed event when a payment moves: `payment_session.*`, `crypto.payment.*`,
`mobile_money.collection.*`. One call verifies the signature (HMAC-SHA256, constant-time comparison) and the age of
the delivery (5 minutes), then gives you a typed event:

```csharp
using KemyPay;

// Without ASP.NET Core helpers: read the RAW body, never a re-serialized JSON
string payload = await new StreamReader(request.Body).ReadToEndAsync();
KemyPayEvent evt;
try
{
    evt = Webhook.ConstructEvent(payload, request.Headers["X-KemyPay-Signature"], webhookSecret);
}
catch (Exception e) when (e is SignatureVerificationException or InvalidWebhookPayloadException)
{
    return Results.BadRequest(); // wrong secret, changed body, or replayed delivery
}

if (!await store.MarkProcessedAsync(evt.Id)) // the same event id on every retry: process each event once
{
    return Results.Ok();
}

switch (evt.Type)
{
    case EventTypes.PaymentSessionCompleted:
        var session = evt.AsPaymentSession()!;      // session.Reference, session.Metadata, session.Payment …
        break;
    case EventTypes.CryptoPaymentPaid:
    case EventTypes.CryptoPaymentPaidOver:
        var payment = evt.AsCryptoPayment()!;       // payment.OrderId, payment.AmountReceived …
        break;
    case EventTypes.MobileMoneyCollectionCompleted:
        var collection = evt.AsMobileMoneyCollection()!;
        break;
}
return Results.Ok(); // answer 2xx fast, then do the slow work
```

- **Check `evt.IsLive`** before delivering a real order: never deliver on a `test` event.
- The secret is the signing secret of the endpoint (**Developers → Webhooks**), or the `webhook_secret` of your mobile
  money service for its own webhooks.
- With ASP.NET Core, `app.MapKemyPayWebhook(...)` does all of the above except the de-duplication, which is yours.
- In your tests, `Webhook.GenerateTestHeader(payload, secret)` builds a valid header.

Guides: [Webhooks](https://docs.kemypay.com/guides/webhooks), [Crypto webhooks](https://docs.kemypay.com/guides/crypto/webhooks).

## Errors

Every failed call throws a `KemyPay.ApiException` with a **stable code** (match on it, never on the message):

```csharp
try
{
    var session = await kemypay.PaymentSessions.CreateAsync(options);
}
catch (IdempotencyException e)
{
    // this reference was already used with a different body
}
catch (InvalidRequestException e) when (e.Code == "VALIDATION_ERROR")
{
    IReadOnlyDictionary<string, string> errors = e.FieldErrors; // field => message, ready for your form
}
catch (RateLimitException e)
{
    await Task.Delay(e.RetryAfter ?? TimeSpan.FromSeconds(5));
}
catch (ApiConnectionException)
{
    // no answer: send the same request again, with the same reference
}
catch (ApiException e)
{
    logger.LogError("{Code} (HTTP {Status}, request {RequestId}): {Message}", e.Code, e.HttpStatus, e.RequestId, e.Message);
}
```

| Exception | HTTP | Typical codes | What to do |
|---|---|---|---|
| `AuthenticationException` | 401 | `AUTHENTICATION_REQUIRED`, `AUTHENTICATION_FAILED`, `PUBLISHABLE_KEY_NOT_ALLOWED` | Check the key and its mode (test or live) |
| `PermissionException` | 403 | `IP_NOT_ALLOWED`, `BUSINESS_ACCOUNT_REQUIRED`, `BUSINESS_NOT_VERIFIED`, `FORBIDDEN`, `ACCOUNT_RESTRICTED` | Add your server IP, use your business keys, wait for the review |
| `NotFoundException` | 404 | `RESOURCE_NOT_FOUND` | Check the id and the key mode |
| `IdempotencyException` | 409 | `IDEMPOTENCY_CONFLICT` | Same body to get the first result, or a new reference |
| `InvalidRequestException` | 400, 409, 422 | `VALIDATION_ERROR`, `PAYMENT_SESSION_CLOSED`, `COUNTRY_NOT_SUPPORTED` | Read `FieldErrors` / `Details` |
| `RateLimitException` | 429 | `RATE_LIMIT_EXCEEDED` | Wait `RetryAfter` |
| `ApiConnectionException` | 0 | `NETWORK_ERROR`, `TIMEOUT` | Retry; for a create, with the same reference |
| `ApiException` | 5xx | `OPERATION_FAILED`, `PRICE_UNAVAILABLE`, `INTERNAL_ERROR`, `API_ERROR` | Try again later, or offer another operator |

`NotFoundException` and `IdempotencyException` are `InvalidRequestException`s: catch them first. Every exception
gives `Code`, `Message`, `Details`, `HttpStatus` and `RequestId` (the `X-Request-ID` of the answer): quote it when
you write to [hi@kemypay.com](mailto:hi@kemypay.com). Wrong arguments (a malformed amount, a publishable key on the
server, an empty id) throw `KemyPayArgumentException` before any call. Webhook errors are
`SignatureVerificationException` and `InvalidWebhookPayloadException`. Catch `KemyPayException` to handle every API
and webhook error. Your own `CancellationToken` always throws `OperationCanceledException`, never an API error.

All codes: [Errors](https://docs.kemypay.com/guides/errors).

## Retries and idempotency

- **Reads (GET) are retried for you** after a network error, a timeout, a 5xx answer or a 429, up to `MaxRetries`
  times (default 2), waiting 0.5 s, 1 s, 2 s… capped by `MaxRetryDelay` (default 8 s). A 429 waits the
  `retry_after` sent by the API; if that is longer than `MaxRetryDelay`, the `RateLimitException` is thrown at once.
- **Writes (POST) are never retried automatically**, so nothing is ever sent twice behind your back. They are safe to
  retry yourself: `Reference` (payment sessions, mobile money) and `OrderId` (crypto) make creation idempotent. The
  same request again returns the **same object** with HTTP 200 instead of 201:

```csharp
var session = await kemypay.PaymentSessions.CreateAsync(options);
session.LastResponse!.IsReplay; // true: an existing session, returned again
```

- Each call carries an `X-Request-ID`. Pass your own to follow a call end to end:
  `await kemypay.PaymentSessions.GetAsync(id, new RequestOptions { RequestId = "checkout-1042-a" })` (8 to 64 letters,
  digits, `-`, `_`).

## Objects, raw JSON and pagination

Every answer becomes an immutable `record` with typed, documented properties, and keeps the raw JSON of the API:

```csharp
payment.AmountToPay;                                 // typed property
payment.Raw.GetProperty("amount_to_pay").GetString(); // raw field, also for fields added after this version
payment.LastResponse!.RequestId;
```

Amounts and dates stay **strings**, exactly as sent by the API (`"26.000000"`, `"2026-12-20T10:30:00+00:00"`): no
floating-point number, no lost decimal. Parse them with `decimal.Parse(value, CultureInfo.InvariantCulture)` when you
need arithmetic.

```csharp
// Page numbers: payment sessions, mobile money payments, payment links
var page = await kemypay.PaymentSessions.ListAsync(new PaymentSessionListOptions { Status = "completed", Limit = 50 });
foreach (var s in page) { /* … */ }
page.Total; page.HasMore; page.NextPage;

// Cursor: crypto payments
var first = await kemypay.CryptoPayments.ListAsync(new CryptoPaymentListOptions { Status = "paid", Limit = 100 });
var next = await kemypay.CryptoPayments.ListAsync(new CryptoPaymentListOptions { Status = "paid", Cursor = first.NextCursor });

// Or everything, page after page (one call per page, only when you reach it)
await foreach (var p in kemypay.CryptoPayments.ListAutoPagingAsync(new CryptoPaymentListOptions { Status = "paid" }))
{
    // …
}
```

## Configuration

```csharp
var kemypay = new KemyPayClient(secretKey, new KemyPayClientOptions
{
    Timeout = TimeSpan.FromSeconds(30),       // per HTTP attempt
    MaxRetries = 2,                           // retries of a read (0 to 10)
    MaxRetryDelay = TimeSpan.FromSeconds(8),  // longest wait between two retries
});

// Your own HttpClient (a typed client of IHttpClientFactory, a proxy, a test handler…): not disposed by KemyPayClient
var kemypay2 = new KemyPayClient(secretKey, httpClient);
```

| Option | Default | |
|---|---|---|
| `ApiBase` | `https://api.kemypay.com/v1` | `https://` only (`http://localhost` accepted for local tests) |
| `Timeout` | 30 s | Applied by the library to each attempt |
| `MaxRetries` / `MaxRetryDelay` | 2 / 8 s | See [Retries](#retries-and-idempotency) |

`kemypay.Mode` is `test` or `live`, from the key. The built-in `HttpClient` never follows redirects and verifies TLS
certificates.

## Test mode

Use your `sk_test_` key (and `pk_test_` in the page): payments, sessions and webhooks behave like live, **without real
money**, and the hosted page shows a "Test mode" banner.

- **Crypto** test payments run on public test networks (Tron Nile, Base Sepolia…) with free test coins: real delays,
  real events. `CryptoAssets.ListAsync()` gives the test network of each pair in `Testnet`.
- **Mobile money** is simulated: the last 3 digits of the phone number choose the result (`789` paid, `049`
  insufficient balance, `129` pending about 60 seconds then paid…). See [Test mode](https://docs.kemypay.com/test-mode).
- **Webhooks without paying**: `POST /v1/webhooks/{code}/test-event` with `{"event": "payment_session.completed"}`
  sends a signed test event to your endpoint.

## Going live

1. Your business is verified by our team; live crypto is opened for your account on request
   ([hi@kemypay.com](mailto:hi@kemypay.com)).
2. Live keys: `sk_live_…` on your server (turn on the IP allowlist with your servers' IP addresses), `pk_live_…` in
   your page.
3. Your `https://` domains in the allowed domains of the live publishable key (if you use kemypay.js).
4. A live webhook endpoint (`payment_session.*`, and `crypto.payment.*` or `mobile_money.collection.*` if you use them)
   and its `whsec_…` on your server. Check `evt.IsLive` before delivering.
5. Orders fulfilled from the webhook, once per event `Id`, never from a redirect alone.

Full checklist: [Go live](https://docs.kemypay.com/guides/checkout/go-live).

## Security

- **The secret key stays on your server.** `KemyPayClient` refuses a publishable key (`pk_…`), and
  `PublishableKey.Check(key)` refuses a secret key before you send a key to a page or an app:

```csharp
var config = new { publishableKey = PublishableKey.Check(options.PublishableKey) };
```

- **The amount comes from your database**, never from the browser.
- **Confirm payments on the server** (webhook + `GetAsync`), never from a redirect alone.
- **Verify every webhook** on the raw body; process each event `Id` once.
- Exception messages never contain a key or a webhook secret (they are masked if the API ever echoes one).

## API coverage

| Service | Methods | API |
|---|---|---|
| `PaymentSessions` | `CreateAsync`, `GetAsync`, `CancelAsync`, `ListAsync`, `ListAutoPagingAsync` | `/payment-sessions` |
| `CryptoAssets` | `ListAsync` | `/crypto/assets` |
| `CryptoPayments` | `CreateAsync`, `GetAsync`, `CancelAsync`, `ListAsync`, `ListAutoPagingAsync` | `/crypto/payments` |
| `MobileMoneyCollections` | `CreateAsync`, `GetAsync`, `ListAsync`, `ListAutoPagingAsync` | `/mobile-money/collections` |
| `MobileMoneyPaymentLinks` | `CreateAsync`, `GetAsync`, `DisableAsync`, `ListAsync`, `ListAutoPagingAsync` | `/mobile-money/payment-links` |
| `Webhook` | `ConstructEvent`, `VerifySignature`, `ComputeSignature`, `GenerateTestHeader` | signed events |

The browser endpoints (`/public/payment-sessions/…`, publishable key) are covered by kemypay.js.

## Development

```bash
dotnet build
dotnet test     # xUnit: no network call, no real key (a fake HttpMessageHandler)
```

## Support

- Documentation: [docs.kemypay.com](https://docs.kemypay.com)
- Email: [hi@kemypay.com](mailto:hi@kemypay.com), with the request id of the call (`e.RequestId`).

## License

MIT, © Kemite Group, LLC. See [LICENSE](LICENSE).
