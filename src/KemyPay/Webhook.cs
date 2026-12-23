using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using KemyPay.Internal;

namespace KemyPay
{
    /// <summary>
    /// Verification of KemyPay webhooks. Every delivery carries <c>X-KemyPay-Signature: t=&lt;unix timestamp&gt;,v1=&lt;hex&gt;</c>,
    /// where <c>v1 = HMAC-SHA256(key: your endpoint secret, message: "&lt;timestamp&gt;.&lt;raw body&gt;")</c>.
    /// </summary>
    /// <example>
    /// <code>
    /// var evt = Webhook.ConstructEvent(rawBody, request.Headers["X-KemyPay-Signature"], webhookSecret);
    /// </code>
    /// </example>
    public static class Webhook
    {
        /// <summary>Name of the signature header.</summary>
        public const string SignatureHeader = "X-KemyPay-Signature";

        private static readonly Regex TimestampPattern = new Regex(@"^\d{1,12}$", RegexOptions.CultureInvariant);
        private static readonly Regex SignaturePattern = new Regex("^[0-9a-fA-F]{64}$", RegexOptions.CultureInvariant);

        /// <summary>Deliveries older (or newer) than this are refused, to block replayed requests: 5 minutes.</summary>
        public static TimeSpan DefaultTolerance { get; } = TimeSpan.FromSeconds(300);

        /// <summary>Verifies the signature and the age of a delivery, then returns the event.</summary>
        /// <param name="payload">The raw body received (exact text), never a re-encoded JSON.</param>
        /// <param name="signatureHeader">The value of the <c>X-KemyPay-Signature</c> header.</param>
        /// <param name="secret">The signing secret of your endpoint (or the webhook_secret of the mobile money service).</param>
        /// <param name="tolerance">Maximum age of the delivery (default 5 minutes).</param>
        /// <exception cref="SignatureVerificationException">Missing or malformed header, wrong signature, too old or too new.</exception>
        /// <exception cref="InvalidWebhookPayloadException">Correctly signed, but not a KemyPay event.</exception>
        public static KemyPayEvent ConstructEvent(string payload, string? signatureHeader, string secret, TimeSpan? tolerance = null)
            => ConstructEvent(payload, signatureHeader, secret, tolerance, DateTimeOffset.UtcNow);

        /// <summary>Same as <see cref="ConstructEvent(string, string?, string, TimeSpan?)"/> with a given current time (tests).</summary>
        public static KemyPayEvent ConstructEvent(string payload, string? signatureHeader, string secret, TimeSpan? tolerance, DateTimeOffset now)
        {
            VerifySignature(payload, signatureHeader, secret, tolerance, now);

            JsonElement root;
            try
            {
                using var doc = JsonDocument.Parse(payload);
                root = doc.RootElement.Clone();
            }
            catch (JsonException e)
            {
                throw new InvalidWebhookPayloadException("The webhook body is not valid JSON: " + e.Message, e);
            }

            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("id", out var id) || id.ValueKind != JsonValueKind.String
                || !root.TryGetProperty("type", out var type) || type.ValueKind != JsonValueKind.String)
            {
                throw new InvalidWebhookPayloadException("The webhook body is not a KemyPay event (no \"id\" or \"type\").");
            }

            var evt = Json.Read<KemyPayEvent>(root);
            if (evt.Data.ValueKind != JsonValueKind.Object)
            {
                evt = evt with { Data = Json.EmptyObject() };
                evt.Attach(root);
            }

            return evt;
        }

        /// <summary>Verifies the signature and the age of a delivery, without decoding it.</summary>
        /// <exception cref="SignatureVerificationException">Missing or malformed header, wrong signature, too old or too new.</exception>
        public static void VerifySignature(string payload, string? signatureHeader, string secret, TimeSpan? tolerance = null)
            => VerifySignature(payload, signatureHeader, secret, tolerance, DateTimeOffset.UtcNow);

