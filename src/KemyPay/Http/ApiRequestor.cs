using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using KemyPay.Internal;

namespace KemyPay.Http
{
    /// <summary>A successful API answer: <c>data</c>, the optional <c>pagination</c> and the response info.</summary>
    internal sealed class ApiResponse
    {
        public ApiResponse(JsonElement data, JsonElement? pagination, ResponseInfo info)
        {
            Data = data;
            Pagination = pagination;
            Info = info;
        }

        public JsonElement Data { get; }

        public JsonElement? Pagination { get; }

        public ResponseInfo Info { get; }

        public T Object<T>()
            where T : KemyPayObject => Json.Read<T>(Data, Info);

        public List<T> Objects<T>(bool withInfo = false)
            where T : KemyPayObject
        {
            var list = new List<T>();
            if (Data.ValueKind != JsonValueKind.Array)
            {
                return list;
            }

            foreach (var item in Data.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.Object)
                {
                    list.Add(Json.Read<T>(item, withInfo ? Info : null));
                }
            }

            return list;
        }

        public int PaginationInt(string name, int fallback)
        {
            if (Pagination is { ValueKind: JsonValueKind.Object } p && p.TryGetProperty(name, out var v))
            {
                if (v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i))
                {
                    return i;
                }

                if (v.ValueKind == JsonValueKind.String && int.TryParse(v.GetString(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out i))
                {
                    return i;
                }
            }

            return fallback;
        }

