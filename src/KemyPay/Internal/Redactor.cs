using System.Text.RegularExpressions;

namespace KemyPay.Internal
{
    /// <summary>
    /// Masks anything that looks like a KemyPay key or webhook secret, so that no secret ever ends up in an exception
    /// message or a log line.
    /// </summary>
    internal static class Redactor
    {
        private static readonly Regex KeyPattern = new Regex(@"\b(sk|pk)_(test|live)_[A-Za-z0-9_\-]+", RegexOptions.CultureInvariant);
        private static readonly Regex SecretPattern = new Regex(@"\bwhsec_[A-Za-z0-9_\-]+", RegexOptions.CultureInvariant);

        public static string Clean(string? text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text ?? string.Empty;
            }

            var masked = KeyPattern.Replace(text, "$1_$2_***");
            return SecretPattern.Replace(masked, "whsec_***");
        }
    }
}
