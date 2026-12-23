using System;

namespace KemyPay
{
    /// <summary>
    /// Checks the key you put in a web page or a mobile app before it leaves your server. The browser and the app may
    /// only receive a publishable key (<c>pk_test_…</c> / <c>pk_live_…</c>); a secret key (<c>sk_…</c>) there would give
    /// anyone full access to your account.
    /// </summary>
    public static class PublishableKey
    {
        /// <summary>Returns the trimmed publishable key, or throws if it is a secret key or not a KemyPay publishable key.</summary>
        /// <exception cref="KemyPayArgumentException">A secret key, or not a publishable key.</exception>
        public static string Check(string? key)
        {
            var trimmed = (key ?? string.Empty).Trim();
            if (trimmed.StartsWith("sk_", StringComparison.Ordinal))
            {
                throw new KemyPayArgumentException(
                    "Never send your secret key (sk_…) to a browser or an app: anyone can read it there. Use your publishable key (pk_…), keep the secret key on your server, and revoke this secret key if it was ever published.",
                    nameof(key));
            }

            if (!trimmed.StartsWith("pk_test_", StringComparison.Ordinal) && !trimmed.StartsWith("pk_live_", StringComparison.Ordinal))
            {
                throw new KemyPayArgumentException("A publishable key starts with pk_test_ or pk_live_. Find it in Developers → API keys of your KemyPay space.", nameof(key));
            }

            return trimmed;
        }

        /// <summary><c>test</c> or <c>live</c>, from the prefix of a publishable key.</summary>
        public static string Mode(string? key) => Check(key).StartsWith("pk_live_", StringComparison.Ordinal) ? "live" : "test";
    }
}
