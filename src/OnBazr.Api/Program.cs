using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using OnBazr.Application.Abstractions;
using OnBazr.Application.Auth;
using OnBazr.Application.Businesses;
using OnBazr.Application.Common;
using OnBazr.Application.Sites;
using OnBazr.Application.Users;
using OnBazr.Domain.Businesses;
using OnBazr.Domain.Users;
using OnBazr.Infrastructure;
using OnBazr.Infrastructure.Services;

var builder = WebApplication.CreateBuilder(args);

// Secrets live in Azure Key Vault when KeyVault:VaultUrl is set (the web app's managed identity reads them).
// Secret names use "--" for ":", for example Security--JwtKey. Without a vault, normal configuration is used.
var vaultUrl = builder.Configuration["KeyVault:VaultUrl"];
if (!string.IsNullOrWhiteSpace(vaultUrl))
    builder.Configuration.AddAzureKeyVault(new Uri(vaultUrl), new Azure.Identity.DefaultAzureCredential());
var isDev = builder.Environment.IsDevelopment();

builder.Services.AddOnBazr(builder.Configuration, isDev);
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();

var security = builder.Configuration.GetSection("Security").Get<SecurityOptions>() ?? new SecurityOptions();
if (security.JwtKey.Length < 32 || security.OtpPepper.Length < 16)
    throw new InvalidOperationException("Security:JwtKey (32+ chars) and Security:OtpPepper (16+ chars) must be configured.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = security.JwtIssuer,
            ValidAudience = security.JwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(security.JwtKey)),
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = "email",
            RoleClaimType = "role"
        };
        // A token lasts hours, so recheck the account: switching someone off or changing their role takes effect at once.
        o.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var users = context.HttpContext.RequestServices.GetRequiredService<IUserRepository>();
                var user = Guid.TryParse(context.Principal?.FindFirstValue("sub"), out var id)
                    ? await users.GetByIdAsync(id, context.HttpContext.RequestAborted) : null;
                // The password stamp means a changed or reset password signs the old sessions out too.
                if (user is null || !user.IsActive || user.Role.ToString() != context.Principal?.FindFirstValue("role") ||
                    OnBazr.Application.Auth.PasswordStamp.Of(user.PasswordHash) != context.Principal?.FindFirstValue("pv"))
                    context.Fail("The account has changed. Sign in again.");
            }
        };
    });
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("Staff", p => p.RequireRole(nameof(UserRole.Admin), nameof(UserRole.Manager)))
    .AddPolicy("Admin", p => p.RequireRole(nameof(UserRole.Admin)));

if (builder.Configuration.GetValue("Reminders:Enabled", true))
    builder.Services.AddHostedService<OnBazr.Api.RenewalReminderService>();

var origins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<OnBazr.Infrastructure.Persistence.OnBazrDbContext>();
    if (db.Database.IsSqlite())
    {
        // Temporary single-instance option: create the schema directly, no migrations.
        var dataSource = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(db.Database.GetConnectionString()).DataSource;
        var dir = Path.GetDirectoryName(Path.GetFullPath(dataSource));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        await db.Database.EnsureCreatedAsync();
        await OnBazr.Infrastructure.Persistence.SqliteUpgrades.ApplyAsync(db);
    }
    else await db.Database.MigrateAsync();
    await OnBazr.Infrastructure.Persistence.Seeder.SeedAsync(db, app.Configuration["Seed:AdminEmail"], default,
        app.Configuration["Seed:AdminPassword"], scope.ServiceProvider.GetRequiredService<IPasswordHasher>());
    var seedRoot = new[] { app.Configuration["Sites:SeedFrom"], Path.Combine(AppContext.BaseDirectory, "sites") }
        .FirstOrDefault(d => !string.IsNullOrWhiteSpace(d) && Directory.Exists(d));
    await OnBazr.Infrastructure.Persistence.SiteSeeder.SeedAsync(db,
        scope.ServiceProvider.GetRequiredService<OnBazr.Application.Sites.ISiteStorage>(),
        scope.ServiceProvider.GetRequiredService<OnBazr.Application.Abstractions.IClock>(), seedRoot);
}

app.UseExceptionHandler();

