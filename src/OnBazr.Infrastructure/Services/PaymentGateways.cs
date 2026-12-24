using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using OnBazr.Application.Abstractions;

namespace OnBazr.Infrastructure.Services;

public sealed class PaymentOptions
{
    /// <summary>Base yearly price in rupees, before GST.</summary>
    public long AnnualFeeRupees { get; set; } = 5000;
    public int GstPercent { get; set; } = 18;
    public RazorpayOptions Razorpay { get; set; } = new();
}

public sealed class RazorpayOptions
{
    public string KeyId { get; set; } = "";
    public string KeySecret { get; set; } = "";
    /// <summary>The secret you type into Razorpay's webhook settings. Without it, webhooks are refused.</summary>
    public string WebhookSecret { get; set; } = "";
    public bool IsSet => !string.IsNullOrWhiteSpace(KeyId) && !string.IsNullOrWhiteSpace(KeySecret);
}

/// <summary>Razorpay Orders API. The secret key stays on the server; the browser only ever gets the public key id.</summary>
public sealed class RazorpayGateway(HttpClient http, IOptions<PaymentOptions> options) : IPaymentGateway
{
    private const string Api = "https://api.razorpay.com/v1/";
    private RazorpayOptions Keys => options.Value.Razorpay;

    public bool IsEnabled => Keys.IsSet;
    public string ProviderName => "razorpay";
    public string PublicKey => Keys.KeyId;

    private HttpRequestMessage Request(HttpMethod method, string path, object? body = null)
    {
        var req = new HttpRequestMessage(method, Api + path);
        req.Headers.Authorization = new AuthenticationHeaderValue(
            "Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{Keys.KeyId}:{Keys.KeySecret}")));
        if (body is not null) req.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
        return req;
    }

    private async Task<JsonDocument> SendAsync(HttpRequestMessage req, CancellationToken ct)
    {
        using var res = await http.SendAsync(req, ct);
        var text = await res.Content.ReadAsStringAsync(ct);
        // The provider's error text can name account details, so it is not passed on to the browser.
        if (!res.IsSuccessStatusCode) throw new InvalidOperationException($"Razorpay answered {(int)res.StatusCode}.");
        return JsonDocument.Parse(text);
    }

    public async Task<GatewayOrder> CreateOrderAsync(long amountPaise, string currency, string receipt, CancellationToken ct)
    {
        using var doc = await SendAsync(Request(HttpMethod.Post, "orders", new { amount = amountPaise, currency, receipt }), ct);
        var root = doc.RootElement;
        return new GatewayOrder(root.GetProperty("id").GetString()!, root.GetProperty("amount").GetInt64());
    }

    public async Task<GatewayOrderStatus> GetOrderAsync(string orderId, CancellationToken ct)
    {
        if (orderId.Any(c => !(char.IsAsciiLetterOrDigit(c) || c == '_'))) throw new ArgumentException("Bad order id.");
        using var doc = await SendAsync(Request(HttpMethod.Get, $"orders/{orderId}"), ct);
        var o = doc.RootElement;
        var paid = o.GetProperty("status").GetString() == "paid";
        string? paymentId = null;
        if (paid)
        {
            using var list = await SendAsync(Request(HttpMethod.Get, $"orders/{orderId}/payments"), ct);
            foreach (var item in list.RootElement.GetProperty("items").EnumerateArray())
                if (item.GetProperty("status").GetString() == "captured") { paymentId = item.GetProperty("id").GetString(); break; }
        }
        return new GatewayOrderStatus(o.GetProperty("id").GetString()!, o.GetProperty("amount").GetInt64(),
            o.GetProperty("amount_paid").GetInt64(), paid, paymentId);
    }
}

/// <summary>
/// Development only: pretends every order is paid so the whole flow can be tried without real money.
/// It is never registered outside the Development environment.
/// </summary>
public sealed class SimulatedPaymentGateway : IPaymentGateway
{
    private readonly ConcurrentDictionary<string, long> orders = new();

    public bool IsEnabled => true;
    public string ProviderName => "simulated";
    public string PublicKey => "simulated";

    public Task<GatewayOrder> CreateOrderAsync(long amountPaise, string currency, string receipt, CancellationToken ct)
    {
        var id = "order_sim" + Guid.NewGuid().ToString("N")[..14];
        orders[id] = amountPaise;
        return Task.FromResult(new GatewayOrder(id, amountPaise));
    }

    public Task<GatewayOrderStatus> GetOrderAsync(string orderId, CancellationToken ct) =>
        orders.TryGetValue(orderId, out var amount)
            ? Task.FromResult(new GatewayOrderStatus(orderId, amount, amount, true, "pay_sim" + orderId[^8..]))
            : throw new InvalidOperationException("Unknown simulated order.");
}

/// <summary>Used when no provider keys are set: nothing can be paid online, and the dashboard says so.</summary>
public sealed class NoPaymentGateway : IPaymentGateway
{
    public bool IsEnabled => false;
    public string ProviderName => "none";
    public string PublicKey => "";
    public Task<GatewayOrder> CreateOrderAsync(long amountPaise, string currency, string receipt, CancellationToken ct) =>
        throw new InvalidOperationException("Online payment is not set up.");
    public Task<GatewayOrderStatus> GetOrderAsync(string orderId, CancellationToken ct) =>
        throw new InvalidOperationException("Online payment is not set up.");
}
