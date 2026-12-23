using System.Collections.Generic;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using KemyPay.Http;

namespace KemyPay.Services
{
    /// <summary>
    /// Payment sessions: one payment, paid by crypto (worldwide) or mobile money, on your own page with kemypay.js or on
    /// the KemyPay hosted page. Guide: https://docs.kemypay.com/guides/payment-sessions
    /// </summary>
    public sealed class PaymentSessionService : ServiceBase
    {
        internal PaymentSessionService(ApiRequestor requestor)
            : base(requestor)
        {
        }

        /// <summary>
        /// Creates a payment session (<c>POST /payment-sessions</c>), payable for 15 minutes. <c>Reference</c> makes the
        /// call idempotent: the same reference with the same body returns the same session (HTTP 200,
        /// <c>LastResponse.IsReplay</c>); with a different body, <see cref="IdempotencyException"/>.
        /// </summary>
        public async Task<PaymentSession> CreateAsync(PaymentSessionCreateOptions options, RequestOptions? requestOptions = null, CancellationToken cancellationToken = default)
        {
            NotNull(options, "payment session options");
            Decimal(options.Amount, "amount");
            var response = await Requestor.RequestAsync(HttpMethod.Post, "/payment-sessions", null, options, requestOptions, cancellationToken).ConfigureAwait(false);
            return response.Object<PaymentSession>();
        }

        /// <summary>
        /// Reads a session with its status up to date (<c>GET /payment-sessions/{id}</c>). Use it as a safety net next to the
        /// <c>payment_session.completed</c> webhook, never the browser's word alone.
        /// </summary>
        public async Task<PaymentSession> GetAsync(string id, RequestOptions? requestOptions = null, CancellationToken cancellationToken = default)
        {
            var response = await Requestor.RequestAsync(HttpMethod.Get, "/payment-sessions/" + Id(id, "payment session id"), null, null, requestOptions, cancellationToken).ConfigureAwait(false);
            return response.Object<PaymentSession>();
        }

        /// <summary>
        /// Cancels an open session (<c>POST /payment-sessions/{id}/cancel</c>). A session that is no longer open:
        /// <see cref="InvalidRequestException"/> <c>PAYMENT_SESSION_CLOSED</c>.
        /// </summary>
        public async Task<PaymentSession> CancelAsync(string id, RequestOptions? requestOptions = null, CancellationToken cancellationToken = default)
        {
            var response = await Requestor.RequestAsync(HttpMethod.Post, "/payment-sessions/" + Id(id, "payment session id") + "/cancel", null, null, requestOptions, cancellationToken).ConfigureAwait(false);
            return response.Object<PaymentSession>();
        }

        /// <summary>Lists your sessions, newest first, in the mode of your key (<c>GET /payment-sessions</c>).</summary>
        public async Task<Page<PaymentSession>> ListAsync(PaymentSessionListOptions? options = null, RequestOptions? requestOptions = null, CancellationToken cancellationToken = default)
        {
            var query = new List<KeyValuePair<string, string>>();
            Add(query, "status", options?.Status);
            Add(query, "page", options?.Page);
            Add(query, "limit", options?.Limit);
            var response = await Requestor.RequestAsync(HttpMethod.Get, "/payment-sessions", query, null, requestOptions, cancellationToken).ConfigureAwait(false);
            return ToPage<PaymentSession>(response);
        }

        /// <summary>Every session matching the filters, page after page (one call per page, only when you reach it).</summary>
        public async IAsyncEnumerable<PaymentSession> ListAutoPagingAsync(PaymentSessionListOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var current = options ?? new PaymentSessionListOptions();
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