// A malformed request body is the caller's mistake: answer 400, not 500.
app.Use(async (ctx, next) =>
{
    try { await next(ctx); }
    catch (BadHttpRequestException) when (!ctx.Response.HasStarted)
    {
        ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
        await ctx.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = 400, Title = "Bad Request", Detail = "The request was not valid. Check the fields and try again."
        });
    }
});

// Private screens and the API must never appear in search results (robots.txt alone does not guarantee that).
app.Use(async (ctx, next) =>
{
    var p = ctx.Request.Path;
    if (p.StartsWithSegments("/api") || p.StartsWithSegments("/admin") || p.StartsWithSegments("/login") || p.StartsWithSegments("/manage"))
        ctx.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
    await next(ctx);
});
if (isDev) app.MapOpenApi();
var baseDomain = (app.Configuration["Platform:BaseDomain"] ?? "localhost").ToLowerInvariant();

// Shop sites: <shop>.<base domain> and custom domains are served from stored static files.
app.Use(async (ctx, next) =>
{
    var host = ctx.Request.Host.Host.ToLowerInvariant();
    if (host == baseDomain || host == "www." + baseDomain || System.Net.IPAddress.TryParse(host, out _) ||
        (!HttpMethods.IsGet(ctx.Request.Method) && !HttpMethods.IsHead(ctx.Request.Method)))
    {
        await next(ctx);
        return;
    }
    string? sub = null, custom = null;
    if (host.EndsWith("." + baseDomain) && host.Length > baseDomain.Length + 1 &&
        !host[..^(baseDomain.Length + 1)].Contains('.')) sub = host[..^(baseDomain.Length + 1)];
    else if (!host.EndsWith("." + baseDomain)) custom = host.StartsWith("www.") ? host[4..] : host;
    await WriteSiteAsync(ctx, sub, custom, ctx.Request.Path.Value ?? "/", $"{SchemeFor(ctx)}://{ctx.Request.Host}/");
});

// The directory home page gets its canonical address and listings added for search engines.
// This runs before the static files, which would otherwise serve index.html unchanged.
app.Use(async (ctx, next) =>
{
    var page = app.Environment.WebRootFileProvider.GetFileInfo("index.html");
    if ((ctx.Request.Path != "/" && ctx.Request.Path != "/index.html") || !page.Exists ||
        (!HttpMethods.IsGet(ctx.Request.Method) && !HttpMethods.IsHead(ctx.Request.Method)))
    {
        await next(ctx);
        return;
    }
    using var reader = new StreamReader(page.CreateReadStream());
    var listings = await ctx.RequestServices.GetRequiredService<SearchBusinessesHandler>()
        .HandleAsync(new BusinessSearchCriteria(null, null, null, null, null, 1, 50), ctx.RequestAborted);
    var html = SeoDocuments.DirectoryPage(await reader.ReadToEndAsync(ctx.RequestAborted), PlatformBase(ctx), listings.Items);
    ctx.Response.ContentType = "text/html; charset=utf-8";
    ctx.Response.Headers["Cache-Control"] = "no-cache";
    if (!HttpMethods.IsHead(ctx.Request.Method)) await ctx.Response.WriteAsync(html, ctx.RequestAborted);
});
app.UseDefaultFiles();
app.UseStaticFiles();
// Explicit routing after static files: otherwise the SPA fallback route matches first and static files are skipped.
app.UseRouting();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

// Health check: no database call, so probes never wake or load the database.
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

var api = app.MapGroup("/api");

api.MapPost("/auth/login", async ([FromBody] LoginCommand cmd, LoginHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(cmd, ct), t => Results.Ok(t)));

api.MapPost("/auth/signup", async ([FromBody] SignUpCommand cmd, SignUpHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(cmd, ct), t => Results.Ok(t)));

api.MapPost("/auth/code/request", async ([FromBody] RequestOtpCommand cmd, RequestOtpHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(cmd, ct), _ => Results.Ok(new { sent = true })));

api.MapPost("/auth/code/verify", async ([FromBody] VerifyOtpCommand cmd, VerifyOtpHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(cmd, ct), t => Results.Ok(t)));

api.MapPost("/auth/signup-code/request", async ([FromBody] RequestSignUpCodeCommand cmd, RequestSignUpCodeHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(cmd, ct), _ => Results.Ok(new { sent = true })));

