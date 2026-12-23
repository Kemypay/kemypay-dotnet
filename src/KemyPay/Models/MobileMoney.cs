using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using KemyPay.Internal;

namespace KemyPay
{
    /// <summary>
    /// A mobile money payment (<c>/mobile-money/collections</c>), and the data of the <c>mobile_money.collection.*</c>
    /// webhooks.
    /// </summary>
    public sealed record MobileMoneyCollection : KemyPayObject
    {
        /// <summary>Payment code.</summary>
        [JsonPropertyName("code")]
        public string Code { get; init; } = "";

        /// <summary>Your unique reference.</summary>
        [JsonPropertyName("reference")]
        public string Reference { get; init; } = "";

        /// <summary>Code of the service credited.</summary>
        [JsonPropertyName("service_code")]
        public string ServiceCode { get; init; } = "";

        /// <summary><c>pending</c>, <c>processing</c>, <c>completed</c> or <c>failed</c>.</summary>
        [JsonPropertyName("status")]
        public string Status { get; init; } = "";

        /// <summary>ISO 3166-1 alpha-3, for example <c>CMR</c>.</summary>
        [JsonPropertyName("country")]
        public string Country { get; init; } = "";

        /// <summary>Operator code, for example <c>MTN_CMR</c>.</summary>
        [JsonPropertyName("operator")]
        public string Operator { get; init; } = "";

        /// <summary>Phone number, with the country code.</summary>
        [JsonPropertyName("phone_number")]
        public string PhoneNumber { get; init; } = "";

        /// <summary>Currency of the payment.</summary>
        [JsonPropertyName("currency")]
        public string Currency { get; init; } = "";

        /// <summary>The value of the goods you sent (decimal string).</summary>
        [JsonPropertyName("value")]
        public string Value { get; init; } = "";

        /// <summary>What the customer pays.</summary>
        [JsonPropertyName("amount")]
        public string Amount { get; init; } = "";

        /// <summary>KemyPay fee.</summary>
        [JsonPropertyName("fee")]
        public string Fee { get; init; } = "";

        /// <summary><c>merchant</c> or <c>customer</c>.</summary>
        [JsonPropertyName("fee_bearer")]
        public string FeeBearer { get; init; } = "";

        /// <summary>Credited to the balance of the service when the payment succeeds.</summary>
        [JsonPropertyName("net_amount")]
        public string NetAmount { get; init; } = "";

        /// <summary>Your description.</summary>
        [JsonPropertyName("description")]
        public string? Description { get; init; }

        /// <summary>Your metadata.</summary>
        [JsonPropertyName("metadata")]
        [JsonConverter(typeof(StringMapConverter))]
        public IReadOnlyDictionary<string, string> Metadata { get; init; } = new Dictionary<string, string>();

        /// <summary>Why it failed, for example <c>payment_not_approved</c>, <c>insufficient_balance</c>. Null unless failed.</summary>
        [JsonPropertyName("failure_code")]
        public string? FailureCode { get; init; }

        /// <summary>Readable reason of the failure.</summary>
        [JsonPropertyName("failure_message")]
        public string? FailureMessage { get; init; }

        /// <summary>Reference of the transaction at the operator, once paid.</summary>
        [JsonPropertyName("operator_transaction_id")]
        public string? OperatorTransactionId { get; init; }

        /// <summary>Where the customer is sent back, if any.</summary>
        [JsonPropertyName("callback_url")]
        public string? CallbackUrl { get; init; }

        /// <summary>Code of the payment link this payment comes from, or null.</summary>
        [JsonPropertyName("payment_link")]
        public string? PaymentLink { get; init; }

        /// <summary>ISO 8601 date-time.</summary>
        [JsonPropertyName("created_at")]
        public string CreatedAt { get; init; } = "";

        /// <summary>ISO 8601 date-time.</summary>
        [JsonPropertyName("completed_at")]
        public string? CompletedAt { get; init; }

