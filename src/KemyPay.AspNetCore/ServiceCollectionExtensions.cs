using System;
using System.Net.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace KemyPay.AspNetCore
{
    /// <summary>Registers <see cref="KemyPayClient"/> in the dependency injection container.</summary>
    public static class ServiceCollectionExtensions
    {
        /// <summary>The name of the HttpClient used by <see cref="KemyPayClient"/> in <c>IHttpClientFactory</c>.</summary>
        public const string HttpClientName = "KemyPay";

        /// <summary>
        /// Adds <see cref="KemyPayClient"/> (typed client of <c>IHttpClientFactory</c>: pooled connections, no redirect
        /// followed) and <see cref="KemyPayOptions"/>, bound from the <c>KemyPay</c> section of the configuration.
        /// </summary>
        /// <example>
        /// <code>
        /// builder.Services.AddKemyPay(builder.Configuration);
        /// // appsettings.json: "KemyPay": { "ApiBase": "https://api.kemypay.com/v1" }
        /// // secrets:         KemyPay__SecretKey=sk_test_…  KemyPay__WebhookSecret=whsec_…
        /// </code>
        /// </example>
        public static IHttpClientBuilder AddKemyPay(this IServiceCollection services, IConfiguration configuration, string sectionName = KemyPayOptions.SectionName)
        {
            if (configuration is null)
            {
                throw new ArgumentNullException(nameof(configuration));
            }

            return services.AddKemyPay(options => configuration.GetSection(sectionName).Bind(options));
        }

        /// <summary>Adds <see cref="KemyPayClient"/> and <see cref="KemyPayOptions"/>, configured in code.</summary>
        /// <example>
        /// <code>
        /// builder.Services.AddKemyPay(o =&gt; o.SecretKey = Environment.GetEnvironmentVariable("KEMYPAY_SECRET_KEY")!);
        /// </code>
        /// </example>
        public static IHttpClientBuilder AddKemyPay(this IServiceCollection services, Action<KemyPayOptions> configure)
        {
            if (services is null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddOptions<KemyPayOptions>().Configure(configure);
            return services
                .AddHttpClient(HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
                {
                    AllowAutoRedirect = false,
                    AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate,
                })
                .AddTypedClient<KemyPayClient>((HttpClient http, IServiceProvider provider) =>
                {
                    // The library applies its own timeout to each attempt (KemyPayOptions.Timeout).
                    http.Timeout = System.Threading.Timeout.InfiniteTimeSpan;
                    var options = provider.GetRequiredService<IOptions<KemyPayOptions>>().Value;
                    return new KemyPayClient(options.SecretKey, http, options.ToClientOptions());
                });
        }
    }
}