api.MapPost("/auth/signup-code/verify", async ([FromBody] VerifySignUpCodeCommand cmd, VerifySignUpCodeHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(cmd, ct), t => Results.Ok(t)));

api.MapPut("/users/password", async (
    [FromBody] SetPasswordCommand cmd, ClaimsPrincipal user, SetPasswordHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(cmd, Caller(user), ct), _ => Results.Ok(new { saved = true }))).RequireAuthorization("Admin");

api.MapGet("/categories", async (ListCategoriesHandler h, CancellationToken ct) =>
    Results.Ok(await h.HandleAsync(ct)));

api.MapGet("/businesses", async (
    string? q, string? area, string? category, string? payment, decimal? maxPrice, int? page, int? pageSize,
    SearchBusinessesHandler h, CancellationToken ct) =>
    Results.Ok(await h.HandleAsync(new BusinessSearchCriteria(q, area, category, payment, maxPrice, page ?? 1, pageSize ?? 20), ct)));

api.MapPost("/businesses", async (
    [FromBody] RegisterBusinessCommand cmd, ClaimsPrincipal user, RegisterBusinessHandler h, CancellationToken ct) =>
{
    var caller = new CurrentUser(
        Guid.Parse(user.FindFirstValue("sub")!),
        Enum.Parse<UserRole>(user.FindFirstValue("role")!));
    return ToHttp(await h.HandleAsync(cmd, caller, ct), id => Results.Created($"/api/businesses/{id}", new { id }));
}).RequireAuthorization("Staff");

api.MapDelete("/businesses/{id:guid}", async (Guid id, ClaimsPrincipal user, RemoveBusinessHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(id, Caller(user), ct), _ => Results.NoContent())).RequireAuthorization("Admin");

api.MapPost("/businesses/{id:guid}/payments", async (
    Guid id, ClaimsPrincipal user, RecordPaymentHandler h, CancellationToken ct) =>
{
    var caller = new CurrentUser(
        Guid.Parse(user.FindFirstValue("sub")!),
        Enum.Parse<UserRole>(user.FindFirstValue("role")!));
    return ToHttp(await h.HandleAsync(id, caller, ct), p => Results.Ok(p));
}).RequireAuthorization("Staff");

api.MapPost("/businesses/{id:guid}/payment-reminder", async (
    Guid id, ClaimsPrincipal user, SendPaymentWaitingReminderHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(id, Caller(user), ct), r => Results.Ok(r))).RequireAuthorization("Staff");

// Staff contact a business: an email to its owner, and a note of each phone call.
api.MapPost("/businesses/{id:guid}/notification", async (
    Guid id, [FromBody] NoticeRequest body, ClaimsPrincipal user, SendNotificationHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(id, body.Subject, body.Message, Caller(user), ct), r => Results.Ok(r))).RequireAuthorization("Staff");
api.MapGet("/businesses/{id:guid}/calls", async (
    Guid id, ClaimsPrincipal user, ListCallsHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(id, Caller(user), ct), r => Results.Ok(r))).RequireAuthorization("Staff");
api.MapPost("/businesses/{id:guid}/calls", async (
    Guid id, [FromBody] CallRequest body, ClaimsPrincipal user, AddCallHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(id, body.Phone, body.Remark, Caller(user), ct), r => Results.Ok(r))).RequireAuthorization("Staff");

api.MapGet("/templates", (string? category, ListTemplatesHandler h) => Results.Ok(h.Handle(category)));

// A business owner asks to be listed; staff approve (which creates the shop, waiting for payment) or reject.
api.MapPost("/business-requests", async (
    [FromBody] SubmitRequestCommand cmd, ClaimsPrincipal user, SubmitRequestHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(cmd, Caller(user), ct), r => Results.Created($"/api/business-requests/{r.Id}", r))).RequireAuthorization();

api.MapGet("/business-requests", async (ClaimsPrincipal user, ListRequestsHandler h, CancellationToken ct) =>
    Results.Ok(await h.HandleAsync(Caller(user), ct))).RequireAuthorization();

api.MapPost("/business-requests/{id:guid}/approve", async (
    Guid id, [FromBody] ReviewRequestCommand cmd, ClaimsPrincipal user, ApproveRequestHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(id, cmd, Caller(user), ct), r => Results.Ok(r))).RequireAuthorization("Staff");

