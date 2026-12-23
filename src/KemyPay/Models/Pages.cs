using System.Collections;
using System.Collections.Generic;

namespace KemyPay
{
    /// <summary>
    /// One page of a list with page numbers (payment sessions, mobile money payments and payment links), newest first.
    /// Iterate over it with <c>foreach</c>.
    /// </summary>
    /// <typeparam name="T">Type of the objects.</typeparam>
    public sealed class Page<T> : IReadOnlyList<T>
    {
        internal Page(IReadOnlyList<T> data, int pageNumber, int limit, int total, int pages, ResponseInfo lastResponse)
        {
            Data = data;
            PageNumber = pageNumber;
            Limit = limit;
            Total = total;
            Pages = pages;
            LastResponse = lastResponse;
        }

        /// <summary>The objects of this page.</summary>
        public IReadOnlyList<T> Data { get; }

        /// <summary>Number of this page, from 1.</summary>
        public int PageNumber { get; }

        /// <summary>Objects per page.</summary>
        public int Limit { get; }

        /// <summary>Total number of objects, all pages together.</summary>
        public int Total { get; }

        /// <summary>Number of pages.</summary>
        public int Pages { get; }

        /// <summary>The answer of this page (HTTP status, request id).</summary>
        public ResponseInfo LastResponse { get; }

        /// <summary>True when another page follows.</summary>
        public bool HasMore => PageNumber < Pages;

        /// <summary>Page number to ask for next, or null on the last page.</summary>
        public int? NextPage => HasMore ? PageNumber + 1 : (int?)null;

        /// <inheritdoc />
        public int Count => Data.Count;

        /// <inheritdoc />
        public T this[int index] => Data[index];

        /// <inheritdoc />
        public IEnumerator<T> GetEnumerator() => Data.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    /// <summary>
    /// One page of a list with a cursor (crypto payments), newest first. Send <see cref="NextCursor"/> back as
    /// <c>Cursor</c> for the next page; null means this is the last page.
    /// </summary>
    /// <typeparam name="T">Type of the objects.</typeparam>
    public sealed class CursorPage<T> : IReadOnlyList<T>
    {
        internal CursorPage(IReadOnlyList<T> data, string? nextCursor, ResponseInfo lastResponse)
        {
            Data = data;
            NextCursor = nextCursor;
            LastResponse = lastResponse;
        }

        /// <summary>The objects of this page.</summary>
        public IReadOnlyList<T> Data { get; }

        /// <summary>Cursor of the next page, or null on the last page.</summary>
        public string? NextCursor { get; }

        /// <summary>The answer of this page (HTTP status, request id).</summary>
        public ResponseInfo LastResponse { get; }

        /// <summary>True when another page follows.</summary>
        public bool HasMore => NextCursor is not null;

        /// <inheritdoc />
        public int Count => Data.Count;

        /// <inheritdoc />
        public T this[int index] => Data[index];

        /// <inheritdoc />
        public IEnumerator<T> GetEnumerator() => Data.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
