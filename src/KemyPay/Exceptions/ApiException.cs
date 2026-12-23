using System;
using System.Collections.Generic;
using System.Text.Json;

namespace KemyPay
{
    /// <summary>
    /// An API call failed. Every API error carries a stable <see cref="Code"/> (match on it, never on the message), a
    /// readable message, <see cref="Details"/> (field errors, <c>retry_after</c>, <c>reason</c>…), the HTTP status and the
    /// request id.
    /// </summary>
    /// <remarks>
    /// Subclasses let you catch a family of errors:
    /// <list type="bullet">
    /// <item><see cref="AuthenticationException"/>: 401, missing, wrong or revoked key, or the wrong kind of key.</item>
    /// <item><see cref="PermissionException"/>: 403, allowed IP, business account, verification, service not active…</item>
    /// <item><see cref="InvalidRequestException"/>: 400, 404, 409, 422, a field, an id or a state is wrong
    /// (<see cref="NotFoundException"/>, <see cref="IdempotencyException"/>).</item>
    /// <item><see cref="RateLimitException"/>: 429, too many calls, wait <see cref="RetryAfter"/>.</item>
    /// <item><see cref="ApiConnectionException"/>: no answer, network error or timeout (HTTP status 0).</item>
    /// </list>
    /// </remarks>
    public class ApiException : KemyPayException
    {
        private static readonly IReadOnlyDictionary<string, JsonElement> NoDetails = new Dictionary<string, JsonElement>();

        /// <summary>Creates the error.</summary>
        public ApiException(string message, string code, int httpStatus = 0, string? requestId = null, IReadOnlyDictionary<string, JsonElement>? details = null, Exception? innerException = null)
            : base(message, innerException)
        {
            Code = code;
            HttpStatus = httpStatus;
            RequestId = requestId;
            Details = details ?? NoDetails;
        }

        /// <summary>Stable error code, for example <c>VALIDATION_ERROR</c>, <c>PAYMENT_SESSION_CLOSED</c>, <c>NETWORK_ERROR</c>.</summary>
        public string Code { get; }

        /// <summary>HTTP status of the answer; 0 when no answer was received.</summary>
        public int HttpStatus { get; }

        /// <summary>Request id (<c>meta.request_id</c>, also in the <c>X-Request-ID</c> header). Quote it when you write to hi@kemypay.com.</summary>
        public string? RequestId { get; }

        /// <summary>Extra details sent by the API: the invalid fields of a <c>VALIDATION_ERROR</c>, <c>retry_after</c>, <c>status</c>, <c>reason</c>…</summary>
        public IReadOnlyDictionary<string, JsonElement> Details { get; }

        /// <summary>
        /// Field errors of a <c>VALIDATION_ERROR</c> (field name → message), ready to show next to your own form fields.
        /// Empty for any other code.
        /// </summary>
        public IReadOnlyDictionary<string, string> FieldErrors
        {
            get
            {
                var errors = new Dictionary<string, string>(StringComparer.Ordinal);
                if (Code != "VALIDATION_ERROR")
                {
                    return errors;
                }

                foreach (var pair in Details)
                {
                    if (pair.Value.ValueKind == JsonValueKind.String)
                    {
                        errors[pair.Key] = pair.Value.GetString() ?? string.Empty;
                    }
                }

                return errors;
            }
        }

        /// <summary>Time to wait before retrying (<c>details.retry_after</c>, in seconds), when the API sends it.</summary>
        public TimeSpan? RetryAfter
        {
            get
            {
                if (!Details.TryGetValue("retry_after", out var value))
                {
                    return null;
                }

                if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var seconds))
                {
                    return TimeSpan.FromSeconds(Math.Max(0, seconds));
                }

                if (value.ValueKind == JsonValueKind.String && long.TryParse(value.GetString(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out seconds))
                {
                    return TimeSpan.FromSeconds(seconds);
                }

                return null;
            }
        }