api.MapPost("/business-requests/{id:guid}/reject", async (
    Guid id, [FromBody] ReviewRequestCommand cmd, ClaimsPrincipal user, RejectRequestHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(id, cmd, Caller(user), ct), r => Results.Ok(r))).RequireAuthorization("Staff");

// Online payment of the yearly fee by the owner. The amount is fixed on the server and a payment only counts once the
// provider itself says the order is paid.
api.MapGet("/businesses/{id:guid}/payments/quote", async (Guid id, ClaimsPrincipal user, GetPaymentQuoteHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(id, Caller(user), ct), q => Results.Ok(q))).RequireAuthorization();

api.MapPost("/businesses/{id:guid}/payments/online", async (Guid id, ClaimsPrincipal user, StartOnlinePaymentHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(id, Caller(user), ct), o => Results.Ok(o))).RequireAuthorization();

api.MapPost("/businesses/{id:guid}/payments/online/confirm", async (
    Guid id, [FromBody] ConfirmPaymentRequest body, ClaimsPrincipal user, ConfirmOnlinePaymentHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(id, body.OrderId, Caller(user), ct), p => Results.Ok(p))).RequireAuthorization();

// Razorpay calls this by itself when a payment succeeds, so a shop goes live even if the owner closed the page.
// It is anonymous on purpose: the signature on the body is the proof, and the order is re-checked with Razorpay.
api.MapPost("/payments/razorpay/webhook", async (
    HttpRequest req, IOptions<PaymentOptions> opts, ConfirmOnlinePaymentHandler h, ILogger<Program> log, CancellationToken ct) =>
{
    var secret = opts.Value.Razorpay.WebhookSecret;
    if (string.IsNullOrWhiteSpace(secret)) return Results.NotFound();
    if (req.ContentLength is > 100_000) return Results.StatusCode(413);

    using var ms = new MemoryStream();
    await req.Body.CopyToAsync(ms, ct);
    var body = ms.ToArray();
    if (!WebhookSignature.IsValid(secret, body, req.Headers["X-Razorpay-Signature"].ToString()))
        return Results.Unauthorized();

    string? orderId = null;
    try
    {
        using var doc = System.Text.Json.JsonDocument.Parse(body);
        var root = doc.RootElement;
        var ev = root.TryGetProperty("event", out var e) ? e.GetString() : null;
        if (ev is not ("payment.captured" or "order.paid")) return Results.Ok();   // other events need no action
        var payload = root.GetProperty("payload");
        orderId = payload.TryGetProperty("payment", out var p) ? p.GetProperty("entity").GetProperty("order_id").GetString()
                : payload.GetProperty("order").GetProperty("entity").GetProperty("id").GetString();
    }
    catch (Exception ex) when (ex is System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException)
    {
        return Results.BadRequest();
    }

    var r = await h.HandleWebhookAsync(orderId ?? "", ct);
    if (r.IsSuccess || r.Error!.Kind is ErrorKind.NotFound or ErrorKind.Conflict) return Results.Ok();   // nothing more to do; do not make Razorpay retry
    log.LogWarning("Razorpay webhook could not be applied for order {OrderId}: {Reason}", orderId, r.Error!.Message);
    return Results.StatusCode(503);   // Razorpay will try again later
});

// Payment history and invoices, for the shop's owner and OnBazr staff.
api.MapGet("/businesses/{id:guid}/payments", async (Guid id, ClaimsPrincipal user, ListPaymentsHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(id, Caller(user), ct), p => Results.Ok(p))).RequireAuthorization();

api.MapGet("/businesses/{id:guid}/payments/{paymentId:guid}/invoice", async (
    Guid id, Guid paymentId, ClaimsPrincipal user, GetInvoiceHandler h, HttpContext ctx, CancellationToken ct) =>
{
    ctx.Response.Headers["Cache-Control"] = "no-store";
    return ToHttp(await h.HandleAsync(id, paymentId, Caller(user), ct), html => Results.Content(html, "text/html; charset=utf-8"));
}).RequireAuthorization();

// Orders. Visitors place them without signing in; the shop's owner and team see and manage them.
api.MapPost("/sites/{subdomain}/orders", async (string subdomain, [FromBody] PlaceOrderBody body, PlaceOrderHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(new PlaceOrderCommand(subdomain, body.Name, body.Phone, body.Address, body.Note, body.Items), ct),
        o => Results.Ok(new { reference = o.Reference, shopName = o.ShopName, totalPaise = o.TotalPaise })));

