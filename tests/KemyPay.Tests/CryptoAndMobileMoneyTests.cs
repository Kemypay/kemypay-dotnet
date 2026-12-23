using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Xunit;

namespace KemyPay.Tests
{
    public class CryptoAndMobileMoneyTests
    {
        private static object Payment(string status = "created") => new
        {
            id = "019b3c2e-0000-7000-8000-000000000001",
            order_id = "order-2026-12-20-0001",
            service_code = (string?)null,
            link_id = (string?)null,
            status,
            is_final = status == "paid",
            currency = "USDT",
            network = "TRON",
            address = "TXYZfakeaddress000000000000000000",
            memo = (string?)null,
            amount = "25.00",
            network_fee = "1.000000",
            amount_to_pay = "26.000000",
            amount_received = "0.000000",
            fee = "0.000000",
            network_fee_charged = "0.000000",
            underpaid_tolerance_percent = "0.5",
            expires_at = "2026-12-20T10:30:00+00:00",
            paid_at = (string?)null,
            created_at = "2026-12-20T10:00:00+00:00",
            checkout_url = "https://pay.kemypay.com/pay/crypto/019b3c2e",
            transfers = new[] { new { txid = "abc", amount = "26.000000", from = "TFrom", block = 73378782, status = "confirmed", at = "2026-12-20T10:04:12+00:00", counted = true } },
            history = new[] { new { from = (string?)null, to = "created", at = "2026-12-20T10:00:00+00:00" } },
        };

        [Fact]
        public async Task ListsAssetsCreatesReadsAndCancelsACryptoPayment()
        {
            var (client, handler, _) = Fake.Client();
            handler.Ok(new[] { new { currency = "USDT", network = "TRON", name = "Tether USD (TRC-20)", decimals = 6, available = true, testnet = "TRON_NILE" } });
            handler.Ok(Payment(), 201);
            handler.Ok(Payment("paid"));
            handler.Ok(Payment("cancelled"));

            var assets = await client.CryptoAssets.ListAsync();
            Assert.Equal("USDT:TRON", assets.Single().Pair);
            Assert.Equal(6, assets[0].Decimals);
            Assert.Equal("TRON_NILE", assets[0].Testnet);

            var payment = await client.CryptoPayments.CreateAsync(new CryptoPaymentCreateOptions
            {
                Amount = "25.00",
                Currency = "USDT",
                Network = "TRON",
                OrderId = "order-2026-12-20-0001",
                ExpiresInMinutes = 30,
                UnderpaidTolerancePercent = "0.5",
            });
            using (var sent = JsonDocument.Parse(handler.Requests[1].Body!))
            {
                Assert.Equal("25.00", sent.RootElement.GetProperty("amount").GetString());
                Assert.Equal(JsonValueKind.Number, sent.RootElement.GetProperty("expires_in_minutes").ValueKind);
                Assert.Equal("0.5", sent.RootElement.GetProperty("underpaid_tolerance_percent").GetString());
            }

            Assert.Equal("26.000000", payment.AmountToPay);
            Assert.False(payment.IsPaid);

            var paid = await client.CryptoPayments.GetAsync(payment.Id);
            Assert.True(paid.IsPaid);
            Assert.Equal(73378782, paid.Transfers![0].Block);
            Assert.Equal("abc", paid.Transfers[0].Raw.GetProperty("txid").GetString());
            Assert.Equal("created", paid.History![0].To);

            var cancelled = await client.CryptoPayments.CancelAsync(payment.Id);
            Assert.Equal("cancelled", cancelled.Status);
            Assert.EndsWith("/cancel", handler.Requests[3].Request.RequestUri!.AbsolutePath);
        }

        [Fact]
        public async Task RefusesAToleranceThatIsNotADecimalString()
        {
            var (client, _, _) = Fake.Client();
            await Assert.ThrowsAsync<KemyPayArgumentException>(() => client.CryptoPayments.CreateAsync(new CryptoPaymentCreateOptions { Amount = "25", Currency = "USDT", Network = "TRON", OrderId = "o", UnderpaidTolerancePercent = "0,5" }));
        }

