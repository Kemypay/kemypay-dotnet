using System.Collections.Generic;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using KemyPay.Http;

namespace KemyPay.Services
{
    /// <summary>
    /// Mobile money payments: your customer gets a prompt on their phone and confirms with their PIN. The result arrives
    /// by webhook (<c>mobile_money.collection.completed</c> or <c>.failed</c>). Guide: https://docs.kemypay.com/guides/collections
    /// </summary>
    public sealed class MobileMoneyCollectionService : ServiceBase
    {
        internal MobileMoneyCollectionService(ApiRequestor requestor)
            : base(requestor)
        {
        }

        /// <summary>
        /// Requests a payment (<c>POST /mobile-money/collections</c>). <c>Reference</c> makes the call safe to retry: the
        /// same request again returns the same payment (HTTP 200), your customer is never charged twice.
        /// </summary>
        public async Task<MobileMoneyCollection> CreateAsync(MobileMoneyCollectionCreateOptions options, RequestOptions? requestOptions = null, CancellationToken cancellationToken = default)
        {
            NotNull(options, "mobile money payment options");
            Decimal(options.Amount, "amount");
            var response = await Requestor.RequestAsync(HttpMethod.Post, "/mobile-money/collections", null, options, requestOptions, cancellationToken).ConfigureAwait(false);
            return response.Object<MobileMoneyCollection>();
        }

        /// <summary>Reads a payment and its current status (<c>GET /mobile-money/collections/{code}</c>). Prefer webhooks to polling.</summary>
        public async Task<MobileMoneyCollection> GetAsync(string code, RequestOptions? requestOptions = null, CancellationToken cancellationToken = default)
        {
            var response = await Requestor.RequestAsync(HttpMethod.Get, "/mobile-money/collections/" + Id(code, "mobile money payment code"), null, null, requestOptions, cancellationToken).ConfigureAwait(false);
            return response.Object<MobileMoneyCollection>();
        }

        /// <summary>Lists your payments, newest first, in the mode of your key (<c>GET /mobile-money/collections</c>).</summary>
        public async Task<Page<MobileMoneyCollection>> ListAsync(MobileMoneyCollectionListOptions? options = null, RequestOptions? requestOptions = null, CancellationToken cancellationToken = default)
        {
            var query = new List<KeyValuePair<string, string>>();
            Add(query, "service", options?.Service);
            Add(query, "status", options?.Status);
            Add(query, "page", options?.Page);
            Add(query, "limit", options?.Limit);
            var response = await Requestor.RequestAsync(HttpMethod.Get, "/mobile-money/collections", query, null, requestOptions, cancellationToken).ConfigureAwait(false);
            return ToPage<MobileMoneyCollection>(response);
        }

        /// <summary>Every payment matching the filters, page after page.</summary>
        public async IAsyncEnumerable<MobileMoneyCollection> ListAutoPagingAsync(MobileMoneyCollectionListOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var current = options ?? new MobileMoneyCollectionListOptions();
            while (true)
            {
                var page = await ListAsync(current, null, cancellationToken).ConfigureAwait(false);
                foreach (var item in page)
                {
                    yield return item;
                }

                if (page.NextPage is not { } next || page.Count == 0)
                {
                    yield break;
                }

                current = current with { Page = next };
            }
        }
    }

    /// <summary>
    /// Mobile money payment links: a page for a fixed amount to share (WhatsApp, SMS, email), paid once, valid 24 hours.
    /// Guide: https://docs.kemypay.com/guides/payment-links
    /// </summary>
    public sealed class MobileMoneyPaymentLinkService : ServiceBase
    {
        internal MobileMoneyPaymentLinkService(ApiRequestor requestor)
            : base(requestor)
        {
        }

        /// <summary>Creates a payment link (<c>POST /mobile-money/payment-links</c>). Share its <c>Url</c>.</summary>
        public async Task<MobileMoneyPaymentLink> CreateAsync(MobileMoneyPaymentLinkCreateOptions options, RequestOptions? requestOptions = null, CancellationToken cancellationToken = default)
        {
            NotNull(options, "payment link options");
            Decimal(options.Amount, "amount");
            var response = await Requestor.RequestAsync(HttpMethod.Post, "/mobile-money/payment-links", null, options, requestOptions, cancellationToken).ConfigureAwait(false);
            return response.Object<MobileMoneyPaymentLink>();
        }

        /// <summary>Reads a link, its status and, once paid, the payment (<c>GET /mobile-money/payment-links/{code}</c>).</summary>
        public async Task<MobileMoneyPaymentLink> GetAsync(string code, RequestOptions? requestOptions = null, CancellationToken cancellationToken = default)
        {
            var response = await Requestor.RequestAsync(HttpMethod.Get, "/mobile-money/payment-links/" + Id(code, "payment link code"), null, null, requestOptions, cancellationToken).ConfigureAwait(false);
            return response.Object<MobileMoneyPaymentLink>();
        }

        /// <summary>Closes an active link at once: the page refuses any new payment (<c>POST /mobile-money/payment-links/{code}/disable</c>).</summary>
        public async Task<MobileMoneyPaymentLink> DisableAsync(string code, RequestOptions? requestOptions = null, CancellationToken cancellationToken = default)
        {
            var response = await Requestor.RequestAsync(HttpMethod.Post, "/mobile-money/payment-links/" + Id(code, "payment link code") + "/disable", null, null, requestOptions, cancellationToken).ConfigureAwait(false);
            return response.Object<MobileMoneyPaymentLink>();
        }

        /// <summary>Lists your links, newest first, in the mode of your key (<c>GET /mobile-money/payment-links</c>).</summary>
        public async Task<Page<MobileMoneyPaymentLink>> ListAsync(MobileMoneyPaymentLinkListOptions? options = null, RequestOptions? requestOptions = null, CancellationToken cancellationToken = default)
        {
            var query = new List<KeyValuePair<string, string>>();
            Add(query, "service", options?.Service);
            Add(query, "status", options?.Status);
            Add(query, "page", options?.Page);
            Add(query, "limit", options?.Limit);
            var response = await Requestor.RequestAsync(HttpMethod.Get, "/mobile-money/payment-links", query, null, requestOptions, cancellationToken).ConfigureAwait(false);
            return ToPage<MobileMoneyPaymentLink>(response);
        }

        /// <summary>Every link matching the filters, page after page.</summary>
        public async IAsyncEnumerable<MobileMoneyPaymentLink> ListAutoPagingAsync(MobileMoneyPaymentLinkListOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var current = options ?? new MobileMoneyPaymentLinkListOptions();
            while (true)
            {
                var page = await ListAsync(current, null, cancellationToken).ConfigureAwait(false);
                foreach (var item in page)
                {
                    yield return item;
                }

                if (page.NextPage is not { } next || page.Count == 0)
                {
                    yield break;
                }

                current = current with { Page = next };
            }
        }
    }
}