api.MapGet("/businesses/{id:guid}/orders", async (Guid id, ClaimsPrincipal user, ListOrdersHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(id, Caller(user), ct), o => Results.Ok(o))).RequireAuthorization();

api.MapPost("/businesses/{id:guid}/orders/{orderId:guid}/status", async (
    Guid id, Guid orderId, [FromBody] SetOrderStatusCommand cmd, ClaimsPrincipal user, SetOrderStatusHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(id, orderId, cmd, Caller(user), ct), o => Results.Ok(o))).RequireAuthorization();

api.MapGet("/my/businesses", async (ClaimsPrincipal user, ListMyBusinessesHandler h, CancellationToken ct) =>
    Results.Ok(await h.HandleAsync(Caller(user), ct))).RequireAuthorization();

api.MapGet("/businesses/{id:guid}/listing", async (Guid id, ClaimsPrincipal user, GetListingHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(id, Caller(user), ct), r => Results.Ok(r))).RequireAuthorization();

api.MapPut("/businesses/{id:guid}/listing", async (
    Guid id, [FromBody] UpdateListingCommand cmd, ClaimsPrincipal user, UpdateListingHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(id, cmd, Caller(user), ct), r => Results.Ok(r))).RequireAuthorization();

api.MapGet("/staff", async (ClaimsPrincipal user, ListStaffHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(Caller(user), ct), r => Results.Ok(r))).RequireAuthorization("Admin");

api.MapPost("/staff", async ([FromBody] AddStaffCommand cmd, ClaimsPrincipal user, AddStaffHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(cmd, Caller(user), ct), r => Results.Ok(r))).RequireAuthorization("Admin");

api.MapPut("/staff/{id:guid}", async (Guid id, [FromBody] UpdateStaffCommand cmd, ClaimsPrincipal user, UpdateStaffHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(id, cmd, Caller(user), ct), r => Results.Ok(r))).RequireAuthorization("Admin");

api.MapDelete("/staff/{id:guid}", async (Guid id, ClaimsPrincipal user, RemoveStaffHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(id, Caller(user), ct), r => Results.Ok(r))).RequireAuthorization("Admin");

api.MapGet("/businesses/{id:guid}/team",async (Guid id, ClaimsPrincipal user, GetTeamHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(id, Caller(user), ct), r => Results.Ok(r))).RequireAuthorization();

api.MapPost("/businesses/{id:guid}/team", async (
    Guid id, [FromBody] AddTeamMemberCommand cmd, ClaimsPrincipal user, AddTeamMemberHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(id, cmd, Caller(user), ct), r => Results.Ok(r))).RequireAuthorization();

api.MapDelete("/businesses/{id:guid}/team/{userId:guid}", async (
    Guid id, Guid userId, ClaimsPrincipal user, RemoveTeamMemberHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(id, userId, Caller(user), ct), r => Results.Ok(r))).RequireAuthorization();

api.MapGet("/businesses/{id:guid}/site", async (Guid id, ClaimsPrincipal user, GetSiteHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(id, Caller(user), ct), r => Results.Ok(r))).RequireAuthorization();

api.MapPut("/businesses/{id:guid}/site/template", async (
    Guid id, [FromBody] ApplyTemplateRequest req, ClaimsPrincipal user, ApplyTemplateHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(id, req.TemplateId, req.Content, Caller(user), ct), _ => Results.Ok(new { saved = true })))
    .RequireAuthorization();

api.MapPost("/businesses/{id:guid}/site/preview", async (
    Guid id, [FromBody] ApplyTemplateRequest req, ClaimsPrincipal user, PreviewTemplateHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(id, req.TemplateId, req.Content, Caller(user), ct), html => Results.Ok(new { html })))
    .RequireAuthorization();

api.MapPost("/businesses/{id:guid}/site/images", async (
    Guid id, IFormFile file, ClaimsPrincipal user, UploadImageHandler h, CancellationToken ct) =>
{
    using var buffer = new MemoryStream();
    await file.CopyToAsync(buffer, ct);
    return ToHttp(await h.HandleAsync(id, buffer.ToArray(), Caller(user), ct), path => Results.Ok(new { path }));
}).RequireAuthorization().DisableAntiforgery()
  .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(SiteImages.MaxBytes + 64 * 1024));

