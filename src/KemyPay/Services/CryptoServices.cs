using System.Collections.Generic;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using KemyPay.Http;

namespace KemyPay.Services
{
    /// <summary>The cryptos and networks your key can use right now. Guide: https://docs.kemypay.com/guides/crypto/overview</summary>
    public sealed class CryptoAssetService : ServiceBase
    {
        internal CryptoAssetService(ApiRequestor requestor)
            : base(requestor)
        {
        }

        /// <summary>
        /// Lists the pairs (<c>currency</c> + <c>network</c>) open for your key (<c>GET /crypto/assets</c>). With a test key,
        /// <c>Testnet</c> gives the test network used. Never hard-code this list.
        /// </summary>
        public async Task<IReadOnlyList<CryptoAsset>> ListAsync(RequestOptions? requestOptions = null, CancellationToken cancellationToken = default)
        {
            var response = await Requestor.RequestAsync(HttpMethod.Get, "/crypto/assets", null, null, requestOptions, cancellationToken).ConfigureAwait(false);
            return response.Objects<CryptoAsset>(withInfo: true);
        }
    }

    /// <summary>
    /// Crypto payments: a deposit address, the exact amount to send and a hosted page, with signed webhooks at every step.
    /// Guide: https://docs.kemypay.com/guides/crypto/create-payment
    /// </summary>
    public sealed class CryptoPaymentService : ServiceBase
    {
        internal CryptoPaymentService(ApiRequestor requestor)
            : base(requestor)
        {
        }

        /// <summary>
        /// Creates a crypto payment (<c>POST /crypto/payments</c>). <c>OrderId</c> makes the call idempotent: the same
        /// order_id with the same amount, pair and tolerance returns the existing payment (HTTP 200). On TON, always show
        /// <c>Memo</c> to your customer.
        /// </summary>
        public async Task<CryptoPayment> CreateAsync(CryptoPaymentCreateOptions options, RequestOptions? requestOptions = null, CancellationToken cancellationToken = default)
        {
            NotNull(options, "crypto payment options");
            Decimal(options.Amount, "amount");
            Decimal(options.UnderpaidTolerancePercent, "underpaid_tolerance_percent", required: false);
            var response = await Requestor.RequestAsync(HttpMethod.Post, "/crypto/payments", null, options, requestOptions, cancellationToken).ConfigureAwait(false);
            return response.Object<CryptoPayment>();
        }

        /// <summary>Reads a payment with its on-chain <c>Transfers</c> and its status <c>History</c> (<c>GET /crypto/payments/{id}</c>).</summary>
        public async Task<CryptoPayment> GetAsync(string id, RequestOptions? requestOptions = null, CancellationToken cancellationToken = default)
        {
            var response = await Requestor.RequestAsync(HttpMethod.Get, "/crypto/payments/" + Id(id, "crypto payment id"), null, null, requestOptions, cancellationToken).ConfigureAwait(false);
            return response.Object<CryptoPayment>();
        }

        /// <summary>
        /// Cancels a payment while nothing was received (<c>POST /crypto/payments/{id}/cancel</c>). A payment already
        /// cancelled is returned again.
        /// </summary>
        public async Task<CryptoPayment> CancelAsync(string id, RequestOptions? requestOptions = null, CancellationToken cancellationToken = default)
        {
            var response = await Requestor.RequestAsync(HttpMethod.Post, "/crypto/payments/" + Id(id, "crypto payment id") + "/cancel", null, null, requestOptions, cancellationToken).ConfigureAwait(false);
            return response.Object<CryptoPayment>();
        }

        /// <summary>Lists your payments, newest first, in the mode of your key (<c>GET /crypto/payments</c>, cursor pagination).</summary>
        public async Task<CursorPage<CryptoPayment>> ListAsync(CryptoPaymentListOptions? options = null, RequestOptions? requestOptions = null, CancellationToken cancellationToken = default)
        {
            var query = new List<KeyValuePair<string, string>>();
            Add(query, "status", options?.Status);
            Add(query, "cursor", options?.Cursor);
            Add(query, "limit", options?.Limit);
            var response = await Requestor.RequestAsync(HttpMethod.Get, "/crypto/payments", query, null, requestOptions, cancellationToken).ConfigureAwait(false);
            return new CursorPage<CryptoPayment>(response.Objects<CryptoPayment>(), response.PaginationString("next_cursor"), response.Info);
        }

        /// <summary>Every payment matching the filters, page after page (one call per page, only when you reach it).</summary>
        public async IAsyncEnumerable<CryptoPayment> ListAutoPagingAsync(CryptoPaymentListOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var current = options ?? new CryptoPaymentListOptions();
            while (true)
            {
                var page = await ListAsync(current, null, cancellationToken).ConfigureAwait(false);
                foreach (var item in page)
                {
                    yield return item;
                }

                if (page.NextCursor is null)
                {
                    yield break;
                }

                current = current with { Cursor = page.NextCursor };
            }
        }
    }
}
