using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OnBazr.Application.Abstractions;
using OnBazr.Application.Auth;
using OnBazr.Application.Businesses;
using OnBazr.Application.Sites;
using OnBazr.Application.Users;
using OnBazr.Infrastructure.Persistence;
using OnBazr.Infrastructure.Services;

namespace OnBazr.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddOnBazr(this IServiceCollection s, IConfiguration config, bool isDevelopment)
    {
        s.Configure<SecurityOptions>(config.GetSection("Security"));
        var conn = config.GetConnectionString("Default");
        // SqlServer is the real target. Sqlite is a temporary, single-instance option (for example free Azure hosting).
        if (string.Equals(config["Database:Provider"], "Sqlite", StringComparison.OrdinalIgnoreCase))
            s.AddDbContext<OnBazrDbContext>(o => o.UseSqlite(conn));
        else
            s.AddDbContext<OnBazrDbContext>(o => o.UseSqlServer(conn));
        s.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<OnBazrDbContext>());

        var baseDomain = config["Platform:BaseDomain"] ?? "localhost";
        s.AddScoped<IUserRepository, UserRepository>();
        s.AddScoped<IOtpRepository, OtpRepository>();
        s.AddScoped<ICategoryRepository, CategoryRepository>();
        var pathSites = string.Equals(config["Platform:SiteUrlMode"], "Path", StringComparison.OrdinalIgnoreCase);
        s.AddScoped<IBusinessRepository>(sp => new BusinessRepository(sp.GetRequiredService<OnBazrDbContext>(), baseDomain, pathSites, config["Platform:PublicUrl"]));
        s.Configure<SiteStorageOptions>(config.GetSection("Sites"));
        s.AddSingleton<LocalSiteStorage>();
        s.AddSingleton<ISiteStorage>(sp => sp.GetRequiredService<LocalSiteStorage>());
        s.AddSingleton<ISiteImageStore>(sp => sp.GetRequiredService<LocalSiteStorage>());
        s.AddScoped<UploadImageHandler>();
        s.AddScoped<PreviewTemplateHandler>();
        s.AddScoped<GetImageHandler>();

        s.AddSingleton<IClock, SystemClock>();
        s.AddSingleton<IOtpCodeGenerator, OtpCodeGenerator>();
        s.AddSingleton<IOtpHasher, HmacOtpHasher>();
        s.AddSingleton<ITokenService, JwtTokenService>();
        s.AddSingleton<IPasswordHasher, PasswordHasher>();
        s.AddSingleton<LoginThrottle>();
        s.Configure<SmtpOptions>(config.GetSection("Email:Smtp"));
        s.Configure<PlatformOptions>(config.GetSection("Platform"));
        // Real sending needs both a server and a password; with only the server filled in, mail stays in the safe fallback until the password is added.
        if (!string.IsNullOrWhiteSpace(config["Email:Smtp:Host"]) && !string.IsNullOrWhiteSpace(config["Email:Smtp:Password"])) s.AddSingleton<IEmailSender, SmtpEmailSender>();
        else if (isDevelopment) s.AddSingleton<IEmailSender, LogEmailSender>();
        else s.AddSingleton<IEmailSender, NotConfiguredEmailSender>();

        s.AddSingleton<SignUpLimiter>();
        s.AddScoped<SignUpHandler>();
        s.AddScoped<LoginHandler>();
        s.AddScoped<RequestOtpHandler>();
        s.AddScoped<VerifyOtpHandler>();
        s.AddScoped<RequestSignUpCodeHandler>();
        s.AddScoped<VerifySignUpCodeHandler>();
        s.AddScoped<SetPasswordHandler>();
        // Online payment of the yearly fee. Razorpay when its keys are set. Without keys, only a Development run
        // gets a simulator; anywhere else online payment stays switched off.
        s.Configure<PaymentOptions>(config.GetSection("Payments"));
        var pay = config.GetSection("Payments").Get<PaymentOptions>() ?? new PaymentOptions();
        s.AddSingleton(new AnnualFee(pay.AnnualFeeRupees * 100, pay.GstPercent));
        s.AddScoped<IPaymentRepository, PaymentRepository>();
        s.AddScoped<ICallLogRepository, CallLogRepository>();
        if (pay.Razorpay.IsSet) s.AddSingleton<IPaymentGateway>(sp => new RazorpayGateway(
            new HttpClient { Timeout = TimeSpan.FromSeconds(15) }, sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<PaymentOptions>>()));
        else if (isDevelopment) s.AddSingleton<IPaymentGateway, SimulatedPaymentGateway>();
        else s.AddSingleton<IPaymentGateway, NoPaymentGateway>();
        // Who the invoice is from. With no GST number set, the page says "Payment receipt" and not "Tax invoice".
        s.AddSingleton(new InvoiceSeller(
            string.IsNullOrWhiteSpace(config["Invoice:SellerName"]) ? "OnBazr" : config["Invoice:SellerName"]!,
            config["Invoice:Gstin"], config["Invoice:Address"]));
        s.AddScoped<ListPaymentsHandler>();
        s.AddScoped<GetInvoiceHandler>();
        s.AddScoped<SendRenewalRemindersHandler>();
        s.AddScoped<IOrderRepository, OrderRepository>();
        s.AddSingleton<OrderLimiter>();
        s.AddSingleton<IOrderAlerts, BackgroundOrderAlerts>();
        s.AddScoped<PlaceOrderHandler>();
        s.AddScoped<ListOrdersHandler>();
        s.AddScoped<SetOrderStatusHandler>();
        s.AddScoped<GetPaymentQuoteHandler>();
        s.AddScoped<StartOnlinePaymentHandler>();
        s.AddScoped<ConfirmOnlinePaymentHandler>();
        s.AddScoped<IBusinessRequestRepository, BusinessRequestRepository>();
        s.AddScoped<SubmitRequestHandler>();
        s.AddScoped<ListRequestsHandler>();
        s.AddScoped<ApproveRequestHandler>();
        s.AddScoped<RejectRequestHandler>();
        s.AddScoped<RegisterBusinessHandler>();
        s.AddScoped<SearchBusinessesHandler>();
        s.AddScoped<ListCategoriesHandler>();
        s.AddScoped<RecordPaymentHandler>();
        s.AddScoped<SendPaymentWaitingReminderHandler>();
        s.AddScoped<RemoveBusinessHandler>();
        s.AddScoped<AddCallHandler>();
        s.AddScoped<ListCallsHandler>();
        s.AddScoped<SendNotificationHandler>();
        s.AddScoped<ListMyBusinessesHandler>();
        s.AddScoped<GetListingHandler>();
        s.AddScoped<ListStaffHandler>();
        s.AddScoped<AddStaffHandler>();
        s.AddScoped<UpdateStaffHandler>();
        s.AddScoped<RemoveStaffHandler>();
        s.AddScoped<GetTeamHandler>();
        s.AddScoped<AddTeamMemberHandler>();
        s.AddScoped<RemoveTeamMemberHandler>();
        s.AddScoped<UpdateListingHandler>();
        s.AddSingleton<ListTemplatesHandler>();
        s.AddScoped<GetSiteHandler>();
        s.AddScoped<ApplyTemplateHandler>();
        s.AddScoped<UploadSiteHandler>();
        s.AddScoped<ServeSiteHandler>();
        return s;
    }
}