api.MapGet("/businesses/{id:guid}/site/images/{name}", async (
    Guid id, string name, ClaimsPrincipal user, GetImageHandler h, CancellationToken ct) =>
    ToHttp(await h.HandleAsync(id, name, Caller(user), ct), bytes => Results.Bytes(bytes, ContentTypes.For(name))))
    .RequireAuthorization();

api.MapPost("/businesses/{id:guid}/site/upload", async (
    Guid id, IFormFile file, ClaimsPrincipal user, UploadSiteHandler h, CancellationToken ct) =>
{
    await using var stream = file.OpenReadStream();
    return ToHttp(await h.HandleAsync(id, stream, Caller(user), ct), n => Results.Ok(new { files = n }));
}).RequireAuthorization().DisableAntiforgery()
  .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(SiteArchive.MaxZipBytes + 1024 * 1024));

// The home page "Deals / Offers" cards. Kept in a small file (no database change); only an Admin can change the list.
// The admin screen sends the whole list each time, so adding, editing, reordering and removing are all one save.
var dealsFile = Path.Combine(app.Environment.ContentRootPath, "App_Data", "deals.json");
var dealsLock = new SemaphoreSlim(1, 1);

api.MapGet("/deals", async (CancellationToken ct) =>
{
    if (!File.Exists(dealsFile)) return Results.Ok(new DealsRequest([]));
    try
    {
        var saved = System.Text.Json.JsonSerializer.Deserialize<DealsRequest>(await File.ReadAllTextAsync(dealsFile, ct));
        return Results.Ok(saved ?? new DealsRequest([]));
    }
    catch (System.Text.Json.JsonException) { return Results.Ok(new DealsRequest([])); }
});

api.MapPut("/deals", async ([FromBody] DealsRequest req, CancellationToken ct) =>
{
    static bool SafeUrl(string s) =>
        s.Length == 0 || s.StartsWith("https://") || s.StartsWith("http://") || (s.StartsWith('/') && !s.StartsWith("//"));
    var items = (req.Items ?? []).Select(d => new CleanDeal(
        (d.Title ?? "").Trim(), (d.Text ?? "").Trim(), (d.ImageUrl ?? "").Trim(), (d.ButtonText ?? "").Trim(), (d.Link ?? "").Trim())).ToList();
    if (items.Count > 12) return Results.Problem("Use 12 deals or fewer.", statusCode: 400);
    foreach (var d in items)
    {
        if (d.Title.Length is 0 or > 80) return Results.Problem("Every deal needs a title of 80 characters or fewer.", statusCode: 400);
        if (d.Text.Length > 200) return Results.Problem("Deal text must be 200 characters or fewer.", statusCode: 400);
        if (d.ButtonText.Length > 30) return Results.Problem("Button text must be 30 characters or fewer.", statusCode: 400);
        if (d.ImageUrl.Length > 500 || d.Link.Length > 500 || !SafeUrl(d.ImageUrl) || !SafeUrl(d.Link))
            return Results.Problem("Image and link must be web addresses starting with https:// (or a path starting with /).", statusCode: 400);
    }
    var saved = new DealsRequest(items.Select(d => new DealItem(d.Title, d.Text, d.ImageUrl, d.ButtonText, d.Link)).ToList());
    await dealsLock.WaitAsync(ct);
    try
    {
        Directory.CreateDirectory(Path.GetDirectoryName(dealsFile)!);
        await File.WriteAllTextAsync(dealsFile, System.Text.Json.JsonSerializer.Serialize(saved), ct);
    }
    finally { dealsLock.Release(); }
    return Results.Ok(saved);
}).RequireAuthorization("Admin");

// Pictures and short videos for the deal cards. Admin uploads; everyone can view. Names are random, types are checked by content.
var dealMediaDir = Path.Combine(app.Environment.ContentRootPath, "App_Data", "deal-media");
var dealMediaTypes = new Dictionary<string, string>
{
    [".jpg"] = "image/jpeg", [".png"] = "image/png", [".webp"] = "image/webp", [".gif"] = "image/gif",
    [".mp4"] = "video/mp4", [".webm"] = "video/webm"
};

