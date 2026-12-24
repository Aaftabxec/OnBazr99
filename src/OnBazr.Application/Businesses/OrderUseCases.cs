using System.Text.RegularExpressions;
using OnBazr.Application.Abstractions;
using OnBazr.Application.Common;
using OnBazr.Application.Sites;
using OnBazr.Domain.Businesses;
using OnBazr.Domain.Common;

namespace OnBazr.Application.Businesses;

public sealed record OrderItemInput(string? Name, int Quantity);
public sealed record PlaceOrderCommand(
    string Subdomain, string? Name, string? Phone, string? Address, string? Note, IReadOnlyList<OrderItemInput>? Items);
public sealed record PlacedOrder(string Reference, string ShopName, long? TotalPaise);

public sealed record OrderLineDto(string Name, string? Price, int Quantity);
public sealed record OrderDto(
    Guid Id, string Reference, string CustomerName, string Phone, string? Address, string? Note,
    IReadOnlyList<OrderLineDto> Lines, long? TotalPaise, string Status, DateTimeOffset CreatedAt);
public sealed record SetOrderStatusCommand(string? Status);

/// <summary>Reads a rupee amount out of free text such as "Rs 1,200", "₹ 500" or "from 99.50". Gives up on anything unclear.</summary>
public static partial class PriceText
{
    [GeneratedRegex(@"\d[\d,]*(?:\.\d{1,2})?")]
    private static partial Regex Number();

    public static long? ToPaise(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var m = Number().Matches(text);
        if (m.Count != 1) return null;   // "500 or 800", "10 x 5": do not guess
        if (!decimal.TryParse(m[0].Value.Replace(",", ""), System.Globalization.NumberStyles.AllowDecimalPoint,
                System.Globalization.CultureInfo.InvariantCulture, out var rupees)) return null;
        var paise = rupees * 100;
        return paise is > 0 and < 100_000_000_00 ? (long)paise : null;
    }
}

/// <summary>Stops one visitor or one shop being flooded with fake orders. In memory, so it resets when the app restarts.</summary>
public sealed class OrderLimiter
{
    public const int PerShopPerHour = 60;
    public const int PerPhonePerShopPerHour = 5;
    private readonly object gate = new();
    private readonly Dictionary<string, (DateTimeOffset Start, int Count)> windows = [];

    public bool TryTake(string key, int max, DateTimeOffset now)
    {
        lock (gate)
        {
            if (windows.Count > 5000)
                foreach (var k in windows.Where(w => now - w.Value.Start >= TimeSpan.FromHours(1)).Select(w => w.Key).ToList()) windows.Remove(k);
            windows.TryGetValue(key, out var w);
            if (now - w.Start >= TimeSpan.FromHours(1)) w = (now, 0);
            if (w.Count >= max) { windows[key] = w; return false; }
            windows[key] = (w.Start, w.Count + 1);
            return true;
        }
    }
}

