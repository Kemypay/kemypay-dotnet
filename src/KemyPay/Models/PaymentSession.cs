using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using KemyPay.Internal;

namespace KemyPay
{
    /// <summary>
    /// A payment session, as your server sees it with the secret key (<c>GET /payment-sessions/{id}</c>), and the data
    /// of the <c>payment_session.*</c> webhooks. Send only <see cref="ClientSecret"/> to the browser (kemypay.js), or
    /// redirect the customer to <see cref="Url"/> (hosted page).
    /// </summary>
    public sealed record PaymentSession : KemyPayObject
    {
        /// <summary>Status of an open session: it can still be paid.</summary>
        public const string StatusOpen = "open";

        /// <summary>Status of a paid session.</summary>
        public const string StatusCompleted = "completed";

        /// <summary>Status of a session that was not paid in time.</summary>
        public const string StatusExpired = "expired";

        /// <summary>Status of a session you cancelled.</summary>
        public const string StatusCancelled = "cancelled";

        /// <summary>Session id.</summary>
        [JsonPropertyName("id")]
        public string Id { get; init; } = "";

        /// <summary>Always <c>payment_session</c>.</summary>
        [JsonPropertyName("object")]
        public string Object { get; init; } = "payment_session";

        /// <summary><c>open</c>, <c>completed</c>, <c>expired</c> or <c>cancelled</c>.</summary>
        [JsonPropertyName("status")]
        public string Status { get; init; } = "";

        /// <summary>Decimal string in the unit of the currency, for example <c>"49.00"</c>. Never a floating-point number.</summary>
        [JsonPropertyName("amount")]
        public string Amount { get; init; } = "";

        /// <summary>ISO 4217 currency, for example <c>USD</c>.</summary>
        [JsonPropertyName("currency")]
        public string Currency { get; init; } = "";

        /// <summary>Shown to the customer.</summary>
        [JsonPropertyName("description")]
        public string? Description { get; init; }

        /// <summary>Methods the customer may use: <c>crypto</c>, <c>mobile_money</c>.</summary>
        [JsonPropertyName("methods")]
        public IReadOnlyList<string> Methods { get; init; } = Array.Empty<string>();

        /// <summary>Code of the service the session belongs to, if any.</summary>
        [JsonPropertyName("service_code")]
        public string? ServiceCode { get; init; }

        /// <summary>Your reference (order id).</summary>
        [JsonPropertyName("reference")]
        public string? Reference { get; init; }

        /// <summary>Email of the customer, if you sent it.</summary>
        [JsonPropertyName("customer_email")]
        public string? CustomerEmail { get; init; }

        /// <summary>Your metadata, returned in the API and the webhooks, never shown to the customer.</summary>
        [JsonPropertyName("metadata")]
        [JsonConverter(typeof(StringMapConverter))]
        public IReadOnlyDictionary<string, string> Metadata { get; init; } = new Dictionary<string, string>();

        /// <summary>Where the hosted page sends the customer after paying.</summary>
        [JsonPropertyName("return_url")]
        public string? ReturnUrl { get; init; }

        /// <summary>Where the hosted page sends the customer who gives up.</summary>
        [JsonPropertyName("cancel_url")]
        public string? CancelUrl { get; init; }

        /// <summary>Send it to the browser or the app (kemypay.js). Null once the session is no longer open.</summary>
        [JsonPropertyName("client_secret")]
        public string? ClientSecret { get; init; }

        /// <summary>Hosted payment page. Null once the session is no longer open.</summary>
        [JsonPropertyName("url")]
        public string? Url { get; init; }

        /// <summary>How the session was paid; null until it is paid.</summary>
        [JsonPropertyName("payment")]
        public PaymentSessionPayment? Payment { get; init; }

        /// <summary><c>test</c> or <c>live</c>.</summary>
        [JsonPropertyName("mode")]
        public string Mode { get; init; } = "";

        /// <summary>ISO 8601 date-time, as sent by the API.</summary>
        [JsonPropertyName("created_at")]
        public string? CreatedAt { get; init; }

        /// <summary>ISO 8601 date-time: the session can be paid until then (15 minutes).</summary>
        [JsonPropertyName("expires_at")]
        public string ExpiresAt { get; init; } = "";

        /// <summary>ISO 8601 date-time of the payment.</summary>
        [JsonPropertyName("completed_at")]
        public string? CompletedAt { get; init; }

        /// <summary>ISO 8601 date-time of the cancellation.</summary>
        [JsonPropertyName("cancelled_at")]
        public string? CancelledAt { get; init; }

        /// <summary>ISO 8601 date-time of the expiry.</summary>
        [JsonPropertyName("expired_at")]
        public string? ExpiredAt { get; init; }

        internal override void Attach(System.Text.Json.JsonElement raw)
        {
            base.Attach(raw);
            if (Payment is not null && Child(raw, "payment") is { } payment)
            {
                Payment.Attach(payment);
            }
        }

        /// <summary>True while the session can be paid.</summary>
        [JsonIgnore]
        public bool IsOpen => Status == StatusOpen;

        /// <summary>True once the session is paid. Check <see cref="PaymentSessionPayment.IsFullyPaid"/> too.</summary>
        [JsonIgnore]
        public bool IsCompleted => Status == StatusCompleted;

        /// <summary>True for a live session (real money).</summary>
        [JsonIgnore]
        public bool IsLive => Mode == "live";
    }

    /// <summary>How a payment session was paid (<c>payment</c> of the session).</summary>
    public sealed record PaymentSessionPayment : KemyPayObject
    {
        /// <summary><c>crypto</c> or <c>mobile_money</c>.</summary>
        [JsonPropertyName("method")]
        public string Method { get; init; } = "";

        /// <summary>Mobile money: the code of the payment, as in <c>GET /mobile-money/collections/{code}</c>.</summary>
        [JsonPropertyName("mobile_money_payment")]
        public string? MobileMoneyPayment { get; init; }

        /// <summary>Crypto: final status of the crypto payment (<c>paid</c>, <c>paid_over</c>, <c>wrong_amount</c>, <c>paid_late</c>).</summary>
        [JsonPropertyName("crypto_status")]
        public string? CryptoStatus { get; init; }

        /// <summary>
        /// True when the full amount was received: any mobile money payment, or a crypto payment <c>paid</c> /
        /// <c>paid_over</c>. <c>wrong_amount</c> (less than asked) and <c>paid_late</c> also complete the session: decide
        /// yourself what to deliver.
        /// </summary>
        [JsonIgnore]
        public bool IsFullyPaid => Method == PaymentMethods.Crypto
            ? CryptoStatus == "paid" || CryptoStatus == "paid_over"
            : Method == PaymentMethods.MobileMoney;
    }

    /// <summary>Payment methods of a session.</summary>
    public static class PaymentMethods
    {
        /// <summary>Crypto, from customers anywhere in the world.</summary>
        public const string Crypto = "crypto";

        /// <summary>Mobile money, approved on the customer's phone.</summary>
        public const string MobileMoney = "mobile_money";
    }
}