api.MapPost("/deals/media", async (IFormFile file, CancellationToken ct) =>
{
    static bool LooksLike(string ext, byte[] b) => ext switch
    {
        ".jpg" => b.Length > 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF,
        ".png" => b.Length > 4 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47,
        ".gif" => b.Length > 4 && b[0] == (byte)'G' && b[1] == (byte)'I' && b[2] == (byte)'F',
        ".webp" => b.Length > 12 && Encoding.ASCII.GetString(b, 0, 4) == "RIFF" && Encoding.ASCII.GetString(b, 8, 4) == "WEBP",
        ".mp4" => b.Length > 12 && Encoding.ASCII.GetString(b, 4, 4) == "ftyp",
        ".webm" => b.Length > 4 && b[0] == 0x1A && b[1] == 0x45 && b[2] == 0xDF && b[3] == 0xA3,
        _ => false
    };
    var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
    if (ext == ".jpeg") ext = ".jpg";
    if (!dealMediaTypes.ContainsKey(ext))
        return Results.Problem("Upload a JPG, PNG, WebP or GIF picture, or an MP4 or WebM video.", statusCode: 400);
    var isVideo = ext is ".mp4" or ".webm";
    var max = isVideo ? 20L * 1024 * 1024 : 15L * 1024 * 1024;
    if (file.Length == 0 || file.Length > max)
        return Results.Problem(isVideo ? "Videos must be 20 MB or smaller." : "Pictures must be 15 MB or smaller.", statusCode: 400);
    using var buffer = new MemoryStream();
    await file.CopyToAsync(buffer, ct);
    var bytes = buffer.ToArray();
    if (!LooksLike(ext, bytes))
        return Results.Problem("That file does not look like a real " + (isVideo ? "video." : "picture."), statusCode: 400);
    Directory.CreateDirectory(dealMediaDir);
    var name = Guid.NewGuid().ToString("N") + ext;
    await File.WriteAllBytesAsync(Path.Combine(dealMediaDir, name), bytes, ct);
    return Results.Ok(new { path = $"/api/deals/media/{name}" });
}).RequireAuthorization("Admin").DisableAntiforgery()
  .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(21L * 1024 * 1024));

api.MapGet("/deals/media/{name}", (string name, HttpContext ctx) =>
{
    if (!System.Text.RegularExpressions.Regex.IsMatch(name, @"^[0-9a-f]{32}\.(jpg|png|webp|gif|mp4|webm)$"))
        return Results.NotFound();
    var path = Path.Combine(dealMediaDir, name);
    if (!File.Exists(path)) return Results.NotFound();
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["Cache-Control"] = "public, max-age=86400";
    return Results.File(path, dealMediaTypes[Path.GetExtension(name)], enableRangeProcessing: true);
});

app.MapGet("/robots.txt", (HttpContext ctx) =>
    Results.Text(SeoDocuments.PlatformRobots(PlatformBase(ctx)), "text/plain; charset=utf-8"));

app.MapGet("/sitemap.xml", async (HttpContext ctx, IBusinessRepository businesses, IClock clock, CancellationToken ct) =>
{
    var baseUrl = PlatformBase(ctx);
    var entries = new List<SitemapEntry> { new(baseUrl + "/") };
    // Shop sites share this host only in path mode. With subdomains each shop publishes its own sitemap on its own host.
    if (string.Equals(ctx.RequestServices.GetRequiredService<IConfiguration>()["Platform:SiteUrlMode"], "Path", StringComparison.OrdinalIgnoreCase))
        entries.AddRange((await businesses.ListLiveHostedAsync(clock.UtcNow, ct)).Select(x => new SitemapEntry($"{baseUrl}/sites/{x.Subdomain}/", x.UpdatedAt)));
    return Results.Text(SeoDocuments.Sitemap(entries), "application/xml; charset=utf-8");
});

// Path-based site URLs, used where wildcard subdomains are not available (for example the default Azure host name).
app.MapGet("/sites/{subdomain}", async (HttpContext ctx, string subdomain) =>
{
    // The same route also matches "/sites/shop/", so only redirect when the slash is missing.
    if (ctx.Request.Path.Value!.EndsWith('/')) await WriteSiteAsync(ctx, subdomain, null, "/", $"{PlatformBase(ctx)}/sites/{subdomain}/");
    else ctx.Response.Redirect($"/sites/{subdomain}/");
});
app.MapGet("/sites/{subdomain}/{**path}", async (HttpContext ctx, string subdomain, string? path) =>
    await WriteSiteAsync(ctx, subdomain, null, "/" + (path ?? ""), $"{PlatformBase(ctx)}/sites/{subdomain}/"));

