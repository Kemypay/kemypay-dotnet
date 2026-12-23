using System;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Xunit;

namespace KemyPay.Tests
{
    public class ClientTests
    {
        [Fact]
        public void RefusesAPublishableKeyOnTheServer()
        {
            var e = Assert.Throws<KemyPayArgumentException>(() => new KemyPayClient("pk_test_fake_abc"));
            Assert.Contains("publishable key", e.Message);
            Assert.DoesNotContain("pk_test_fake_abc", e.Message);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("rk_test_fake_abc")]
        public void RefusesWhatIsNotASecretKey(string key)
        {
            Assert.Throws<KemyPayArgumentException>(() => new KemyPayClient(key));
        }

        [Fact]
        public void TheModeComesFromTheKey()
        {
            using var test = new KemyPayClient("sk_test_fake_abc");
            using var live = new KemyPayClient("sk_live_fake_abc");
            Assert.Equal("test", test.Mode);
            Assert.False(test.IsLive);
            Assert.True(live.IsLive);
        }

        [Theory]
        [InlineData("http://api.example.com/v1")]
        [InlineData("not a url")]
        public void ApiBaseMustBeHttps(string apiBase)
        {
            Assert.Throws<KemyPayArgumentException>(() => new KemyPayClient(Fake.SecretKey, new KemyPayClientOptions { ApiBase = apiBase }));
        }

        [Fact]
        public void HttpIsAcceptedForLocalhost()
        {
            using var client = new KemyPayClient(Fake.SecretKey, new KemyPayClientOptions { ApiBase = "http://localhost:4343/v1/" });
            Assert.Equal("http://localhost:4343/v1", client.ApiBase);
        }

        [Fact]
        public void RefusesBadRetrySettings()
        {
            Assert.Throws<KemyPayArgumentException>(() => new KemyPayClient(Fake.SecretKey, new KemyPayClientOptions { MaxRetries = 11 }));
            Assert.Throws<KemyPayArgumentException>(() => new KemyPayClient(Fake.SecretKey, new KemyPayClientOptions { Timeout = TimeSpan.Zero }));
        }

        [Fact]
        public async Task SendsTheContractHeaders()
        {
            var (client, handler, _) = Fake.Client();
            handler.Ok(Fake.Session());
            await client.PaymentSessions.GetAsync("6f1c0c3e-8f0a-4a57-9a0e-1f4c3b2a9d10");

            var request = handler.Requests.Single().Request;
            Assert.Equal("https://api.kemypay.com/v1/payment-sessions/6f1c0c3e-8f0a-4a57-9a0e-1f4c3b2a9d10", request.RequestUri!.ToString());
            Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
            Assert.Equal(Fake.SecretKey, request.Headers.Authorization.Parameter);
            Assert.StartsWith("KemyPay-SDK/dotnet/" + KemyPayVersion.Current, string.Join(" ", request.Headers.GetValues("User-Agent")));
            Assert.Equal("kemypay-dotnet/" + KemyPayVersion.Current, request.Headers.GetValues("X-KemyPay-Client").Single());
            Assert.Matches("^req_[0-9a-f]{24}$", request.Headers.GetValues("X-Request-ID").Single());
            Assert.Equal("application/json", request.Headers.Accept.Single().MediaType);
        }

        [Fact]
        public async Task EveryCallHasItsOwnRequestIdAndYoursIsUsedWhenGiven()
        {
            var (client, handler, _) = Fake.Client();
            handler.Ok(Fake.Session()).Ok(Fake.Session()).Ok(Fake.Session());
            await client.PaymentSessions.GetAsync("a");
            await client.PaymentSessions.GetAsync("a");
            await client.PaymentSessions.GetAsync("a", new RequestOptions { RequestId = "checkout-1042-a" });
            var ids = handler.Requests.Select(r => r.Request.Headers.GetValues("X-Request-ID").Single()).ToList();
            Assert.NotEqual(ids[0], ids[1]);
            Assert.Equal("checkout-1042-a", ids[2]);

            await Assert.ThrowsAsync<KemyPayArgumentException>(() => client.PaymentSessions.GetAsync("a", new RequestOptions { RequestId = "bad id!" }));
        }

        [Fact]
        public async Task IdsAreEncodedInThePath()
        {
            var (client, handler, _) = Fake.Client();
            handler.Ok(Fake.Session());
            await client.PaymentSessions.GetAsync(" a/b?c ");
            Assert.EndsWith("/payment-sessions/a%2Fb%3Fc", handler.Requests[0].Request.RequestUri!.AbsoluteUri);
            await Assert.ThrowsAsync<KemyPayArgumentException>(() => client.PaymentSessions.GetAsync(" "));
        }

        [Fact]
        public async Task UsesTheHttpClientYouGiveAndDoesNotDisposeIt()
        {
            var handler = new FakeHandler().Ok(Fake.Session()).Ok(Fake.Session());
            var http = new HttpClient(handler);
            using (var client = new KemyPayClient(Fake.SecretKey, http))
            {
                await client.PaymentSessions.GetAsync("a");
            }

            var again = new KemyPayClient(Fake.SecretKey, http);
            await again.PaymentSessions.GetAsync("a");
            Assert.Equal(2, handler.Requests.Count);
        }

        [Fact]
        public void VersionMatchesTheProjectFile()
        {
            var props = System.IO.File.ReadAllText(System.IO.Path.Combine(Root.Path, "Directory.Build.props"));
            Assert.Contains("<Version>" + KemyPayVersion.Current + "</Version>", props);
            var changelog = System.IO.File.ReadAllText(System.IO.Path.Combine(Root.Path, "CHANGELOG.md"));
            Assert.Contains("## " + KemyPayVersion.Current + " ", changelog);
        }
    }

    internal static class Root
    {
        public static readonly string Path = Find();

        private static string Find()
        {
            var dir = new System.IO.DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !System.IO.File.Exists(System.IO.Path.Combine(dir.FullName, "Directory.Build.props")))
            {
                dir = dir.Parent;
            }

            return dir?.FullName ?? throw new InvalidOperationException("Repository root not found");
        }
    }
}
