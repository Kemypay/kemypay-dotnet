using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using KemyPay.Http;

namespace KemyPay.Services
{
    /// <summary>Shared checks of the services: ids, amounts as decimal strings.</summary>
    public abstract class ServiceBase
    {
        private static readonly Regex DecimalPattern = new Regex(@"^[0-9]+(\.[0-9]+)?$", RegexOptions.CultureInvariant);

        internal ServiceBase(ApiRequestor requestor)
        {
            Requestor = requestor;
        }

        internal ApiRequestor Requestor { get; }

        /// <summary>Checks an id or a code and encodes it for the URL path.</summary>
        internal static string Id(string? value, string name)
        {
            var trimmed = value?.Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                throw new KemyPayArgumentException("The " + name + " is required.", name);
            }

            return Uri.EscapeDataString(trimmed);
        }

        /// <summary>Refuses anything but a plain decimal string ("25.00"): no sign, no exponent, no comma, no spaces.</summary>
        internal static void Decimal(string? value, string field, bool required = true)
        {
            if (value is null && !required)
            {
                return;
            }

            if (value is null || !DecimalPattern.IsMatch(value))
            {
                throw new KemyPayArgumentException(
                    "\"" + field + "\" must be a decimal string like \"25.00\" (digits and one dot, no sign, no comma, no exponent). Amounts are never numbers: floating-point numbers lose cents.",
                    field);
            }
        }

        internal static T NotNull<T>(T? value, string name)
            where T : class
        {
            return value ?? throw new KemyPayArgumentException("The " + name + " are required.", name);
        }

        internal static void Add(List<KeyValuePair<string, string>> query, string name, string? value)
        {
            if (!string.IsNullOrEmpty(value))
            {
                query.Add(new KeyValuePair<string, string>(name, value!));
            }
        }

        internal static void Add(List<KeyValuePair<string, string>> query, string name, int? value)
        {
            if (value.HasValue)
            {
                query.Add(new KeyValuePair<string, string>(name, value.Value.ToString(CultureInfo.InvariantCulture)));
            }
        }

        internal static Page<T> ToPage<T>(ApiResponse response)
            where T : KemyPayObject
        {
            var items = response.Objects<T>();
            return new Page<T>(
                items,
                response.PaginationInt("page", 1),
                response.PaginationInt("limit", items.Count),
                response.PaginationInt("total", items.Count),
                response.PaginationInt("pages", 1),
                response.Info);
        }
    }
}