// Single page app: any non-API path serves index.html.
app.MapFallbackToFile("{*path:regex(^(?!api/).*$)}", "index.html");

app.Run();

static CurrentUser Caller(ClaimsPrincipal user) =>
    new(Guid.Parse(user.FindFirstValue("sub")!), Enum.Parse<UserRole>(user.FindFirstValue("role")!));

static string SchemeFor(HttpContext ctx) =>
    ctx.Request.Host.Host is "localhost" or "127.0.0.1" || ctx.Request.Host.Host.EndsWith(".localhost") ? ctx.Request.Scheme : "https";

static string PlatformBase(HttpContext ctx) =>
    ctx.RequestServices.GetRequiredService<IConfiguration>()["Platform:PublicUrl"]?.TrimEnd('/') is { Length: > 0 } configured
        ? configured
        : $"{SchemeFor(ctx)}://{ctx.Request.Host}";

static async Task WriteSiteAsync(HttpContext ctx, string? sub, string? custom, string path, string shopRoot)
{
    var handler = ctx.RequestServices.GetRequiredService<ServeSiteHandler>();
    var file = await handler.HandleAsync(sub, custom, path.TrimStart('/'), ctx.RequestAborted);
    if (file is null)
    {
        // A live shop without its own robots.txt or sitemap.xml gets generated ones. Unknown or unpaid shops still get 404.
        var wanted = path.TrimStart('/');
        if (wanted is "robots.txt" or "sitemap.xml")
        {
            var home = await handler.HandleAsync(sub, custom, "", ctx.RequestAborted);
            if (home is not null)
            {
                await home.Content.DisposeAsync();
                var text = wanted == "robots.txt" ? SeoDocuments.ShopRobots(shopRoot) : SeoDocuments.Sitemap([new SitemapEntry(shopRoot)]);
                ctx.Response.Headers["Cache-Control"] = "public, max-age=300";
                ctx.Response.ContentType = wanted == "robots.txt" ? "text/plain; charset=utf-8" : "application/xml; charset=utf-8";
                await ctx.Response.WriteAsync(text);
                return;
            }
        }
        ctx.Response.StatusCode = 404; await ctx.Response.WriteAsync("Not found"); return;
    }
    await using (file.Content)
    {
        ctx.Response.ContentType = file.ContentType;
        ctx.Response.ContentLength = file.Length;
        ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
        ctx.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        ctx.Response.Headers["Cache-Control"] = "public, max-age=300";
        if (!HttpMethods.IsHead(ctx.Request.Method)) await file.Content.CopyToAsync(ctx.Response.Body, ctx.RequestAborted);
    }
}

static IResult ToHttp<T>(Result<T> r, Func<T, IResult> ok) =>
    r.IsSuccess ? ok(r.Value!) : r.Error!.Kind switch
    {
        ErrorKind.Validation => Results.Problem(r.Error.Message, statusCode: 400),
        ErrorKind.NotFound => Results.Problem(r.Error.Message, statusCode: 404),
        ErrorKind.Conflict => Results.Problem(r.Error.Message, statusCode: 409),
        ErrorKind.Forbidden => Results.Problem(r.Error.Message, statusCode: 403),
        _ => Results.Problem(r.Error.Message, statusCode: 401)
    };

public sealed record DealItem(string? Title, string? Text, string? ImageUrl, string? ButtonText, string? Link);
public sealed record CleanDeal(string Title, string Text, string ImageUrl, string ButtonText, string Link);
public sealed record DealsRequest(List<DealItem>? Items);
public sealed record ConfirmPaymentRequest(string OrderId);
public sealed record PlaceOrderBody(string? Name, string? Phone, string? Address, string? Note, List<OrderItemInput>? Items);

public sealed record ApplyTemplateRequest(string TemplateId, SiteContent Content);

public partial class Program;

public sealed record NoticeRequest(string? Subject, string? Message);
public sealed record CallRequest(string? Phone, string? Remark);
