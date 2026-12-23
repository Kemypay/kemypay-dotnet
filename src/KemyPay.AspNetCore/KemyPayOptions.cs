using System;

namespace KemyPay.AspNetCore
{
    /// <summary>
    /// Settings of KemyPay in an ASP.NET Core app, usually bound from configuration (section <c>KemyPay</c>), with the
    /// secrets in environment variables or a secrets vault: <c>KemyPay__SecretKey</c>, <c>KemyPay__WebhookSecret</c>.
    /// </summary>
    public sealed class KemyPayOptions
    {
        /// <summary>Default configuration section: <c>KemyPay</c>.</summary>
        public const string SectionName = "KemyPay";

        /// <summary>Your secret key, <c>sk_test_…</c> or <c>sk_live_…</c>. Server only.</summary>
        public string SecretKey { get; set; } = "";

        /// <summary>Signing secret of your webhook endpoint (<c>whsec_…</c>, Developers → Webhooks). Needed by <c>MapKemyPayWebhook</c>.</summary>
        public string WebhookSecret { get; set; } = "";

        /// <summary>Your publishable key (<c>pk_test_…</c> / <c>pk_live_…</c>) for the page, if you serve it from configuration.</summary>
        public string PublishableKey { get; set; } = "";

        /// <summary>API base URL (default <c>https://api.kemypay.com/v1</c>).</summary>
        public string ApiBase { get; set; } = KemyPayClientOptions.DefaultApiBase;

        /// <summary>Longest time for one HTTP attempt (default 30 seconds).</summary>
        public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);

        /// <summary>Retries of a safe read (GET), 0 to 10 (default 2). A POST is never retried.</summary>
        public int MaxRetries { get; set; } = 2;

        /// <summary>Longest wait between two retries (default 8 seconds).</summary>
        public TimeSpan MaxRetryDelay { get; set; } = TimeSpan.FromSeconds(8);

        /// <summary>Maximum age of a webhook delivery (default 5 minutes).</summary>
        public TimeSpan WebhookTolerance { get; set; } = Webhook.DefaultTolerance;

        internal KemyPayClientOptions ToClientOptions() => new KemyPayClientOptions
        {
            ApiBase = ApiBase,
            Timeout = Timeout,
            MaxRetries = MaxRetries,
            MaxRetryDelay = MaxRetryDelay,
        };
    }
}
