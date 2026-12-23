using System;
using System.Collections.Concurrent;

namespace AcmeShop;

/// <summary>An order of the shop. <c>Status</c>: pending, paid, expired or cancelled.</summary>
public sealed record Order(string Reference, string SessionId, string Status, DateTimeOffset? PaidAt);

/// <summary>
/// The "database" of the example: orders and processed webhook events, in memory. Use your real database in
/// production (with a unique index on the event id).
/// </summary>
public sealed class OrderStore
{
    private readonly ConcurrentDictionary<string, Order> _orders = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, DateTimeOffset> _events = new(StringComparer.Ordinal);

    public Order? Find(string reference) => _orders.TryGetValue(reference, out var order) ? order : null;

    public void Save(Order order) => _orders[order.Reference] = order;

    /// <summary>Marks the order paid once; returns false if it already was (never ship twice).</summary>
    public bool MarkPaid(string reference)
    {
        while (_orders.TryGetValue(reference, out var order))
        {
            if (order.Status == "paid")
            {
                return false;
            }

            if (_orders.TryUpdate(reference, order with { Status = "paid", PaidAt = DateTimeOffset.UtcNow }, order))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Remembers an event id; false if it was already processed (a webhook can be delivered more than once).</summary>
    public bool MarkEventProcessed(string eventId) => _events.TryAdd(eventId, DateTimeOffset.UtcNow);
}
