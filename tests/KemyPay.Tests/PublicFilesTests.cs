using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace KemyPay.Tests
{
    /// <summary>
    /// The repository and the packages are public: no internal name, no regional positioning, no other e-mail than
    /// hi@kemypay.com, no real-looking key. Forbidden words are stored as SHA-256 fingerprints (first 16 hex characters)
    /// so that this test does not publish them itself.
    /// </summary>
    public class PublicFilesTests
    {
        private static readonly HashSet<string> ForbiddenFingerprints = new()
        {
            "7f9f0fee24a32d38", "32c002a10b29b0e3", "e0cdb825437213f3", "6fc5dc837b912078", "697e7458abc07661",
            "e112c4b7454aa135", "95a5bde3268419e6", "cb4043b2b7f31179", "7584adda721543c1",
            "3f5053b3ae70794b", "6f0831d7a692ac8d", "fb667a38e1128727", "ec27fc4a6f37992f",
            "795e3469e8c7cb05", "49f5d9f0b62c96d2", "7a0ee2daa155035d", "ffb8d58d0fdee30f",
        };

        private static readonly string[] Extensions = { ".cs", ".csproj", ".props", ".md", ".json", ".js", ".html", ".css", ".txt", ".example", ".sln", ".yml", ".yaml" };

        private static IEnumerable<string> PublicFiles()
        {
            foreach (var file in Directory.EnumerateFiles(Root.Path, "*", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(Root.Path, file).Replace('\\', '/');
                if (relative.StartsWith(".git/", StringComparison.Ordinal) || relative == "OPEN_QUESTIONS.md"
                    || relative.Split('/').Any(part => part is "bin" or "obj" or "var" or "TestResults"))
                {
                    continue;
                }

                if (Extensions.Contains(Path.GetExtension(file)) || Path.GetFileName(file) is "LICENSE" or ".gitignore")
                {
                    yield return file;
                }
            }
        }

        private static string Fingerprint(string word)
        {
            using var sha = SHA256.Create();
            return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(word))).ToLowerInvariant()[..16];
        }

        [Fact]
        public void NoInternalNameRegionalPositioningOtherEmailOrRealKey()
        {
            var words = new Regex("[a-z0-9-]+(?:\\.[a-z0-9-]+)*");
            var email = new Regex(@"[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[a-z]{2,}");
            var realKey = new Regex(@"\b(sk|pk)_(live|test)_(?!fake_)[A-Za-z0-9]{12,}|whsec_(?!fake_)[A-Za-z0-9]{16,}");
            var privateIp = new Regex(@"\b(10\.\d{1,3}\.\d{1,3}\.\d{1,3}|192\.168\.\d{1,3}\.\d{1,3}|172\.(1[6-9]|2\d|3[01])\.\d{1,3}\.\d{1,3})\b");
            var problems = new List<string>();
            var files = PublicFiles().ToList();
            Assert.True(files.Count > 20, "public files not found");
            foreach (var file in files)
            {
                var text = File.ReadAllText(file);
                var name = Path.GetRelativePath(Root.Path, file);
                foreach (Match m in words.Matches(text.ToLowerInvariant()))
                {
                    // The whole dotted token, each of its parts, and each dotted suffix (sub.host.example → host.example).
                    var parts = m.Value.Split('.');
                    var candidates = parts.Concat(Enumerable.Range(0, parts.Length).Select(i => string.Join(".", parts.Skip(i))))
                        .Concat(parts.SelectMany(part => part.Split('-')));
                    if (candidates.Any(w => ForbiddenFingerprints.Contains(Fingerprint(w))))
                    {
                        problems.Add(name + ": forbidden word");
                    }
                }

                problems.AddRange(email.Matches(text).Select(m => m.Value).Where(v => v != "hi@kemypay.com" && !v.EndsWith(".example", StringComparison.Ordinal) && v != "customer@example.com").Select(v => name + ": e-mail " + v));
                if (realKey.IsMatch(text))
                {
                    problems.Add(name + ": looks like a real key (use sk_test_fake_…)");
                }

                if (privateIp.IsMatch(text))
                {
                    problems.Add(name + ": internal address");
                }
            }

            Assert.Empty(problems.Distinct());
        }
    }
}
