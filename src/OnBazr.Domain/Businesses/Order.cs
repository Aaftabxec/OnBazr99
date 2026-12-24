using System.Text.Json;
using OnBazr.Domain.Common;

namespace OnBazr.Domain.Businesses;

public enum OrderStatus { New = 0, Confirmed = 1, Completed = 2, Cancelled = 3 }

/// <summary>One line of an order. Name and price are copied from the shop's product list when the order is placed.</summary>
public sealed record OrderLine(string Name, string? Price, int Quantity);

/// <summary>
/// An order a visitor placed on a shop's website. The shop and the customer settle payment between themselves
/// (at the shop or on delivery); OnBazr only passes the order on.
/// </summary>
public class Order : Entity
{
    public const int MaxLines = 30;
    public const int MaxQuantity = 20;

    private Order() { }

    public Guid BusinessId { get; private set; }
    public string CustomerName { get; private set; } = "";
    public string Phone { get; private set; } = "";
    public string? Address { get; private set; }
    public string? Note { get; private set; }
    public string ItemsJson { get; private set; } = "[]";
    /// <summary>Total in paise when every product had a price we could read, otherwise null.</summary>
    public long? TotalPaise { get; private set; }
    public OrderStatus Status { get; private set; } = OrderStatus.New;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>A short reference the customer and the shop can both quote.</summary>
    public string Reference => Id.ToString("N")[..8].ToUpperInvariant();

    public IReadOnlyList<OrderLine> Lines =>
        JsonSerializer.Deserialize<List<OrderLine>>(ItemsJson, JsonSerializerOptions.Web) ?? [];

    public static Order Create(
        Guid businessId, string customerName, string phone, string? address, string? note,
        IReadOnlyList<OrderLine> lines, long? totalPaise, DateTimeOffset now)
    {
        customerName = (customerName ?? "").Trim();
        phone = (phone ?? "").Trim();
        address = string.IsNullOrWhiteSpace(address) ? null : address.Trim();
        note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();

        if (customerName.Length is 0 or > 80) throw new DomainException("Please enter your name (up to 80 characters).");
        var digits = phone.Count(char.IsAsciiDigit);
        if (digits is < 7 or > 15 || phone.Length > 20 || phone.Any(c => !(char.IsAsciiDigit(c) || c is '+' or ' ' or '-' or '(' or ')')))
            throw new DomainException("Please enter a phone number the shop can call (7 to 15 digits).");
        if (address is { Length: > 300 }) throw new DomainException("The address is too long (300 characters).");
        if (note is { Length: > 300 }) throw new DomainException("The note is too long (300 characters).");
        if (lines.Count == 0) throw new DomainException("Your cart is empty.");
        if (lines.Count > MaxLines) throw new DomainException($"An order can have up to {MaxLines} different products.");
        if (lines.Any(l => l.Quantity is < 1 or > MaxQuantity)) throw new DomainException($"Quantity must be between 1 and {MaxQuantity}.");
        if (totalPaise is < 0) throw new DomainException("Bad total.");

        return new Order
        {
            BusinessId = businessId, CustomerName = customerName, Phone = phone, Address = address, Note = note,
            ItemsJson = JsonSerializer.Serialize(lines, JsonSerializerOptions.Web), TotalPaise = totalPaise,
            CreatedAt = now, UpdatedAt = now
        };
    }

    /// <summary>New orders are confirmed or cancelled; confirmed ones are completed or cancelled. Finished orders stay as they are.</summary>
    public void SetStatus(OrderStatus next, DateTimeOffset now)
    {
        var ok = (Status, next) switch
        {
            (OrderStatus.New, OrderStatus.Confirmed or OrderStatus.Cancelled) => true,
            (OrderStatus.Confirmed, OrderStatus.Completed or OrderStatus.Cancelled) => true,
            _ => false
        };
        if (!ok) throw new DomainException($"An order that is {Status.ToString().ToLowerInvariant()} cannot be marked {next.ToString().ToLowerInvariant()}.");
        Status = next;
        UpdatedAt = now;
    }
}
