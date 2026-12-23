using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Xunit;

namespace KemyPay.Tests
{
    public class PaymentSessionTests
    {
        [Fact]
        public async Task CreatesASessionWithAmountsAsStrings()
        {
            var (client, handler, _) = Fake.Client();
            handler.Ok(Fake.Session(), 201);

            var session = await client.PaymentSessions.CreateAsync(new PaymentSessionCreateOptions
            {
                Amount = "49.00",
                Currency = "USD",
                Reference = "order-1042",
                Description = "Acme Pro, 1 year",
                Methods = new[] { PaymentMethods.Crypto },
                Metadata = new Dictionary<string, string> { ["order_id"] = "1042" },
            });

            var (request, body) = handler.Requests.Single();
            Assert.Equal("POST", request.Method.Method);
            Assert.Equal("application/json", request.Content!.Headers.ContentType!.MediaType);
            using var sent = JsonDocument.Parse(body!);
            Assert.Equal(JsonValueKind.String, sent.RootElement.GetProperty("amount").ValueKind);
            Assert.Equal("49.00", sent.RootElement.GetProperty("amount").GetString());
            Assert.Equal("crypto", sent.RootElement.GetProperty("methods")[0].GetString());
            Assert.Equal("1042", sent.RootElement.GetProperty("metadata").GetProperty("order_id").GetString());
            Assert.False(sent.RootElement.TryGetProperty("return_url", out _)); // nulls are not sent

            Assert.Equal("6f1c0c3e-8f0a-4a57-9a0e-1f4c3b2a9d10", session.Id);
            Assert.Equal("49.00", session.Amount);
            Assert.True(session.IsOpen);
            Assert.Equal(new[] { "crypto", "mobile_money" }, session.Methods);
            Assert.Equal("1042", session.Metadata["order_id"]);
            Assert.NotNull(session.ClientSecret);
            Assert.Equal(201, session.LastResponse!.HttpStatus);
            Assert.False(session.LastResponse.IsReplay);
            Assert.Equal("a4f8e2c1b3d97056", session.LastResponse.RequestId);
            Assert.Equal(7, session.Raw.GetProperty("new_field_from_the_future").GetInt32());
        }

        [Fact]
        public async Task AReplayIsFlagged()
        {
            var (client, handler, _) = Fake.Client();
            handler.Ok(Fake.Session(), 200);
            var session = await client.PaymentSessions.CreateAsync(new PaymentSessionCreateOptions { Amount = "49.00", Currency = "USD", Reference = "order-1042" });
            Assert.True(session.LastResponse!.IsReplay);
        }

        [Theory]
        [InlineData("")]
        [InlineData("49,00")]
        [InlineData("4.9e1")]
        [InlineData("-5")]
        [InlineData(" 49.00")]
        [InlineData("49.")]
        public async Task RefusesAnAmountThatIsNotAPlainDecimalString(string amount)
        {
            var (client, handler, _) = Fake.Client();
            var e = await Assert.ThrowsAsync<KemyPayArgumentException>(() => client.PaymentSessions.CreateAsync(new PaymentSessionCreateOptions { Amount = amount, Currency = "USD" }));
            Assert.Contains("decimal string", e.Message);
            Assert.Empty(handler.Requests);
        }

        [Fact]
        public async Task ReadsAPaidSession()
        {
            var (client, handler, _) = Fake.Client();
            handler.Ok(Fake.Session("completed"));
            var session = await client.PaymentSessions.GetAsync("6f1c0c3e-8f0a-4a57-9a0e-1f4c3b2a9d10");
            Assert.True(session.IsCompleted);
            Assert.Equal("crypto", session.Payment!.Method);
            Assert.True(session.Payment.IsFullyPaid);
            Assert.Equal("paid", session.Payment.Raw.GetProperty("crypto_status").GetString());
        }

        [Fact]
        public async Task CancelsAndListsWithPages()
        {
            var (client, handler, _) = Fake.Client();
            handler.Ok(Fake.Session("cancelled"));
            handler.Ok(new[] { Fake.Session(), Fake.Session() }, pagination: new { page = 1, limit = 2, total = 3, pages = 2 });
            handler.Ok(new[] { Fake.Session() }, pagination: new { page = 2, limit = 2, total = 3, pages = 2 });

            var cancelled = await client.PaymentSessions.CancelAsync("6f1c0c3e");
            Assert.EndsWith("/payment-sessions/6f1c0c3e/cancel", handler.Requests[0].Request.RequestUri!.AbsoluteUri);
            Assert.Equal("cancelled", cancelled.Status);

            var all = new List<PaymentSession>();
            await foreach (var s in client.PaymentSessions.ListAutoPagingAsync(new PaymentSessionListOptions { Status = "open", Limit = 2 }))
            {
                all.Add(s);
            }

            Assert.Equal(3, all.Count);
            Assert.Equal("?status=open&limit=2", handler.Requests[1].Request.RequestUri!.Query);
            Assert.Equal("?status=open&page=2&limit=2", handler.Requests[2].Request.RequestUri!.Query);
        }

        [Fact]
        public async Task APageTellsWhatFollows()
        {
            var (client, handler, _) = Fake.Client();
            handler.Ok(new[] { Fake.Session() }, pagination: new { page = 1, limit = 1, total = 5, pages = 5 });
            var page = await client.PaymentSessions.ListAsync();
            Assert.Single(page);
            Assert.Equal(5, page.Total);
            Assert.True(page.HasMore);
            Assert.Equal(2, page.NextPage);
        }

        [Fact]
        public async Task EmptyMetadataSentAsAListIsRead()
        {
            var (client, handler, _) = Fake.Client();
            handler.Raw("{\"success\":true,\"data\":{\"id\":\"s1\",\"status\":\"open\",\"amount\":49.10,\"metadata\":[],\"methods\":[\"crypto\"],\"expires_at\":\"2026-12-22T10:20:00+00:00\"},\"meta\":{\"request_id\":\"r1\"}}");
            var session = await client.PaymentSessions.GetAsync("s1");
            Assert.Empty(session.Metadata);
            Assert.Equal("49.10", session.Amount); // a number from the API keeps its exact digits
        }
    }
}
