using System.Text.Json;
using System.Text.Json.Serialization;

namespace KemyPay
{
    /// <summary>
    /// Base of every object returned by the library: typed read-only properties, plus the raw JSON of the API answer
    /// (<see cref="Raw"/>) for fields added after this version of the library.
    /// </summary>
    public abstract record KemyPayObject
    {
        /// <summary>The object exactly as the API sent it (amounts stay strings). Read new fields with <c>Raw.GetProperty("…")</c>.</summary>
        [JsonIgnore]
        public JsonElement Raw { get; internal set; }

        /// <summary>The answer this object came from (HTTP status, request id); null for nested objects and webhook events.</summary>
        [JsonIgnore]
        public ResponseInfo? LastResponse { get; internal set; }

        /// <summary>Keeps the raw JSON of this object and of its nested objects.</summary>
        internal virtual void Attach(JsonElement raw)
        {
            Raw = raw;
        }

        /// <summary>Raw JSON of a nested object, or null.</summary>
        internal static JsonElement? Child(JsonElement raw, string name)
        {
            return raw.ValueKind == JsonValueKind.Object && raw.TryGetProperty(name, out var child) && child.ValueKind == JsonValueKind.Object ? child : (JsonElement?)null;
        }

        /// <summary>Attaches the raw JSON of each item of a nested list.</summary>
        internal static void AttachList<T>(JsonElement raw, string name, System.Collections.Generic.IReadOnlyList<T>? items)
            where T : KemyPayObject
        {
            if (items is null || raw.ValueKind != JsonValueKind.Object || !raw.TryGetProperty(name, out var list) || list.ValueKind != JsonValueKind.Array)
            {
                return;
            }

            var i = 0;
            foreach (var item in list.EnumerateArray())
            {
                if (i >= items.Count)
                {
                    break;
                }

                items[i++].Attach(item);
            }
        }
    }

    /// <summary>
    /// About the API answer an object came from. On a create call, <see cref="HttpStatus"/> tells whether the object is
    /// new (201) or an existing one returned again for the same reference / order_id (200).
    /// </summary>
    /// <param name="HttpStatus">HTTP status of the answer.</param>
    /// <param name="RequestId"><c>meta.request_id</c> (also the <c>X-Request-ID</c> header). Quote it to support.</param>
    /// <param name="Mode"><c>meta.mode</c>: <c>test</c> or <c>live</c>, when the API sends it.</param>
    public sealed record ResponseInfo(int HttpStatus, string RequestId, string? Mode)
    {
        /// <summary>True when a create call returned an object that already existed (same reference, same body).</summary>
        public bool IsReplay => HttpStatus == 200;
    }
}
