using System;

namespace KemyPay
{
    /// <summary>Options of <see cref="KemyPayClient"/>. Every option has a safe default.</summary>
    public sealed record KemyPayClientOptions
    {
        /// <summary>The API, live and test alike (the key decides the mode).</summary>
        public const string DefaultApiBase = "https://api.kemypay.com/v1";

        /// <summary>API base URL: https only (<c>http://localhost</c> is accepted for local tests).</summary>
        public string ApiBase { get; init; } = DefaultApiBase;

        /// <summary>Longest time for one HTTP attempt (default 30 seconds).</summary>
        public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(30);

        /// <summary>Retries of a safe read (GET) after a network error, a timeout, a 5xx or a 429 (0 to 10, default 2). A POST is never retried.</summary>
        public int MaxRetries { get; init; } = 2;

        /// <summary>Longest wait between two retries (default 8 seconds). The waits grow: 0.5 s, 1 s, 2 s…</summary>
        public TimeSpan MaxRetryDelay { get; init; } = TimeSpan.FromSeconds(8);
    }
}