        /// <summary>Builds the right subclass for an API error answer.</summary>
        public static ApiException FromApiError(string code, string message, int httpStatus, string? requestId, IReadOnlyDictionary<string, JsonElement>? details)
        {
            if (code == "RATE_LIMIT_EXCEEDED" || httpStatus == 429)
            {
                return new RateLimitException(message, code, httpStatus, requestId, details);
            }

            if (code == "IDEMPOTENCY_CONFLICT")
            {
                return new IdempotencyException(message, code, httpStatus, requestId, details);
            }

            switch (httpStatus)
            {
                case 401:
                    return new AuthenticationException(message, code, httpStatus, requestId, details);
                case 403:
                    return new PermissionException(message, code, httpStatus, requestId, details);
                case 404:
                    return new NotFoundException(message, code, httpStatus, requestId, details);
                case 400:
                case 409:
                case 422:
                    return new InvalidRequestException(message, code, httpStatus, requestId, details);
                default:
                    return new ApiException(message, code, httpStatus, requestId, details);
            }
        }
    }

    /// <summary>401: missing, wrong or revoked key, or the wrong kind of key (<c>AUTHENTICATION_FAILED</c>, <c>PUBLISHABLE_KEY_NOT_ALLOWED</c>…).</summary>
    public sealed class AuthenticationException : ApiException
    {
        /// <summary>Creates the error.</summary>
        public AuthenticationException(string message, string code, int httpStatus, string? requestId, IReadOnlyDictionary<string, JsonElement>? details)
            : base(message, code, httpStatus, requestId, details)
        {
        }
    }

    /// <summary>403: IP not allowed, business account required or not verified yet, service not active…</summary>
    public sealed class PermissionException : ApiException
    {
        /// <summary>Creates the error.</summary>
        public PermissionException(string message, string code, int httpStatus, string? requestId, IReadOnlyDictionary<string, JsonElement>? details)
            : base(message, code, httpStatus, requestId, details)
        {
        }
    }

    /// <summary>400, 404, 409, 422: a field, an id or a state is wrong. See <see cref="ApiException.FieldErrors"/>.</summary>
    public class InvalidRequestException : ApiException
    {
        /// <summary>Creates the error.</summary>
        public InvalidRequestException(string message, string code, int httpStatus, string? requestId, IReadOnlyDictionary<string, JsonElement>? details)
            : base(message, code, httpStatus, requestId, details)
        {
        }
    }

    /// <summary>404 <c>RESOURCE_NOT_FOUND</c>: check the id, and the mode of the key (test objects are not visible with a live key).</summary>
    public sealed class NotFoundException : InvalidRequestException
    {
        /// <summary>Creates the error.</summary>
        public NotFoundException(string message, string code, int httpStatus, string? requestId, IReadOnlyDictionary<string, JsonElement>? details)
            : base(message, code, httpStatus, requestId, details)
        {
        }
    }

    /// <summary>409 <c>IDEMPOTENCY_CONFLICT</c>: this reference (or order_id) was already used with a different body.</summary>
    public sealed class IdempotencyException : InvalidRequestException
    {
        /// <summary>Creates the error.</summary>
        public IdempotencyException(string message, string code, int httpStatus, string? requestId, IReadOnlyDictionary<string, JsonElement>? details)
            : base(message, code, httpStatus, requestId, details)
        {
        }
    }

    /// <summary>429 <c>RATE_LIMIT_EXCEEDED</c>: too many calls. Wait <see cref="ApiException.RetryAfter"/>.</summary>
    public sealed class RateLimitException : ApiException
    {
        /// <summary>Creates the error.</summary>
        public RateLimitException(string message, string code, int httpStatus, string? requestId, IReadOnlyDictionary<string, JsonElement>? details)
            : base(message, code, httpStatus, requestId, details)
        {
        }
    }

    /// <summary>
    /// No answer from KemyPay: <c>NETWORK_ERROR</c> or <c>TIMEOUT</c> (HTTP status 0). A create call may or may not
    /// have reached KemyPay: send it again with the same reference (or order_id) to get the same object.
    /// </summary>
    public sealed class ApiConnectionException : ApiException
    {
        /// <summary>Creates the error.</summary>
        public ApiConnectionException(string message, string code, string? requestId, Exception? innerException)
            : base(message, code, 0, requestId, null, innerException)
        {
        }
    }

    /// <summary>
    /// The webhook could not be verified: missing or malformed <c>X-KemyPay-Signature</c> header, wrong signature (wrong
    /// secret, or a body changed on the way), or a timestamp outside the tolerance (replayed or delayed delivery).
    /// Answer 400 and do not process the event.
    /// </summary>
    public sealed class SignatureVerificationException : KemyPayException
    {
        /// <summary>Creates the error.</summary>
        public SignatureVerificationException(string message, string? signatureHeader)
            : base(message)
        {
            SignatureHeader = signatureHeader;
        }

        /// <summary>The <c>X-KemyPay-Signature</c> header received (it contains no secret), or null if there was none.</summary>
        public string? SignatureHeader { get; }
    }

    /// <summary>The delivery is correctly signed, but its body is not a KemyPay event (not JSON, or no <c>id</c> / <c>type</c>).</summary>
    public sealed class InvalidWebhookPayloadException : KemyPayException
    {
        /// <summary>Creates the error.</summary>
        public InvalidWebhookPayloadException(string message, Exception? innerException = null)
            : base(message, innerException)
        {
        }
    }
}
