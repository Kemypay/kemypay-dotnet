using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace KemyPay.Tests
{
    public class ErrorsAndRetriesTests
    {
        [Theory]
        [InlineData(401, "AUTHENTICATION_FAILED", typeof(AuthenticationException))]
        [InlineData(403, "IP_NOT_ALLOWED", typeof(PermissionException))]
        [InlineData(404, "RESOURCE_NOT_FOUND", typeof(NotFoundException))]
        [InlineData(409, "IDEMPOTENCY_CONFLICT", typeof(IdempotencyException))]
        [InlineData(422, "VALIDATION_ERROR", typeof(InvalidRequestException))]
        [InlineData(409, "PAYMENT_SESSION_CLOSED", typeof(InvalidRequestException))]
        [InlineData(429, "RATE_LIMIT_EXCEEDED", typeof(RateLimitException))]
        [InlineData(502, "OPERATION_FAILED", typeof(ApiException))]
        public async Task EachErrorHasItsType(int status, string code, Type type)
        {
            var (client, handler, _) = Fake.Client(maxRetries: 0);
            handler.Error(status, code, "Refused.");
            var e = await Assert.ThrowsAsync(type, () => client.PaymentSessions.CreateAsync(new PaymentSessionCreateOptions { Amount = "1", Currency = "USD" }));
            var api = Assert.IsAssignableFrom<ApiException>(e);
            Assert.Equal(code, api.Code);
            Assert.Equal(status, api.HttpStatus);
            Assert.Equal("b5e9f3d2c4a08167", api.RequestId);
        }

        [Fact]
        public async Task ValidationErrorsGiveFieldErrors()
        {
            var (client, handler, _) = Fake.Client();
            handler.Error(422, "VALIDATION_ERROR", "Invalid fields.", new { amount = "Too many decimals.", currency = "Unknown currency." });
            var e = await Assert.ThrowsAsync<InvalidRequestException>(() => client.PaymentSessions.CreateAsync(new PaymentSessionCreateOptions { Amount = "1.001", Currency = "ZZZ" }));
            Assert.Equal("Too many decimals.", e.FieldErrors["amount"]);
            Assert.Equal(2, e.FieldErrors.Count);
        }

        [Fact]
        public async Task KeysAndSecretsAreMaskedInMessages()
        {
            var (client, handler, _) = Fake.Client();
            handler.Error(401, "AUTHENTICATION_FAILED", "Key sk_live_fake_SECRET123 and whsec_fake_ABC refused.");
            var e = await Assert.ThrowsAsync<AuthenticationException>(() => client.PaymentSessions.GetAsync("x"));
            Assert.DoesNotContain("SECRET123", e.Message);
            Assert.DoesNotContain("ABC", e.Message);
            Assert.Contains("sk_live_***", e.Message);
            Assert.Contains("whsec_***", e.Message);
            Assert.DoesNotContain(Fake.SecretKey, e.ToString());
        }

        [Fact]
        public async Task AnUnexpectedAnswerIsAnApiError()
        {
            var (client, handler, _) = Fake.Client(maxRetries: 0);
            handler.Raw("<html>Bad gateway</html>", 502);
            var e = await Assert.ThrowsAsync<ApiException>(() => client.PaymentSessions.GetAsync("x"));
            Assert.Equal("API_ERROR", e.Code);
            Assert.Equal(502, e.HttpStatus);
        }

        [Fact]
        public async Task ReadsAreRetriedWithAGrowingWait()
        {
            var (client, handler, waits) = Fake.Client(maxRetries: 3);
            handler.Error(503, "INTERNAL_ERROR").Throw(new HttpRequestException("connection reset")).Error(500, "INTERNAL_ERROR").Ok(Fake.Session());
            var session = await client.PaymentSessions.GetAsync("x");
            Assert.Equal("49.00", session.Amount);
            Assert.Equal(new[] { TimeSpan.FromSeconds(0.5), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2) }, waits);
        }

        [Fact]
        public async Task ARateLimitWaitsRetryAfter()
        {
            var (client, handler, waits) = Fake.Client();
            handler.Error(429, "RATE_LIMIT_EXCEEDED", details: new { retry_after = 3 }).Ok(Fake.Session());
            await client.PaymentSessions.GetAsync("x");
            Assert.Equal(new[] { TimeSpan.FromSeconds(3) }, waits);
        }

        [Fact]
        public async Task ARateLimitLongerThanTheMaximumIsThrownAtOnce()
        {
            var (client, handler, waits) = Fake.Client();
            handler.Error(429, "RATE_LIMIT_EXCEEDED", details: new { retry_after = 60 });
            var e = await Assert.ThrowsAsync<RateLimitException>(() => client.PaymentSessions.GetAsync("x"));
            Assert.Equal(TimeSpan.FromSeconds(60), e.RetryAfter);
            Assert.Empty(waits);
        }

        [Fact]
        public async Task APostIsNeverRetried()
        {
            var (client, handler, waits) = Fake.Client(maxRetries: 5);
            handler.Throw(new HttpRequestException("connection reset"));
            var e = await Assert.ThrowsAsync<ApiConnectionException>(() => client.PaymentSessions.CreateAsync(new PaymentSessionCreateOptions { Amount = "1", Currency = "USD", Reference = "o-1" }));
            Assert.Equal("NETWORK_ERROR", e.Code);
            Assert.Equal(0, e.HttpStatus);
            Assert.Contains("same reference", e.Message);
            Assert.NotNull(e.RequestId);
            Assert.Single(handler.Requests);
            Assert.Empty(waits);
        }

        [Fact]
        public async Task AClientErrorIsNotRetried()
        {
            var (client, handler, _) = Fake.Client();
            handler.Error(404, "RESOURCE_NOT_FOUND");
            await Assert.ThrowsAsync<NotFoundException>(() => client.PaymentSessions.GetAsync("x"));
            Assert.Single(handler.Requests);
        }

        [Fact]
        public async Task ATimeoutIsAConnectionErrorButYourCancellationIsYours()
        {
            var slow = new SlowHandler();
            var client = new KemyPayClient(Fake.SecretKey, new HttpClient(slow), new KemyPayClientOptions { Timeout = TimeSpan.FromMilliseconds(50), MaxRetries = 0 });
            var e = await Assert.ThrowsAsync<ApiConnectionException>(() => client.PaymentSessions.GetAsync("x"));
            Assert.Equal("TIMEOUT", e.Code);

            using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));
            var client2 = new KemyPayClient(Fake.SecretKey, new HttpClient(slow), new KemyPayClientOptions { Timeout = TimeSpan.FromSeconds(30) });
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client2.PaymentSessions.GetAsync("x", cancellationToken: cts.Token));
        }

        private sealed class SlowHandler : HttpMessageHandler
        {
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                await Task.Delay(TimeSpan.FromSeconds(10), cancellationToken);
                return new HttpResponseMessage();
            }
        }
    }
}
