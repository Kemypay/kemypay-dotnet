using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace KemyPay.Tests
{
    /// <summary>A fake HttpMessageHandler: answers from a queue and records every request. No network call is ever made.</summary>
    internal sealed class FakeHandler : HttpMessageHandler
    {
        private readonly Queue<Func<HttpRequestMessage, HttpResponseMessage>> _queue = new();

        public List<(HttpRequestMessage Request, string? Body)> Requests { get; } = new();

        public FakeHandler Ok(object data, int status = 200, object? pagination = null, string requestId = "a4f8e2c1b3d97056")
        {
            var body = new Dictionary<string, object?>
            {
                ["success"] = true,
                ["data"] = data,
                ["meta"] = new { request_id = requestId, timestamp = "2026-12-22T10:00:00+00:00", mode = "test" },
            };
            if (pagination is not null)
            {
                body["pagination"] = pagination;
            }

            return Json(body, status, requestId);
        }

        public FakeHandler Raw(string json, int status = 200)
        {
            _queue.Enqueue(_ => new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent(json, Encoding.UTF8, "application/json") });
            return this;
        }

        public FakeHandler Error(int status, string code, string message = "Refused.", object? details = null, string requestId = "b5e9f3d2c4a08167")
        {
            var error = new Dictionary<string, object?> { ["code"] = code, ["message"] = message };
            if (details is not null)
            {
                error["details"] = details;
            }

            return Json(new { success = false, error, meta = new { request_id = requestId } }, status, requestId);
        }

        public FakeHandler Throw(Exception e)
        {
            _queue.Enqueue(_ => throw e);
            return this;
        }

        private FakeHandler Json(object body, int status, string requestId)
        {
            var json = JsonSerializer.Serialize(body);
            _queue.Enqueue(_ =>
            {
                var r = new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
                r.Headers.Add("X-Request-ID", requestId);
                return r;
            });
            return this;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add((request, body));
            if (_queue.Count == 0)
            {
                throw new InvalidOperationException("No fake answer queued for " + request.Method + " " + request.RequestUri);
            }

            return _queue.Dequeue()(request);
        }
    }

    internal static class Fake
    {
        public const string SecretKey = "sk_test_fake_0123456789abcdef";

        public static (KemyPayClient Client, FakeHandler Handler, List<TimeSpan> Waits) Client(int maxRetries = 2)
        {
            var handler = new FakeHandler();
            var client = new KemyPayClient(SecretKey, new HttpClient(handler), new KemyPayClientOptions { MaxRetries = maxRetries });
            var waits = new List<TimeSpan>();
            client.Requestor.Delay = (wait, _) =>
            {
                waits.Add(wait);
                return Task.CompletedTask;
            };
            return (client, handler, waits);
        }

        public static object Session(string status = "open") => new
        {
            id = "6f1c0c3e-8f0a-4a57-9a0e-1f4c3b2a9d10",
            @object = "payment_session",
            status,
            amount = "49.00",
            currency = "USD",
            description = "Acme Pro, 1 year",
            methods = new[] { "crypto", "mobile_money" },
            service_code = (string?)null,
            reference = "order-1042",
            customer_email = (string?)null,
            metadata = new { order_id = "1042" },
            return_url = "https://acmeshop.example/thanks",
            cancel_url = "https://acmeshop.example/cart",
            client_secret = "6f1c0c3e-8f0a-4a57-9a0e-1f4c3b2a9d10_secret_demo",
            url = "https://kemypay.com/pay/session/6f1c0c3e?t=demo",
            payment = status == "completed" ? new { method = "crypto", mobile_money_payment = (string?)null, crypto_status = "paid" } : null,
            mode = "test",
            created_at = "2026-12-22T10:05:00+00:00",
            expires_at = "2026-12-22T10:20:00+00:00",
            completed_at = (string?)null,
            cancelled_at = (string?)null,
            expired_at = (string?)null,
            new_field_from_the_future = 7,
        };
    }
}
