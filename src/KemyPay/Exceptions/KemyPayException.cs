using System;
using KemyPay.Internal;

namespace KemyPay
{
    /// <summary>
    /// Base of every error the library throws after a call or a webhook check: catch it to handle them all. Wrong
    /// arguments (a malformed amount, a publishable key on the server, an empty id) throw
    /// <see cref="KemyPayArgumentException"/> before any call.
    /// </summary>
    /// <remarks>The message never contains an API key or a webhook secret: any key-like text is masked.</remarks>
    public class KemyPayException : Exception
    {
        /// <summary>Creates the error; the message is masked.</summary>
        public KemyPayException(string message, Exception? innerException = null)
            : base(Redactor.Clean(message), innerException)
        {
        }
    }

    /// <summary>
    /// A wrong argument, refused before anything is sent: a malformed amount, a publishable key passed to the server
    /// client, an empty id, an http:// base URL…
    /// </summary>
    public sealed class KemyPayArgumentException : ArgumentException
    {
        /// <summary>Creates the error; the message is masked.</summary>
        public KemyPayArgumentException(string message, string? paramName = null)
            : base(Redactor.Clean(message), paramName)
        {
        }
    }
}
