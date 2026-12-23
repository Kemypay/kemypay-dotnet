namespace KemyPay
{
    /// <summary>
    /// Version of the library. Sent in the <c>User-Agent</c> and <c>X-KemyPay-Client</c> headers of every call, so that you
    /// (and our support) can tell which SDK made it in the API logs of your space.
    /// </summary>
    public static class KemyPayVersion
    {
        /// <summary>The version of this library.</summary>
        public const string Current = "0.1.0";
    }
}