        /// <summary>True once the customer approved and the money is in.</summary>
        [JsonIgnore]
        public bool IsCompleted => Status == "completed";

        /// <summary>True when the payment failed (see <see cref="FailureCode"/>).</summary>
        [JsonIgnore]
        public bool IsFailed => Status == "failed";
    }

    /// <summary>
    /// A mobile money payment link (<c>/mobile-money/payment-links</c>): a page for a fixed amount, paid once, valid 24
    /// hours.
    /// </summary>
    public sealed record MobileMoneyPaymentLink : KemyPayObject
    {
        /// <summary>Link code.</summary>
        [JsonPropertyName("code")]
        public string Code { get; init; } = "";

        /// <summary>The page to share with your customer.</summary>
        [JsonPropertyName("url")]
        public string Url { get; init; } = "";

        /// <summary>Code of the service credited.</summary>
        [JsonPropertyName("service_code")]
        public string ServiceCode { get; init; } = "";

        /// <summary><c>active</c>, <c>paid</c>, <c>expired</c> (after 24 hours) or <c>disabled</c>.</summary>
        [JsonPropertyName("status")]
        public string Status { get; init; } = "";

        /// <summary>Decimal string.</summary>
        [JsonPropertyName("amount")]
        public string Amount { get; init; } = "";

        /// <summary>Currency.</summary>
        [JsonPropertyName("currency")]
        public string Currency { get; init; } = "";

        /// <summary>ISO 3166-1 alpha-3 country, if fixed.</summary>
        [JsonPropertyName("country")]
        public string? Country { get; init; }

        /// <summary>Shown on the page.</summary>
        [JsonPropertyName("description")]
        public string Description { get; init; } = "";

        /// <summary>Your reference.</summary>
        [JsonPropertyName("reference")]
        public string? Reference { get; init; }

        /// <summary><c>merchant</c> or <c>customer</c>.</summary>
        [JsonPropertyName("fee_bearer")]
        public string FeeBearer { get; init; } = "";

        /// <summary>Email of the customer, if you sent it.</summary>
        [JsonPropertyName("customer_email")]
        public string? CustomerEmail { get; init; }

        /// <summary>Name of the customer, if you sent it.</summary>
        [JsonPropertyName("customer_name")]
        public string? CustomerName { get; init; }

        /// <summary>True when KemyPay emails the link to the customer.</summary>
        [JsonPropertyName("notify_customer")]
        public bool NotifyCustomer { get; init; }

        /// <summary>Where the customer is sent back, if any.</summary>
        [JsonPropertyName("callback_url")]
        public string? CallbackUrl { get; init; }

        /// <summary>Your metadata.</summary>
        [JsonPropertyName("metadata")]
        [JsonConverter(typeof(StringMapConverter))]
        public IReadOnlyDictionary<string, string> Metadata { get; init; } = new Dictionary<string, string>();

        /// <summary>Payment attempts made on the page.</summary>
        [JsonPropertyName("attempts")]
        public int Attempts { get; init; }

        /// <summary>The successful payment, once the link is paid.</summary>
        [JsonPropertyName("payment")]
        public MobileMoneyCollection? Payment { get; init; }

        /// <summary>ISO 8601 date-time.</summary>
        [JsonPropertyName("created_at")]
        public string CreatedAt { get; init; } = "";

        /// <summary>ISO 8601 date-time.</summary>
        [JsonPropertyName("expires_at")]
        public string ExpiresAt { get; init; } = "";

        /// <summary>ISO 8601 date-time.</summary>
        [JsonPropertyName("paid_at")]
        public string? PaidAt { get; init; }

        /// <summary>True while the link can be paid.</summary>
        [JsonIgnore]
        public bool IsActive => Status == "active";

        internal override void Attach(JsonElement raw)
        {
            base.Attach(raw);
            if (Payment is not null && Child(raw, "payment") is { } payment)
            {
                Payment.Attach(payment);
            }
        }
    }
}
