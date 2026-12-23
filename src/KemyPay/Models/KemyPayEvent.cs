using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using KemyPay.Internal;

namespace KemyPay
{
    /// <summary>
    /// A webhook event, returned by <see cref="Webhook.ConstructEvent(string, string?, string, TimeSpan?)"/> once its
    /// signature is verified.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item><c>payment_session.*</c>: the data is a payment session, see <see cref="AsPaymentSession"/>.</item>
    /// <item><c>crypto.payment.*</c>: the data is a crypto payment, see <see cref="AsCryptoPayment"/>.</item>
    /// <item><c>mobile_money.collection.*</c>: the data is a mobile money payment, see <see cref="AsMobileMoneyCollection"/>.</item>
    /// </list>
    /// The event <see cref="Id"/> is the same on every retry: store it and process each event once. Always check
    /// <see cref="IsLive"/> before delivering a real order.
    /// </remarks>
    public sealed record KemyPayEvent : KemyPayObject
    {
        /// <summary>Stable id (<c>evt_…</c>): the same on every retry.</summary>
        [JsonPropertyName("id")]
        public string Id { get; init; } = "";

        /// <summary>For example <c>payment_session.completed</c>, <c>crypto.payment.paid</c>, <c>mobile_money.collection.completed</c>. See <see cref="EventTypes"/>.</summary>
        [JsonPropertyName("type")]
        public string Type { get; init; } = "";

        /// <summary>ISO 8601 date-time.</summary>
        [JsonPropertyName("created_at")]
        public string CreatedAt { get; init; } = "";

        /// <summary><c>test</c> or <c>live</c>. Never deliver a real order on a <c>test</c> event.</summary>
        [JsonPropertyName("mode")]
        public string Mode { get; init; } = "";

        /// <summary>The object of the event, as raw JSON.</summary>
        [JsonPropertyName("data")]
        public JsonElement Data { get; init; }

        /// <summary>True for a live event (real money).</summary>
        [JsonIgnore]
        public bool IsLive => Mode == "live";

        /// <summary>The payment session of a <c>payment_session.*</c> event, else null.</summary>
        public PaymentSession? AsPaymentSession() => Is("payment_session.") ? Json.Read<PaymentSession>(Data) : null;

        /// <summary>The crypto payment of a <c>crypto.payment.*</c> event, else null.</summary>
        public CryptoPayment? AsCryptoPayment() => Is("crypto.payment.") ? Json.Read<CryptoPayment>(Data) : null;

        /// <summary>The mobile money payment of a <c>mobile_money.collection.*</c> event, else null.</summary>
        public MobileMoneyCollection? AsMobileMoneyCollection() => Is("mobile_money.collection.") ? Json.Read<MobileMoneyCollection>(Data) : null;

        private bool Is(string prefix) => Type.StartsWith(prefix, StringComparison.Ordinal);
    }

    /// <summary>Event types KemyPay sends to your webhook endpoint.</summary>
    public static class EventTypes
    {
        /// <summary>The session is paid (crypto or mobile money).</summary>
        public const string PaymentSessionCompleted = "payment_session.completed";

        /// <summary>The session was not paid in time.</summary>
        public const string PaymentSessionExpired = "payment_session.expired";

        /// <summary>You cancelled the session.</summary>
        public const string PaymentSessionCancelled = "payment_session.cancelled";

        /// <summary>A mobile money attempt failed; the session stays open and the customer can try again.</summary>
        public const string PaymentSessionPaymentFailed = "payment_session.payment_failed";

        /// <summary>The payment was created (sent again if a transfer only seen disappears and nothing else was received).</summary>
        public const string CryptoPaymentCreated = "crypto.payment.created";

        /// <summary>A transfer is on the chain, not final yet: do not deliver.</summary>
        public const string CryptoPaymentSeen = "crypto.payment.seen";

        /// <summary>Some networks only: the full amount is in blocks very unlikely to change.</summary>
        public const string CryptoPaymentAccepted = "crypto.payment.accepted";

        /// <summary>Money was credited without a status change (read <c>amount_received</c>).</summary>
        public const string CryptoPaymentReceived = "crypto.payment.received";

        /// <summary>The full amount arrived in time: deliver.</summary>
        public const string CryptoPaymentPaid = "crypto.payment.paid";

        /// <summary>More than the amount to pay arrived in time: deliver.</summary>
        public const string CryptoPaymentPaidOver = "crypto.payment.paid_over";

        /// <summary>Less than the amount to pay arrived; the customer can still send the rest.</summary>
        public const string CryptoPaymentWrongAmountWaiting = "crypto.payment.wrong_amount_waiting";

        /// <summary>Expired while still short: your choice.</summary>
        public const string CryptoPaymentWrongAmount = "crypto.payment.wrong_amount";

        /// <summary>Money arrived after the expiry: your choice.</summary>
        public const string CryptoPaymentPaidLate = "crypto.payment.paid_late";

        /// <summary>Nothing arrived in time.</summary>
        public const string CryptoPaymentExpired = "crypto.payment.expired";

        /// <summary>Cancelled by you or by the customer.</summary>
        public const string CryptoPaymentCancelled = "crypto.payment.cancelled";

        /// <summary>Money received is being checked by our compliance team; nothing is credited during the check.</summary>
        public const string CryptoPaymentUnderReview = "crypto.payment.under_review";

        /// <summary>An accepted transfer disappeared before it was final (rare); nothing had been credited.</summary>
        public const string CryptoPaymentReversed = "crypto.payment.reversed";

        /// <summary>The customer approved; the money is in.</summary>
        public const string MobileMoneyCollectionCompleted = "mobile_money.collection.completed";

        /// <summary>The payment failed.</summary>
        public const string MobileMoneyCollectionFailed = "mobile_money.collection.failed";
    }
}
