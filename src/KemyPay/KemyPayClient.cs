using System;
using System.Net.Http;
using KemyPay.Http;
using KemyPay.Services;

namespace KemyPay
{
    /// <summary>
    /// The KemyPay API client, for your server. Create it once with your secret key and reuse it (it is thread-safe).
    /// </summary>
    /// <example>
    /// <code>
    /// var kemypay = new KemyPayClient(Environment.GetEnvironmentVariable("KEMYPAY_SECRET_KEY")!);
    /// var session = await kemypay.PaymentSessions.CreateAsync(new PaymentSessionCreateOptions
    /// {
    ///     Amount = "49.00", Currency = "USD", Reference = "order-1042",
    /// });
    /// </code>
    /// </example>
    public sealed class KemyPayClient : IDisposable
    {
        private const string SecretTest = "sk_test_";
        private const string SecretLive = "sk_live_";

        private readonly HttpClient _http;
        private readonly bool _ownsHttpClient;

        /// <summary>Creates a client with its own HttpClient (no redirects followed, TLS verified).</summary>
        /// <param name="secretKey">Your secret key: <c>sk_test_…</c> (test mode) or <c>sk_live_…</c> (live).</param>
        /// <param name="options">Optional settings.</param>
        public KemyPayClient(string secretKey, KemyPayClientOptions? options = null)
            : this(secretKey, null, options)
        {
        }

        /// <summary>
        /// Creates a client on the HttpClient you give, for example a typed client of <c>IHttpClientFactory</c>
        /// (<c>services.AddHttpClient&lt;KemyPayClient&gt;()</c>, or <c>AddKemyPay()</c> of the KemyPay.AspNetCore package).
        /// The HttpClient is not disposed by this client.
        /// </summary>
        /// <param name="secretKey">Your secret key: <c>sk_test_…</c> (test mode) or <c>sk_live_…</c> (live).</param>
        /// <param name="httpClient">The HttpClient to send the calls with; null to create one.</param>
        /// <param name="options">Optional settings.</param>
        public KemyPayClient(string secretKey, HttpClient? httpClient, KemyPayClientOptions? options = null)
        {
            var key = (secretKey ?? string.Empty).Trim();
            Mode = CheckKey(key);
            var settings = options ?? new KemyPayClientOptions();
            if (settings.MaxRetries < 0 || settings.MaxRetries > 10)
            {
                throw new KemyPayArgumentException("MaxRetries must be between 0 and 10.", nameof(KemyPayClientOptions.MaxRetries));
            }

            if (settings.MaxRetryDelay < TimeSpan.Zero)
            {
                throw new KemyPayArgumentException("MaxRetryDelay must be zero or more.", nameof(KemyPayClientOptions.MaxRetryDelay));
            }

            if (settings.Timeout <= TimeSpan.Zero)
            {
                throw new KemyPayArgumentException("Timeout must be more than zero.", nameof(KemyPayClientOptions.Timeout));
            }

            ApiBase = CheckApiBase(settings.ApiBase);
            if (httpClient is null)
            {
                _http = CreateHttpClient();
                _ownsHttpClient = true;
            }
            else
            {
                _http = httpClient;
            }

            Requestor = new ApiRequestor(key, ApiBase, _http, settings);
            PaymentSessions = new PaymentSessionService(Requestor);
            CryptoAssets = new CryptoAssetService(Requestor);
            CryptoPayments = new CryptoPaymentService(Requestor);
            MobileMoneyCollections = new MobileMoneyCollectionService(Requestor);
            MobileMoneyPaymentLinks = new MobileMoneyPaymentLinkService(Requestor);
        }

        /// <summary><c>test</c> for a <c>sk_test_</c> key, <c>live</c> for a <c>sk_live_</c> key.</summary>
        public string Mode { get; }

        /// <summary>True with a live key (real money).</summary>
        public bool IsLive => Mode == "live";

        /// <summary>The API base URL used.</summary>
        public string ApiBase { get; }

        /// <summary>Payment sessions: crypto and mobile money, on your page (kemypay.js) or the hosted page.</summary>
        public PaymentSessionService PaymentSessions { get; }

        /// <summary>The cryptos and networks open for your key.</summary>
        public CryptoAssetService CryptoAssets { get; }

        /// <summary>Crypto payments: address, exact amount, hosted page.</summary>
        public CryptoPaymentService CryptoPayments { get; }

        /// <summary>Mobile money payments, approved on the customer's phone.</summary>
        public MobileMoneyCollectionService MobileMoneyCollections { get; }

        /// <summary>Mobile money payment links to share.</summary>
        public MobileMoneyPaymentLinkService MobileMoneyPaymentLinks { get; }

        internal ApiRequestor Requestor { get; }

        /// <summary>Disposes the HttpClient only if this client created it.</summary>
        public void Dispose()
        {
            if (_ownsHttpClient)
            {
                _http.Dispose();
            }
        }

        private static HttpClient CreateHttpClient()
        {
#if NET8_0_OR_GREATER
            var handler = new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate,
            };
#else
            var handler = new HttpClientHandler
            {
                AllowAutoRedirect = false,
                AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate,
            };
#endif
            // The per-attempt timeout is applied by the library (KemyPayClientOptions.Timeout).
            return new HttpClient(handler) { Timeout = System.Threading.Timeout.InfiniteTimeSpan };
        }

        private static string CheckKey(string key)
        {
            if (key.Length == 0)
            {
                throw new KemyPayArgumentException("Pass your secret key: new KemyPayClient(\"sk_test_…\"). Find it in Developers → API keys of your KemyPay space.", "secretKey");
            }

            if (key.StartsWith("pk_", StringComparison.Ordinal))
            {
                throw new KemyPayArgumentException("This is a publishable key (pk_…): it only works in the browser or the app, with kemypay.js. Use your secret key (sk_test_… or sk_live_…) on your server.", "secretKey");
            }

            if (key.StartsWith(SecretTest, StringComparison.Ordinal))
            {
                return "test";
            }

            if (key.StartsWith(SecretLive, StringComparison.Ordinal))
            {
                return "live";
            }

            throw new KemyPayArgumentException("A secret key starts with sk_test_ or sk_live_. Find it in Developers → API keys of your KemyPay space.", "secretKey");
        }

        private static string CheckApiBase(string? value)
        {
            var trimmed = (value ?? string.Empty).Trim().TrimEnd('/');
            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) || string.IsNullOrEmpty(uri.Host))
            {
                throw new KemyPayArgumentException("ApiBase is not a valid URL: " + trimmed, nameof(KemyPayClientOptions.ApiBase));
            }

            var local = uri.IsLoopback || uri.Host == "localhost";
            if (uri.Scheme != Uri.UriSchemeHttps && !(uri.Scheme == Uri.UriSchemeHttp && local))
            {
                throw new KemyPayArgumentException("ApiBase must use https:// (http:// is accepted for localhost only).", nameof(KemyPayClientOptions.ApiBase));
            }

            return trimmed;
        }
    }
}
