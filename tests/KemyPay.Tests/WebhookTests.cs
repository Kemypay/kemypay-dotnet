using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using KemyPay.AspNetCore;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace KemyPay.Tests
{
    public class WebhookTests
    {
        private const string Secret = "whsec_fake_0123456789abcdef";
        private const long Now = 1766401200;
        private static readonly DateTimeOffset NowTime = DateTimeOffset.FromUnixTimeSeconds(Now);

        private static string Payload(string type = "payment_session.completed") => JsonSerializer.Serialize(new
        {
            id = "evt_ps_6f1c0c3e8f0a4a579a0e1f4c3b2a9d10_completed",
            type,
            created_at = "2026-12-22T10:07:41+00:00",
            mode = "test",
            data = new
            {
                id = "6f1c0c3e-8f0a-4a57-9a0e-1f4c3b2a9d10",
                @object = "payment_session",
                status = "completed",
                amount = "49.00",
                currency = "USD",
                reference = "order-1042",
                metadata = new { order_id = "1042" },
                payment = new { method = "crypto", crypto_status = "paid" },
                mode = "test",
            },
        });

        private static string Header(string payload, long t = Now, string secret = Secret)
        {
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
            return "t=" + t + ",v1=" + Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(t + "." + payload))).ToLowerInvariant();
        }

        [Fact]
        public void AValidDeliveryGivesTheTypedEvent()
        {
            var payload = Payload();
            var evt = Webhook.ConstructEvent(payload, Header(payload), Secret, null, NowTime);
            Assert.Equal("evt_ps_6f1c0c3e8f0a4a579a0e1f4c3b2a9d10_completed", evt.Id);
            Assert.Equal(EventTypes.PaymentSessionCompleted, evt.Type);
            Assert.False(evt.IsLive);
            var session = evt.AsPaymentSession()!;
            Assert.Equal("order-1042", session.Reference);
            Assert.True(session.Payment!.IsFullyPaid);
            Assert.Null(evt.AsCryptoPayment());
            Assert.Null(evt.AsMobileMoneyCollection());
            Assert.Equal("order-1042", evt.Data.GetProperty("reference").GetString());
        }

        [Fact]
        public void CryptoAndMobileMoneyEventsAreTyped()
        {
            var crypto = "{\"id\":\"evt_1\",\"type\":\"crypto.payment.paid\",\"mode\":\"live\",\"data\":{\"id\":\"p1\",\"order_id\":\"o1\",\"status\":\"paid\",\"amount_received\":\"26.000000\",\"object_version\":18342}}";
            var evt = Webhook.ConstructEvent(crypto, Header(crypto), Secret, null, NowTime);
            Assert.True(evt.IsLive);
            Assert.True(evt.AsCryptoPayment()!.IsPaid);
            Assert.Equal("18342", evt.AsCryptoPayment()!.Raw.GetProperty("object_version").GetRawText());

            var mm = "{\"id\":\"evt_2\",\"type\":\"mobile_money.collection.failed\",\"mode\":\"test\",\"data\":{\"code\":\"c1\",\"status\":\"failed\",\"failure_code\":\"insufficient_balance\"}}";
            var evt2 = Webhook.ConstructEvent(mm, Header(mm), Secret, null, NowTime);
            Assert.True(evt2.AsMobileMoneyCollection()!.IsFailed);
            Assert.Null(evt2.AsPaymentSession());
        }

        [Fact]
        public void TheSignatureIsHmacSha256OfTimestampDotBody()
        {
            Assert.Equal(Header("{\"a\":1}", 1766401200, "k")[(1 + "t=1766401200,v1=".Length - 1)..], Webhook.ComputeSignature(1766401200, "{\"a\":1}", "k"));
            Assert.Equal(Header("{\"a\":1}", 1766401200, "k"), Webhook.GenerateTestHeader("{\"a\":1}", "k", 1766401200));
        }

        [Fact]
        public void WrongSecretChangedBodyAndOldDeliveriesAreRefused()
        {
            var payload = Payload();
            Assert.Throws<SignatureVerificationException>(() => Webhook.ConstructEvent(payload, Header(payload, secret: "whsec_fake_other"), Secret, null, NowTime));
            Assert.Throws<SignatureVerificationException>(() => Webhook.ConstructEvent(payload + " ", Header(payload), Secret, null, NowTime));
            var old = Assert.Throws<SignatureVerificationException>(() => Webhook.ConstructEvent(payload, Header(payload, Now - 301), Secret, null, NowTime));
            Assert.Contains("300 seconds", old.Message);
            Assert.Throws<SignatureVerificationException>(() => Webhook.ConstructEvent(payload, Header(payload, Now + 301), Secret, null, NowTime));
            Webhook.ConstructEvent(payload, Header(payload, Now - 300), Secret, null, NowTime);
            Webhook.ConstructEvent(payload, Header(payload, Now - 1000), Secret, TimeSpan.FromSeconds(1200), NowTime);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("t=abc,v1=00")]
        [InlineData("v1=0000000000000000000000000000000000000000000000000000000000000000")]
        [InlineData("t=1766401200")]
        public void AMalformedHeaderIsRefused(string? header)
        {
            var e = Assert.Throws<SignatureVerificationException>(() => Webhook.ConstructEvent(Payload(), header, Secret, null, NowTime));
            Assert.Equal(header, e.SignatureHeader);
        }

        [Fact]
        public void SeveralSignaturesAreAcceptedDuringARotation()
        {
            var payload = Payload();
            var good = Header(payload).Split(",v1=")[1];
            var header = "t=" + Now + ",v1=" + new string('0', 64) + ",v1=" + good.ToUpperInvariant();
            Assert.Equal(EventTypes.PaymentSessionCompleted, Webhook.ConstructEvent(payload, header, Secret, null, NowTime).Type);
        }

        [Fact]
        public void ASignedBodyThatIsNotAnEventIsRefused()
        {
            Assert.Throws<InvalidWebhookPayloadException>(() => Webhook.ConstructEvent("not json", Header("not json"), Secret, null, NowTime));
            Assert.Throws<InvalidWebhookPayloadException>(() => Webhook.ConstructEvent("{\"a\":1}", Header("{\"a\":1}"), Secret, null, NowTime));
        }

        [Fact]
        public void AnEmptySecretIsAnArgumentError()
        {
            Assert.Throws<KemyPayArgumentException>(() => Webhook.ConstructEvent(Payload(), Header(Payload()), " ", null, NowTime));
        }

        [Fact]
        public async Task ReadsAndVerifiesTheRawBodyOfAnAspNetCoreRequest()
        {
            var payload = Payload();
            var context = new DefaultHttpContext();
            context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(payload));
            context.Request.Headers[Webhook.SignatureHeader] = Webhook.GenerateTestHeader(payload, Secret);
            var evt = await context.Request.ReadKemyPayEventAsync(Secret);
            Assert.Equal("order-1042", evt.AsPaymentSession()!.Reference);

            var bad = new DefaultHttpContext();
            bad.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(payload));
            await Assert.ThrowsAsync<SignatureVerificationException>(() => bad.Request.ReadKemyPayEventAsync(Secret));
        }

        [Fact]
        public void AddKemyPayRegistersATypedClientFromConfiguration()
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new System.Collections.Generic.Dictionary<string, string?>
            {
                ["KemyPay:SecretKey"] = "sk_test_fake_abc",
                ["KemyPay:WebhookSecret"] = Secret,
                ["KemyPay:MaxRetries"] = "3",
            }).Build();
            var services = new ServiceCollection();
            services.AddKemyPay(configuration);
            using var provider = services.BuildServiceProvider();
            var client = provider.GetRequiredService<KemyPayClient>();
            Assert.Equal("test", client.Mode);
            Assert.Equal(KemyPayClientOptions.DefaultApiBase, client.ApiBase);
        }

        [Fact]
        public void AddKemyPayRefusesAPublishableKeyWhenTheClientIsBuilt()
        {
            var services = new ServiceCollection();
            services.AddKemyPay(o => o.SecretKey = "pk_test_fake_abc");
            using var provider = services.BuildServiceProvider();
            Assert.Throws<KemyPayArgumentException>(() => provider.GetRequiredService<KemyPayClient>());
        }

        [Fact]
        public void PublishableKeyCheckRefusesSecretKeys()
        {
            Assert.Equal("pk_test_fake_abc", PublishableKey.Check(" pk_test_fake_abc "));
            Assert.Equal("live", PublishableKey.Mode("pk_live_fake_abc"));
            var e = Assert.Throws<KemyPayArgumentException>(() => PublishableKey.Check("sk_live_fake_abc"));
            Assert.DoesNotContain("sk_live_fake_abc", e.Message);
            Assert.Throws<KemyPayArgumentException>(() => PublishableKey.Check("abc"));
        }
    }
}
