namespace KemyPay
{
    /// <summary>Filters of <c>GET /payment-sessions</c>.</summary>
    public sealed record PaymentSessionListOptions
    {
        /// <summary><c>open</c>, <c>completed</c>, <c>expired</c> or <c>cancelled</c>.</summary>
        public string? Status { get; init; }

        /// <summary>Page number, from 1.</summary>
        public int? Page { get; init; }

        /// <summary>Objects per page.</summary>
        public int? Limit { get; init; }
    }

    /// <summary>Filters of <c>GET /crypto/payments</c> (cursor pagination).</summary>
    public sealed record CryptoPaymentListOptions
    {
        /// <summary>A crypto payment status, for example <c>paid</c>.</summary>
        public string? Status { get; init; }

        /// <summary>The <c>NextCursor</c> of the previous page.</summary>
        public string? Cursor { get; init; }

        /// <summary>Objects per page.</summary>
        public int? Limit { get; init; }
    }

    /// <summary>Filters of <c>GET /mobile-money/collections</c>.</summary>
    public sealed record MobileMoneyCollectionListOptions
    {
        /// <summary>Code of a service.</summary>
        public string? Service { get; init; }

        /// <summary><c>pending</c>, <c>processing</c>, <c>completed</c> or <c>failed</c>.</summary>
        public string? Status { get; init; }

        /// <summary>Page number, from 1.</summary>
        public int? Page { get; init; }

        /// <summary>Objects per page.</summary>
        public int? Limit { get; init; }
    }

    /// <summary>Filters of <c>GET /mobile-money/payment-links</c>.</summary>
    public sealed record MobileMoneyPaymentLinkListOptions
    {
        /// <summary>Code of a service.</summary>
        public string? Service { get; init; }

        /// <summary><c>active</c>, <c>paid</c>, <c>expired</c> or <c>disabled</c>.</summary>
        public string? Status { get; init; }

        /// <summary>Page number, from 1.</summary>
        public int? Page { get; init; }

        /// <summary>Objects per page.</summary>
        public int? Limit { get; init; }
    }
}