        public string? PaginationString(string name)
        {
            if (Pagination is { ValueKind: JsonValueKind.Object } p && p.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String)
            {
                var s = v.GetString();
                return string.IsNullOrEmpty(s) ? null : s;
            }

            return null;
        }
    }

    /// <summary>
    /// Sends API calls: authentication, headers, JSON, the KemyPay envelope, typed errors and retries.
    /// </summary>
    /// <remarks>
    /// Retries happen only for safe reads (GET), on a network error, a timeout, a 5xx answer or a 429, with a growing
    /// wait (0.5 s, 1 s, 2 s… capped by <c>MaxRetryDelay</c>; a 429 waits <c>details.retry_after</c>). A POST is never
    /// retried: send it again yourself with the same reference / order_id, KemyPay then returns the same object.
    /// </remarks>
    internal sealed class ApiRequestor
    {
        internal static readonly TimeSpan InitialRetryDelay = TimeSpan.FromMilliseconds(500);
        private static readonly Regex RequestIdPattern = new Regex("^[A-Za-z0-9_-]{8,64}$", RegexOptions.CultureInvariant);
        private static readonly string UserAgent = "KemyPay-SDK/dotnet/" + KemyPayVersion.Current + " dotnet/" + Environment.Version;
        private static readonly string ClientHeader = "kemypay-dotnet/" + KemyPayVersion.Current;

        private readonly string _apiKey;
        private readonly string _apiBase;
        private readonly HttpClient _http;
        private readonly TimeSpan _timeout;
        private readonly int _maxRetries;
        private readonly TimeSpan _maxRetryDelay;

        public ApiRequestor(string apiKey, string apiBase, HttpClient http, KemyPayClientOptions options)
        {
            _apiKey = apiKey;
            _apiBase = apiBase;
            _http = http;
            _timeout = options.Timeout;
            _maxRetries = options.MaxRetries;
            _maxRetryDelay = options.MaxRetryDelay;
        }

        /// <summary>Waits between two retries (replaceable in tests).</summary>
        internal Func<TimeSpan, CancellationToken, Task> Delay { get; set; } = (wait, ct) => wait > TimeSpan.Zero ? Task.Delay(wait, ct) : Task.CompletedTask;

        public async Task<ApiResponse> RequestAsync(HttpMethod method, string path, IReadOnlyList<KeyValuePair<string, string>>? query, object? body, RequestOptions? options, CancellationToken cancellationToken)
        {
            var requestId = options?.RequestId ?? NewRequestId();
            if (!RequestIdPattern.IsMatch(requestId))
            {
                throw new KemyPayArgumentException("RequestId must be 8 to 64 letters, digits, \"-\" or \"_\".", nameof(RequestOptions.RequestId));
            }

            byte[]? json = body is null ? null : JsonSerializer.SerializeToUtf8Bytes(body, body.GetType(), Json.Options);
            var url = _apiBase + path + QueryString(query);

            var attempt = 0;
            while (true)
            {
                try
                {
                    return await SendAsync(method, url, json, requestId, cancellationToken).ConfigureAwait(false);
                }
                catch (ApiException error)
                {
                    var wait = RetryDelay(method, error, attempt);
                    if (wait is null)
                    {
                        throw;
                    }

                    await Delay(wait.Value, cancellationToken).ConfigureAwait(false);
                    attempt++;
                }
            }
        }

        /// <summary>Random request id <c>req_&lt;24 hex&gt;</c>, so that every error carries an id even when the API could not answer.</summary>
        public static string NewRequestId()
        {
            var bytes = new byte[12];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(bytes);
            }

            var sb = new StringBuilder("req_", 28);
            foreach (var b in bytes)
            {
                sb.Append(b.ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
            }

            return sb.ToString();
        }

        private TimeSpan? RetryDelay(HttpMethod method, ApiException error, int attempt)
        {
            if (method != HttpMethod.Get || attempt >= _maxRetries)
            {
                return null;
            }

            var backoff = TimeSpan.FromTicks(InitialRetryDelay.Ticks * (1L << Math.Min(attempt, 20)));
            if (error is RateLimitException)
            {
                var wait = error.RetryAfter ?? backoff;
                return wait <= _maxRetryDelay ? wait : (TimeSpan?)null;
            }

            if (error is ApiConnectionException || error.HttpStatus >= 500)
            {
                return backoff < _maxRetryDelay ? backoff : _maxRetryDelay;
            }

            return null;
        }

        private async Task<ApiResponse> SendAsync(HttpMethod method, string url, byte[]? json, string requestId, CancellationToken cancellationToken)
        {
            using var request = new HttpRequestMessage(method, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
            request.Headers.TryAddWithoutValidation("X-KemyPay-Client", ClientHeader);
            request.Headers.TryAddWithoutValidation("X-Request-ID", requestId);
            if (json is not null)
            {
                request.Content = new ByteArrayContent(json);
                request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            }

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(_timeout);

            int status;
            string raw;
            string? headerId;
            try
            {
                using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseContentRead, timeout.Token).ConfigureAwait(false);
                status = (int)response.StatusCode;
                raw = response.Content is null ? string.Empty : await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                headerId = response.Headers.TryGetValues("X-Request-ID", out var values) ? string.Join(",", values) : null;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw; // the caller cancelled: never hidden behind an API error
            }
            catch (OperationCanceledException e)
            {
                throw ConnectionError(method, requestId, true, e);
            }
            catch (HttpRequestException e)
            {
                throw ConnectionError(method, requestId, false, e);
            }

            return Parse(status, raw, headerId, requestId);
        }

        private static ApiConnectionException ConnectionError(HttpMethod method, string requestId, bool timedOut, Exception e)
        {
            var hint = method == HttpMethod.Get
                ? "Check the connection and try again."
                : "The call may or may not have reached KemyPay: send it again with the same reference (or order_id) to get the same object, never a second one.";
            var message = (timedOut ? "No answer from KemyPay in time. " : "Could not reach KemyPay. ") + hint + (timedOut ? string.Empty : " (" + e.Message + ")");
            return new ApiConnectionException(message, timedOut ? "TIMEOUT" : "NETWORK_ERROR", requestId, e);
        }

        internal static ApiResponse Parse(int status, string raw, string? headerId, string requestId)
        {
            JsonElement? envelope = null;
            if (!string.IsNullOrWhiteSpace(raw))
            {
                try
                {
                    using var doc = JsonDocument.Parse(raw);
                    if (doc.RootElement.ValueKind == JsonValueKind.Object)
                    {
                        envelope = doc.RootElement.Clone();
                    }
                }
                catch (JsonException)
                {
                    envelope = null;
                }
            }

            JsonElement? meta = envelope is { } env1 && env1.TryGetProperty("meta", out var m) && m.ValueKind == JsonValueKind.Object ? m : (JsonElement?)null;
            var id = StringProp(meta, "request_id") ?? (string.IsNullOrEmpty(headerId) ? null : headerId) ?? requestId;

            if (status >= 200 && status < 300 && envelope is { } env && env.TryGetProperty("data", out var data)
                && !(env.TryGetProperty("success", out var success) && success.ValueKind == JsonValueKind.False))
            {
                JsonElement? pagination = env.TryGetProperty("pagination", out var p) && p.ValueKind == JsonValueKind.Object ? p : (JsonElement?)null;
                return new ApiResponse(data, pagination, new ResponseInfo(status, id, StringProp(meta, "mode")));
            }

            if (envelope is { } errEnv && errEnv.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object)
            {
                var code = StringProp(error, "code");
                if (!string.IsNullOrEmpty(code))
                {
                    var details = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
                    if (error.TryGetProperty("details", out var d) && d.ValueKind == JsonValueKind.Object)
                    {
                        foreach (var property in d.EnumerateObject())
                        {
                            details[property.Name] = property.Value.Clone();
                        }
                    }

                    throw ApiException.FromApiError(code!, StringProp(error, "message") ?? "The request was refused.", status, id, details);
                }
            }

            throw ApiException.FromApiError("API_ERROR", "Unexpected answer from KemyPay (HTTP " + status.ToString(System.Globalization.CultureInfo.InvariantCulture) + ").", status, id, null);
        }

        private static string? StringProp(JsonElement? element, string name)
        {
            if (element is { ValueKind: JsonValueKind.Object } e && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String)
            {
                return v.GetString();
            }

            return null;
        }

        private static string QueryString(IReadOnlyList<KeyValuePair<string, string>>? query)
        {
            if (query is null || query.Count == 0)
            {
                return string.Empty;
            }

            var sb = new StringBuilder();
            foreach (var pair in query)
            {
                sb.Append(sb.Length == 0 ? '?' : '&').Append(Uri.EscapeDataString(pair.Key)).Append('=').Append(Uri.EscapeDataString(pair.Value));
            }

            return sb.ToString();
        }
    }
}