public sealed class PlaceOrderHandler(
    IBusinessRepository businesses, IOrderRepository orders, IUserRepository users, IOrderAlerts alerts,
    OrderLimiter limiter, IClock clock, IUnitOfWork uow)
{
    public async Task<Result<PlacedOrder>> HandleAsync(PlaceOrderCommand cmd, CancellationToken ct)
    {
        var b = string.IsNullOrWhiteSpace(cmd.Subdomain) ? null : await businesses.GetBySubdomainAsync(cmd.Subdomain.Trim().ToLowerInvariant(), ct);
        var content = b is { HostingMode: HostingMode.Hosted } ? SiteContent.FromJson(b.SiteContentJson) : null;
        // Unpaid, suspended and unknown shops all look the same from outside.
        if (b is null || content is null || !b.IsLive(clock.UtcNow) || !content.OrdersOn)
            return Result<PlacedOrder>.Fail(ErrorKind.NotFound, "This shop is not taking orders right now.");

        if (cmd.Items is null || cmd.Items.Count == 0) return Result<PlacedOrder>.Fail(ErrorKind.Validation, "Your cart is empty.");
        if (cmd.Items.Count > Order.MaxLines) return Result<PlacedOrder>.Fail(ErrorKind.Validation, $"An order can have up to {Order.MaxLines} different products.");

        // Names, prices and totals come from the shop's own product list, never from the visitor's browser.
        var catalogue = content.Products ?? [];
        var lines = new List<OrderLine>();
        foreach (var item in cmd.Items)
        {
            var name = (item.Name ?? "").Trim();
            var product = catalogue.FirstOrDefault(p => string.Equals(p.Name.Trim(), name, StringComparison.OrdinalIgnoreCase));
            if (product is null) return Result<PlacedOrder>.Fail(ErrorKind.Validation, $"\"{Truncate(name)}\" is no longer sold here. Remove it from your cart.");
            var existing = lines.FindIndex(l => l.Name == product.Name);
            if (existing >= 0) lines[existing] = lines[existing] with { Quantity = lines[existing].Quantity + item.Quantity };
            else lines.Add(new OrderLine(product.Name, product.Price, item.Quantity));
        }

        long? total = 0;
        foreach (var l in lines)
        {
            var each = PriceText.ToPaise(l.Price);
            if (each is null || l.Quantity < 1) { total = null; break; }
            total += each.Value * l.Quantity;
        }

        Order order;
        try { order = Order.Create(b.Id, cmd.Name ?? "", cmd.Phone ?? "", cmd.Address, cmd.Note, lines, total, clock.UtcNow); }
        catch (DomainException ex) { return Result<PlacedOrder>.Fail(ErrorKind.Validation, ex.Message); }

        var digits = new string(order.Phone.Where(char.IsAsciiDigit).ToArray());
        if (!limiter.TryTake("shop:" + b.Id, OrderLimiter.PerShopPerHour, clock.UtcNow) ||
            !limiter.TryTake($"phone:{b.Id}:{digits}", OrderLimiter.PerPhonePerShopPerHour, clock.UtcNow))
            return Result<PlacedOrder>.Fail(ErrorKind.Conflict, "Too many orders just now. Please call the shop or try again later.");

        // Look up who to tell before saving, so a failure here cannot lose a saved order.
        var emails = await AlertAddressesAsync(b, ct);

        await orders.AddAsync(order, ct);
        await uow.SaveChangesAsync(ct);

        try
        {
            alerts.Send(emails, b.Name, b.Id, new OrderAlert(
                order.Reference, order.CustomerName, order.Phone, order.Address, order.Note,
                lines.Select(l => $"{l.Quantity} x {l.Name}" + (string.IsNullOrWhiteSpace(l.Price) ? "" : $" ({l.Price})")).ToList(), order.TotalPaise));
        }
        catch { /* the order is saved; the alert is a courtesy and must never undo it */ }

        return Result<PlacedOrder>.Ok(new(order.Reference, content.ShopName, order.TotalPaise));
    }

    /// <summary>The owner and the shop's team logins, once each, active accounts only. OnBazr staff are not told about every shop's orders.</summary>
    private async Task<IReadOnlyList<string>> AlertAddressesAsync(Business b, CancellationToken ct)
    {
        var ids = b.Members.Select(m => m.UserId).ToList();
        if (b.OwnerUserId is { } o) ids.Insert(0, o);
        var emails = new List<string>();
        try
        {
            foreach (var id in ids.Distinct())
                if (await users.GetByIdAsync(id, ct) is { IsActive: true } u && !string.IsNullOrWhiteSpace(u.Email)
                    && !emails.Contains(u.Email, StringComparer.OrdinalIgnoreCase))
                    emails.Add(u.Email);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { /* no alerts is better than no order */ }
        return emails;
    }

    private static string Truncate(string s) => s.Length <= 40 ? s : s[..40] + "...";
}

internal static class OrderAccess
{
    public static OrderDto ToDto(Order o) => new(
        o.Id, o.Reference, o.CustomerName, o.Phone, o.Address, o.Note,
        o.Lines.Select(l => new OrderLineDto(l.Name, l.Price, l.Quantity)).ToList(), o.TotalPaise, o.Status.ToString(), o.CreatedAt);
}

public sealed class ListOrdersHandler(IBusinessRepository businesses, IOrderRepository orders)
{
    public async Task<Result<IReadOnlyList<OrderDto>>> HandleAsync(Guid businessId, CurrentUser caller, CancellationToken ct)
    {
        var b = await businesses.GetByIdAsync(businessId, ct);
        if (b is null) return Result<IReadOnlyList<OrderDto>>.Fail(ErrorKind.NotFound, "Business not found.");
        if (!b.CanBeManagedBy(caller.Id, SiteAccess.IsStaff(caller)))
            return Result<IReadOnlyList<OrderDto>>.Fail(ErrorKind.Forbidden, "You cannot manage this business.");
        var list = await orders.ListForBusinessAsync(b.Id, ct);
        return Result<IReadOnlyList<OrderDto>>.Ok(list.Select(OrderAccess.ToDto).ToList());
    }
}

public sealed class SetOrderStatusHandler(IBusinessRepository businesses, IOrderRepository orders, IClock clock, IUnitOfWork uow)
{
    public async Task<Result<OrderDto>> HandleAsync(Guid businessId, Guid orderId, SetOrderStatusCommand cmd, CurrentUser caller, CancellationToken ct)
    {
        var b = await businesses.GetByIdAsync(businessId, ct);
        if (b is null) return Result<OrderDto>.Fail(ErrorKind.NotFound, "Business not found.");
        if (!b.CanBeManagedBy(caller.Id, SiteAccess.IsStaff(caller)))
            return Result<OrderDto>.Fail(ErrorKind.Forbidden, "You cannot manage this business.");
        // The order must belong to this business, or one shop could change another shop's orders.
        var order = await orders.GetByIdAsync(orderId, ct);
        if (order is null || order.BusinessId != b.Id) return Result<OrderDto>.Fail(ErrorKind.NotFound, "Order not found.");
        if (!Enum.TryParse<OrderStatus>(cmd.Status, ignoreCase: true, out var next) || !Enum.IsDefined(next))
            return Result<OrderDto>.Fail(ErrorKind.Validation, "Unknown status.");
        try { order.SetStatus(next, clock.UtcNow); }
        catch (DomainException ex) { return Result<OrderDto>.Fail(ErrorKind.Conflict, ex.Message); }
        await uow.SaveChangesAsync(ct);
        return Result<OrderDto>.Ok(OrderAccess.ToDto(order));
    }
}
