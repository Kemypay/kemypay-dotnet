using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KemyPay
{
    /// <summary>
    /// A pair (<c>currency</c> + <c>network</c>) your key can use (<c>GET /crypto/assets</c>). This list is the only source
    /// of truth: networks are opened one by one, and some pairs exist in live mode only.
    /// </summary>
    public sealed record CryptoAsset : KemyPayObject
    {
        /// <summary>For example <c>USDT</c>.</summary>
        [JsonPropertyName("currency")]
        public string Currency { get; init; } = "";

        /// <summary>For example <c>TRON</c>.</summary>
        [JsonPropertyName("network")]
        public string Network { get; init; } = "";

        /// <summary>For example <c>Tether USD (TRC-20)</c>.</summary>
        [JsonPropertyName("name")]
        public string Name { get; init; } = "";

        /// <summary>Maximum decimals of an amount in this pair.</summary>
        [JsonPropertyName("decimals")]
        public int Decimals { get; init; }

        /// <summary>True if you can create a payment on this pair right now.</summary>
        [JsonPropertyName("available")]
        public bool Available { get; init; }

        /// <summary>Test key: the test network used (for example <c>TRON_NILE</c>). Live key: null.</summary>
        [JsonPropertyName("testnet")]
        public string? Testnet { get; init; }

        /// <summary><c>CURRENCY:NETWORK</c>, for example <c>USDT:TRON</c>.</summary>
        [JsonIgnore]
        public string Pair => Currency + ":" + Network;
    }

    /// <summary>
    /// A crypto payment (<c>/crypto/payments</c>), and the data of the <c>crypto.payment.*</c> webhooks. Your customer
    /// sends exactly <see cref="AmountToPay"/> of <see cref="Currency"/> on <see cref="Network"/> to
    /// <see cref="Address"/> (and, on TON, puts <see cref="Memo"/> in the comment), or pays on <see cref="CheckoutUrl"/>.
    /// </summary>
    public sealed record CryptoPayment : KemyPayObject
    {
        /// <summary>Payment id.</summary>
        [JsonPropertyName("id")]
        public string Id { get; init; } = "";

        /// <summary>Your unique reference.</summary>
        [JsonPropertyName("order_id")]
        public string OrderId { get; init; } = "";

        /// <summary>Code of the service, if any.</summary>
        [JsonPropertyName("service_code")]
        public string? ServiceCode { get; init; }

        /// <summary>Id of the payment link this payment comes from, if any.</summary>
        [JsonPropertyName("link_id")]
        public string? LinkId { get; init; }

        /// <summary>
        /// <c>created</c>, <c>seen</c>, <c>accepted</c>, <c>wrong_amount_waiting</c>, <c>paid</c>, <c>paid_over</c>,
        /// <c>wrong_amount</c>, <c>paid_late</c>, <c>expired</c>, <c>cancelled</c>, <c>under_review</c>.
        /// </summary>
        [JsonPropertyName("status")]
        public string Status { get; init; } = "";

        /// <summary>True once the payment is closed. Late money can still change the status.</summary>
        [JsonPropertyName("is_final")]
        public bool IsFinal { get; init; }

        /// <summary>Crypto, for example <c>USDT</c>.</summary>
        [JsonPropertyName("currency")]
        public string Currency { get; init; } = "";

        /// <summary>Network, for example <c>TRON</c>.</summary>
        [JsonPropertyName("network")]
        public string Network { get; init; } = "";

        /// <summary>Where the customer sends the money.</summary>
        [JsonPropertyName("address")]
        public string Address { get; init; } = "";

        /// <summary>TON only: the comment your customer must put in the transfer. Null on other networks.</summary>
        [JsonPropertyName("memo")]
        public string? Memo { get; init; }

        /// <summary>The price you asked for (decimal string, in the crypto).</summary>
        [JsonPropertyName("amount")]
        public string Amount { get; init; } = "";

        /// <summary>Network fee, paid by your customer.</summary>
        [JsonPropertyName("network_fee")]
        public string NetworkFee { get; init; } = "";

        /// <summary>What your customer must send: <see cref="Amount"/> + <see cref="NetworkFee"/>.</summary>
        [JsonPropertyName("amount_to_pay")]
        public string AmountToPay { get; init; } = "";

        /// <summary>Received so far.</summary>
        [JsonPropertyName("amount_received")]
        public string AmountReceived { get; init; } = "";

        /// <summary>KemyPay fee taken so far.</summary>
        [JsonPropertyName("fee")]
        public string Fee { get; init; } = "";

        /// <summary>Part of the network fee taken so far.</summary>
        [JsonPropertyName("network_fee_charged")]
        public string NetworkFeeCharged { get; init; } = "";

        /// <summary>Accepted shortfall, in percent (decimal string).</summary>
        [JsonPropertyName("underpaid_tolerance_percent")]
        public string UnderpaidTolerancePercent { get; init; } = "";

        /// <summary>ISO 8601 date-time.</summary>
        [JsonPropertyName("expires_at")]
        public string ExpiresAt { get; init; } = "";

        /// <summary>ISO 8601 date-time.</summary>
        [JsonPropertyName("paid_at")]
        public string? PaidAt { get; init; }

        /// <summary>ISO 8601 date-time.</summary>
        [JsonPropertyName("created_at")]
        public string CreatedAt { get; init; } = "";

        /// <summary>Hosted payment page of this payment.</summary>
        [JsonPropertyName("checkout_url")]
        public string CheckoutUrl { get; init; } = "";

        /// <summary>On-chain transfers: only when the payment was read with <c>GetAsync</c>, else null.</summary>
        [JsonPropertyName("transfers")]
        public IReadOnlyList<CryptoTransfer>? Transfers { get; init; }

        /// <summary>Status changes: only when the payment was read with <c>GetAsync</c>, else null.</summary>
        [JsonPropertyName("history")]
        public IReadOnlyList<CryptoStatusChange>? History { get; init; }

        /// <summary>True when the full amount arrived in time (<c>paid</c> or <c>paid_over</c>): you can deliver.</summary>
        [JsonIgnore]
        public bool IsPaid => Status == "paid" || Status == "paid_over";

        internal override void Attach(JsonElement raw)
        {
            base.Attach(raw);
            AttachList(raw, "transfers", Transfers);
            AttachList(raw, "history", History);
        }
    }

    /// <summary>An on-chain transfer to a crypto payment (<c>transfers</c> of a crypto payment).</summary>
    public sealed record CryptoTransfer : KemyPayObject
    {
        /// <summary>Transaction hash.</summary>
        [JsonPropertyName("txid")]
        public string Txid { get; init; } = "";

        /// <summary>Amount of this transfer (decimal string).</summary>
        [JsonPropertyName("amount")]
        public string Amount { get; init; } = "";

        /// <summary>Sending address.</summary>
        [JsonPropertyName("from")]
        public string From { get; init; } = "";

        /// <summary>Block number, once included.</summary>
        [JsonPropertyName("block")]
        public long? Block { get; init; }

        /// <summary><c>seen</c>, <c>accepted</c>, <c>confirmed</c> or <c>orphaned</c>.</summary>
        [JsonPropertyName("status")]
        public string Status { get; init; } = "";

        /// <summary>ISO 8601 date-time.</summary>
        [JsonPropertyName("at")]
        public string At { get; init; } = "";

        /// <summary>False: another currency than the one of the payment, not credited automatically.</summary>
        [JsonPropertyName("counted")]
        public bool Counted { get; init; } = true;
    }

    /// <summary>One status change of a crypto payment (<c>history</c> of a crypto payment).</summary>
    public sealed record CryptoStatusChange : KemyPayObject
    {
        /// <summary>Previous status (null for the first one).</summary>
        [JsonPropertyName("from")]
        public string? From { get; init; }

        /// <summary>New status.</summary>
        [JsonPropertyName("to")]
        public string To { get; init; } = "";

        /// <summary>ISO 8601 date-time.</summary>
        [JsonPropertyName("at")]
        public string At { get; init; } = "";
    }
}
