using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KemyPay.Internal
{
    /// <summary>
    /// JSON settings of the library: snake_case names are explicit on every property, amounts stay strings, numbers
    /// the API may send for a text field are kept as their exact text (never parsed as a floating-point number).
    /// </summary>
    internal static class Json
    {
        public static readonly JsonSerializerOptions Options = Create();

        private static JsonSerializerOptions Create()
        {
            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = false,
                NumberHandling = JsonNumberHandling.AllowReadingFromString,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            };
            options.Converters.Add(new LenientStringConverter());
            return options;
        }

        /// <summary>Reads an API object and keeps its raw JSON (and the raw JSON of its nested objects).</summary>
        public static T Read<T>(JsonElement element, KemyPay.ResponseInfo? info = null)
            where T : KemyPay.KemyPayObject
        {
            var raw = element.ValueKind == JsonValueKind.Object ? element.Clone() : EmptyObject();
            T value;
            try
            {
                value = raw.Deserialize<T>(Options) ?? throw new JsonException("null");
            }
            catch (JsonException e)
            {
                throw new KemyPay.KemyPayException("Unexpected answer from KemyPay: a " + typeof(T).Name + " could not be read (" + e.Message + ").", e);
            }

            value.Attach(raw);
            value.LastResponse = info;
            return value;
        }

        public static JsonElement EmptyObject()
        {
            using var doc = JsonDocument.Parse("{}");
            return doc.RootElement.Clone();
        }
    }

    /// <summary>Reads a string, or keeps the exact text of a number or a boolean the API sent for a text field.</summary>
    internal sealed class LenientStringConverter : JsonConverter<string?>
    {
        public override bool HandleNull => true;

        public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            switch (reader.TokenType)
            {
                case JsonTokenType.String:
                    return reader.GetString();
                case JsonTokenType.Number:
                    // The exact digits, never a double: "26.000000" stays "26.000000".
                    return Encoding.UTF8.GetString(reader.HasValueSequence ? ToArray(reader.ValueSequence) : reader.ValueSpan.ToArray());
                case JsonTokenType.True:
                    return "true";
                case JsonTokenType.False:
                    return "false";
                case JsonTokenType.Null:
                    return null;
                default:
                    reader.Skip();
                    return null;
            }
        }

        public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options)
        {
            if (value is null)
            {
                writer.WriteNullValue();
            }
            else
            {
                writer.WriteStringValue(value);
            }
        }

        private static byte[] ToArray(System.Buffers.ReadOnlySequence<byte> sequence)
        {
            var bytes = new byte[sequence.Length];
            var offset = 0;
            foreach (var segment in sequence)
            {
                segment.Span.CopyTo(new Span<byte>(bytes, offset, segment.Length));
                offset += segment.Length;
            }

            return bytes;
        }
    }

    /// <summary>
    /// Reads <c>metadata</c>: an object of strings. An empty list (<c>[]</c>) or null gives an empty map; number values
    /// keep their exact text.
    /// </summary>
    internal sealed class StringMapConverter : JsonConverter<IReadOnlyDictionary<string, string>>
    {
        public override bool HandleNull => true;

        public override IReadOnlyDictionary<string, string> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            if (reader.TokenType == JsonTokenType.StartObject)
            {
                using var doc = JsonDocument.ParseValue(ref reader);
                foreach (var property in doc.RootElement.EnumerateObject())
                {
                    switch (property.Value.ValueKind)
                    {
                        case JsonValueKind.String:
                            map[property.Name] = property.Value.GetString() ?? string.Empty;
                            break;
                        case JsonValueKind.Number:
                        case JsonValueKind.True:
                        case JsonValueKind.False:
                            map[property.Name] = property.Value.GetRawText();
                            break;
                    }
                }
            }
            else if (reader.TokenType != JsonTokenType.Null)
            {
                reader.Skip();
            }

            return map;
        }

        public override void Write(Utf8JsonWriter writer, IReadOnlyDictionary<string, string> value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            foreach (var pair in value)
            {
                writer.WriteString(pair.Key, pair.Value);
            }

            writer.WriteEndObject();
        }
    }

    internal static class Text
    {
        public static string Invariant(FormattableString value) => value.ToString(CultureInfo.InvariantCulture);
    }
}
