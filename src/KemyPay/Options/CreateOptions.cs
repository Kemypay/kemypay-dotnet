using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace KemyPay
{
    /// <summary>Per-call options.</summary>
    public sealed record RequestOptions
    {
        /// <summary>
        /// Your own <c>X-Request-ID</c> (8 to 64 letters, digits, <c>-</c> or <c>_</c>), to follow a call end to end.
        /// Without it, the library makes one (<c>req_…</c>).
        /// </summary>
        public string? RequestId { get; init; }
    }

    /// <summary>
    /// Parameters of <c>POST /payment-sessions</c>. <see cref="Amount"/> and <see cref="Currency"/> are required.
    /// </summary>
    public sealed record PaymentSessionCreateOptions
    {
        /// <summary>A decimal string in the unit of the currency, for example <c>"49.00"</c>. Never a number.</summary>
        [JsonPropertyName("amount")]
        public string Amount { get; init; } = "";

        /// <summary>ISO 4217 code, for example <c>USD</c> or <c>EUR</c>.</summary>
        [JsonPropertyName("currency")]
        public string Currency { get; init; } = "";

        /// <summary>
        /// Your order id (1 to 100 letters, digits and <c>. _ : -</c>). Makes the call idempotent: the same reference with
        /// the same body returns the same session; with a different body, <see cref="IdempotencyException"/>.
        /// </summary>
        [JsonPropertyName("reference")]
        public string? Reference { get; init; }

        /// <summary>
        /// Leave it null to offer crypto AND mobile money (the default), or send
        /// <c>[PaymentMethods.Crypto]</c> / <c>[PaymentMethods.MobileMoney]</c> to offer only one.
        /// </summary>
        [JsonPropertyName("methods")]
        public IReadOnlyList<string>? Methods { get; init; }

        /// <summary>Code of the mobile money service that receives the payment (only if you have several).</summary>
        [JsonPropertyName("service")]
        public string? Service { get; init; }

        /// <summary>Shown to the customer (200 characters max).</summary>
        [JsonPropertyName("description")]
        public string? Description { get; init; }

        /// <summary>Where the hosted page sends the customer once paid (https://).</summary>
        [JsonPropertyName("return_url")]
        public string? ReturnUrl { get; init; }

        /// <summary>Where the hosted page sends a customer who gives up (https://).</summary>
        [JsonPropertyName("cancel_url")]
        public string? CancelUrl { get; init; }

        /// <summary>Receipt address.</summary>
        [JsonPropertyName("customer_email")]
        public string? CustomerEmail { get; init; }

        /// <summary>Up to 10 keys with text values, returned in the API and the webhooks. Never shown to the customer.</summary>
        [JsonPropertyName("metadata")]
        public IReadOnlyDictionary<string, string>? Metadata { get; init; }
    }

    /// <summary>Parameters of <c>POST /crypto/payments</c>.</summary>
    public sealed record CryptoPaymentCreateOptions
    {
        /// <summary>The price in the crypto, as a decimal string (<c>"25.00"</c>): never wei, sun or satoshi, at most the <c>Decimals</c> of the pair.</summary>
        [JsonPropertyName("amount")]
        public string Amount { get; init; } = "";

        /// <summary>For example <c>USDT</c>.</summary>
        [JsonPropertyName("currency")]
        public string Currency { get; init; } = "";

        /// <summary>For example <c>TRON</c>.</summary>
        [JsonPropertyName("network")]
        public string Network { get; init; } = "";

        /// <summary>Your unique reference. Makes the call idempotent.</summary>
        [JsonPropertyName("order_id")]
        public string OrderId { get; init; } = "";

        /// <summary>5 to 1440 minutes (default 30).</summary>
        [JsonPropertyName("expires_in_minutes")]
        public int? ExpiresInMinutes { get; init; }

        /// <summary>From <c>"0"</c> to <c>"5"</c>, up to 2 decimals: a payment short by at most this percentage counts as paid.</summary>
        [JsonPropertyName("underpaid_tolerance_percent")]
        public string? UnderpaidTolerancePercent { get; init; }
    }

    /// <summary>Parameters of <c>POST /mobile-money/collections</c>.</summary>
    public sealed record MobileMoneyCollectionCreateOptions
    {
        /// <summary>Code of the service that collects.</summary>
        [JsonPropertyName("service")]
        public string Service { get; init; } = "";

        /// <summary>The value of the goods, as a decimal string. Respect the decimals of the operator.</summary>
        [JsonPropertyName("amount")]
        public string Amount { get; init; } = "";

        /// <summary>ISO 4217 code.</summary>
        [JsonPropertyName("currency")]
        public string Currency { get; init; } = "";

        /// <summary>Mobile money number with the country code.</summary>
        [JsonPropertyName("phone_number")]
        public string PhoneNumber { get; init; } = "";

        /// <summary>Your unique reference. The same request again returns the same payment: the customer is never charged twice.</summary>
        [JsonPropertyName("reference")]
        public string Reference { get; init; } = "";

        /// <summary>Optional check (ISO 3166-1 alpha-3): refused if the operator is in another country.</summary>
        [JsonPropertyName("country")]
        public string? Country { get; init; }

        /// <summary>Operator code (<c>MTN_CMR</c>); guessed from the phone number when missing.</summary>
        [JsonPropertyName("operator")]
        public string? Operator { get; init; }

        /// <summary><c>merchant</c> or <c>customer</c> (default: the setting of the service).</summary>
        [JsonPropertyName("fee_bearer")]
        public string? FeeBearer { get; init; }

        /// <summary>Shown on the payment prompt: 4 to 22 letters, digits or spaces.</summary>
        [JsonPropertyName("description")]
        public string? Description { get; init; }

        /// <summary>Up to 10 keys with text values, returned in the webhooks.</summary>
        [JsonPropertyName("metadata")]
        public IReadOnlyDictionary<string, string>? Metadata { get; init; }

        /// <summary>Webhook address for this payment only.</summary>
        [JsonPropertyName("webhook_url")]
        public string? WebhookUrl { get; init; }

        /// <summary>Where the customer is sent back.</summary>
        [JsonPropertyName("callback_url")]
        public string? CallbackUrl { get; init; }
    }

    /// <summary>Parameters of <c>POST /mobile-money/payment-links</c>.</summary>
    public sealed record MobileMoneyPaymentLinkCreateOptions
    {
        /// <summary>Code of the service that receives the payment.</summary>
        [JsonPropertyName("service")]
        public string Service { get; init; } = "";

        /// <summary>Fixed amount, as a decimal string.</summary>
        [JsonPropertyName("amount")]
        public string Amount { get; init; } = "";

        /// <summary>ISO 4217 code of a currency collected by mobile money.</summary>
        [JsonPropertyName("currency")]
        public string Currency { get; init; } = "";

        /// <summary>3 to 200 characters: what your customer pays for. Shown on the page.</summary>
        [JsonPropertyName("description")]
        public string Description { get; init; } = "";

        /// <summary>Optional ISO 3166-1 alpha-3 code; empty lets the customer choose among the countries of the currency.</summary>
        [JsonPropertyName("country")]
        public string? Country { get; init; }

        /// <summary>Your own reference, unique among your links.</summary>
        [JsonPropertyName("reference")]
        public string? Reference { get; init; }

        /// <summary><c>merchant</c> or <c>customer</c>.</summary>
        [JsonPropertyName("fee_bearer")]
        public string? FeeBearer { get; init; }

        /// <summary>Where to send the receipt when <see cref="NotifyCustomer"/> is true.</summary>
        [JsonPropertyName("customer_email")]
        public string? CustomerEmail { get; init; }

        /// <summary>Used in the email to the customer.</summary>
        [JsonPropertyName("customer_name")]
        public string? CustomerName { get; init; }

        /// <summary>Email the link to the customer.</summary>
        [JsonPropertyName("notify_customer")]
        public bool? NotifyCustomer { get; init; }

        /// <summary>Where the customer is sent back.</summary>
        [JsonPropertyName("callback_url")]
        public string? CallbackUrl { get; init; }

        /// <summary>Up to 10 keys with text values.</summary>
        [JsonPropertyName("metadata")]
        public IReadOnlyDictionary<string, string>? Metadata { get; init; }
    }
}