        [Fact]
        public async Task IteratesCryptoPaymentsWithTheCursor()
        {
            var (client, handler, _) = Fake.Client();
            handler.Ok(new[] { Payment(), Payment() }, pagination: new { next_cursor = "cur_2" });
            handler.Ok(new[] { Payment() }, pagination: new { next_cursor = (string?)null });

            var all = new List<CryptoPayment>();
            await foreach (var p in client.CryptoPayments.ListAutoPagingAsync(new CryptoPaymentListOptions { Status = "paid" }))
            {
                all.Add(p);
            }

            Assert.Equal(3, all.Count);
            Assert.Equal("?status=paid&cursor=cur_2", handler.Requests[1].Request.RequestUri!.Query);
        }

        private static object Collection(string status = "processing") => new
        {
            code = "019a9c41-7e2d-4b8f-a1c3-5d6e7f8a9b0c",
            reference = "order-2026-10-29-0001",
            service_code = "019a8f2e-4c1b-7d3a-9e55-2b6f0c1d8a47",
            status,
            country = "CMR",
            @operator = "MTN_CMR",
            phone_number = "237670000789",
            currency = "XAF",
            value = "1000",
            amount = "1000",
            fee = "40",
            fee_bearer = "merchant",
            net_amount = "960",
            metadata = new { user_id = "42" },
            created_at = "2026-12-22T10:00:00+00:00",
        };

        [Fact]
        public async Task MobileMoneyCollectionsAndLinks()
        {
            var (client, handler, _) = Fake.Client();
            handler.Ok(Collection(), 201);
            handler.Ok(Collection("completed"));
            handler.Ok(new[] { Collection() }, pagination: new { page = 1, limit = 20, total = 1, pages = 1 });
            var link = new { code = "lnk_1", url = "https://kemypay.com/pay/link/lnk_1", service_code = "svc", status = "active", amount = "5000", currency = "XAF", description = "Order 1042", fee_bearer = "merchant", notify_customer = false, metadata = new { }, attempts = 0, created_at = "a", expires_at = "b", payment = Collection("completed") };
            handler.Ok(link, 201);
            handler.Ok(link);
            handler.Ok(new[] { link }, pagination: new { page = 1, limit = 20, total = 1, pages = 1 });

            var c = await client.MobileMoneyCollections.CreateAsync(new MobileMoneyCollectionCreateOptions
            {
                Service = "019a8f2e-4c1b-7d3a-9e55-2b6f0c1d8a47",
                Amount = "1000",
                Currency = "XAF",
                PhoneNumber = "237670000789",
                Reference = "order-2026-10-29-0001",
            });
            Assert.Equal("processing", c.Status);
            Assert.Equal("MTN_CMR", c.Operator);
            Assert.Equal("42", c.Metadata["user_id"]);
            Assert.True((await client.MobileMoneyCollections.GetAsync(c.Code)).IsCompleted);
            var page = await client.MobileMoneyCollections.ListAsync(new MobileMoneyCollectionListOptions { Status = "processing" });
            Assert.Single(page);

            var created = await client.MobileMoneyPaymentLinks.CreateAsync(new MobileMoneyPaymentLinkCreateOptions { Service = "svc", Amount = "5000", Currency = "XAF", Description = "Order 1042" });
            Assert.True(created.IsActive);
            Assert.Equal("960", created.Payment!.NetAmount);
            await client.MobileMoneyPaymentLinks.DisableAsync("lnk_1");
            Assert.EndsWith("/mobile-money/payment-links/lnk_1/disable", handler.Requests[4].Request.RequestUri!.AbsolutePath);
            Assert.Equal("POST", handler.Requests[4].Request.Method.Method);
            Assert.Single(await client.MobileMoneyPaymentLinks.ListAsync());
        }
    }
}