        /// <summary>Same as <see cref="VerifySignature(string, string?, string, TimeSpan?)"/> with a given current time (tests).</summary>
        public static void VerifySignature(string payload, string? signatureHeader, string secret, TimeSpan? tolerance, DateTimeOffset now)
        {
            if (string.IsNullOrWhiteSpace(secret))
            {
                throw new KemyPayArgumentException("Pass the signing secret of your webhook endpoint (Developers → Webhooks).", nameof(secret));
            }

            var maxAge = tolerance ?? DefaultTolerance;
            if (maxAge < TimeSpan.Zero)
            {
                throw new KemyPayArgumentException("The tolerance must be zero or more.", nameof(tolerance));
            }

            if (payload is null)
            {
                throw new KemyPayArgumentException("Pass the raw body of the request.", nameof(payload));
            }

            var (timestamp, signatures) = ParseHeader(signatureHeader ?? string.Empty);
            if (timestamp is null || signatures.Count == 0)
            {
                throw new SignatureVerificationException("Missing or malformed X-KemyPay-Signature header (expected \"t=<timestamp>,v1=<signature>\").", signatureHeader);
            }

            if (Math.Abs(now.ToUnixTimeSeconds() - timestamp.Value) > (long)maxAge.TotalSeconds)
            {
                throw new SignatureVerificationException(
                    "Timestamp outside the tolerance of " + ((long)maxAge.TotalSeconds).ToString(CultureInfo.InvariantCulture) + " seconds: replayed or delayed delivery.",
                    signatureHeader);
            }

            var expected = Encoding.ASCII.GetBytes(ComputeSignature(timestamp.Value, payload, secret));
            foreach (var signature in signatures)
            {
                if (FixedTimeEquals(expected, Encoding.ASCII.GetBytes(signature)))
                {
                    return;
                }
            }

            throw new SignatureVerificationException("Signature mismatch: check the secret of the endpoint, and verify the raw body exactly as received.", signatureHeader);
        }

        /// <summary>The v1 signature KemyPay computes for this timestamp and raw body (lowercase hex).</summary>
        public static string ComputeSignature(long timestamp, string payload, string secret)
        {
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
            var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(timestamp.ToString(CultureInfo.InvariantCulture) + "." + payload));
            var sb = new StringBuilder(hash.Length * 2);
            foreach (var b in hash)
            {
                sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
            }

            return sb.ToString();
        }

        /// <summary>Builds a signature header, for your own tests (never needed in production).</summary>
        public static string GenerateTestHeader(string payload, string secret, long? timestamp = null)
        {
            var t = timestamp ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            return "t=" + t.ToString(CultureInfo.InvariantCulture) + ",v1=" + ComputeSignature(t, payload, secret);
        }

        /// <summary>Parses "t=1766401200,v1=abc…" (several v1 are accepted, during a secret rotation for example).</summary>
        private static (long? Timestamp, List<string> Signatures) ParseHeader(string header)
        {
            long? timestamp = null;
            var signatures = new List<string>();
            foreach (var item in header.Split(','))
            {
                var pair = item.Trim().Split(new[] { '=' }, 2);
                if (pair.Length != 2)
                {
                    continue;
                }

                if (pair[0] == "t" && TimestampPattern.IsMatch(pair[1]))
                {
                    timestamp = long.Parse(pair[1], NumberStyles.None, CultureInfo.InvariantCulture);
                }
                else if (pair[0] == "v1" && SignaturePattern.IsMatch(pair[1]))
                {
                    signatures.Add(pair[1].ToLowerInvariant());
                }
            }

            return (timestamp, signatures);
        }

        private static bool FixedTimeEquals(byte[] a, byte[] b)
        {
#if NET8_0_OR_GREATER
            return CryptographicOperations.FixedTimeEquals(a, b);
#else
            if (a.Length != b.Length)
            {
                return false;
            }

            var diff = 0;
            for (var i = 0; i < a.Length; i++)
            {
                diff |= a[i] ^ b[i];
            }

            return diff == 0;
#endif
        }
    }
}
