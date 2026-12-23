# Changelog

All notable changes to the `KemyPay` and `KemyPay.AspNetCore` packages are listed here. The project follows
[Semantic Versioning](https://semver.org).

## 0.1.0 — 2026-12-23

First version.

- `KemyPayClient` for your server: secret key (`sk_test_` / `sk_live_`), publishable keys refused, https only;
  works with its own `HttpClient` or the one you give (`IHttpClientFactory`).
- Payment sessions: `CreateAsync`, `GetAsync`, `CancelAsync`, `ListAsync`, `ListAutoPagingAsync`.
- Crypto: `CryptoAssets.ListAsync`; `CryptoPayments.CreateAsync`, `GetAsync` (with transfers and history),
  `CancelAsync`, `ListAsync` (cursor), `ListAutoPagingAsync`.
- Mobile money: collections (`CreateAsync`, `GetAsync`, `ListAsync`) and payment links (`CreateAsync`, `GetAsync`,
  `DisableAsync`, `ListAsync`).
- Immutable records with every field documented, raw JSON always available (`Raw`), `LastResponse` (status, request id,
  replay).
- Amounts are decimal strings, checked before sending; numbers sent by the API keep their exact digits.
- Typed exceptions with stable code, details, field errors, HTTP status and request id; keys masked in messages.
- Automatic retries of reads (network errors, timeouts, 5xx, 429) with a growing, capped wait; writes never retried.
- `Webhook.ConstructEvent()`: HMAC-SHA256 signature checked in constant time, 5-minute tolerance, typed events.
- `PublishableKey.Check()`: refuses a secret key before it reaches a page or an app.
- `KemyPay.AspNetCore`: `AddKemyPay()` (typed client of `IHttpClientFactory`, configuration binding) and
  `MapKemyPayWebhook()` (verified webhook endpoint in one line).
- Targets .NET 8 and .NET Standard 2.0. Checkout example in ASP.NET Core with kemypay.js.
