using OnBazr.Application.Abstractions;
using OnBazr.Application.Businesses;
using OnBazr.Application.Common;
using OnBazr.Domain.Businesses;
using OnBazr.Domain.Users;

namespace OnBazr.Application.Tests;

public class BillingTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);
    private readonly FakeBusinesses businesses = new();
    private readonly FakePayments payments = new();
    private readonly FakeUsers users = new();
    private readonly FakeEmail email = new();
    private readonly FakeUow uow = new();
    private readonly FixedClock clock = new(Now);
    private readonly User owner = User.RegisterSelf("owner@shop.test", "Owner", Now);
    private readonly User teammate = User.RegisterSelf("team@shop.test", "Team", Now);
    private readonly User stranger = User.RegisterSelf("stranger@shop.test", "Stranger", Now);
    private readonly User admin = User.Create("admin@onbazr.test", "Admin", UserRole.Admin, Now);
    private readonly Business shop;

    public BillingTests()
    {
        users.Items.AddRange([owner, teammate, stranger, admin]);
        shop = NewShop("noor");
    }

    private Business NewShop(string sub, string name = "Noor Boutique")
    {
        var b = Business.Register(name, sub, Guid.NewGuid(), "Camp", "Ethnic", ["saree"], SiteSource.Template, HostingMode.Hosted, null, Now);
        b.AssignOwner(owner.Id);
        businesses.Items.Add(b);
        return b;
    }

    private SendRenewalRemindersHandler Reminders() => new(businesses, users, email, clock, uow);
    private CurrentUser Owner => new(owner.Id, UserRole.Owner);
    private CurrentUser Staff => new(admin.Id, UserRole.Admin);

    // ---- renewal reminders

    [Theory]
    [InlineData(400, 0)]
    [InlineData(31, 0)]
    [InlineData(30, 1)]
    [InlineData(8, 1)]
    [InlineData(7, 2)]
    [InlineData(2, 2)]
    [InlineData(1, 3)]
    [InlineData(0, 4)]
    [InlineData(-5, 4)]
    public void Reminder_stages_follow_the_days_left(int daysLeft, int stage) => Assert.Equal(stage, SendRenewalRemindersHandler.StageFor(daysLeft));

    [Fact]
    public async Task Nothing_is_sent_until_30_days_before_the_year_ends()
    {
        shop.RecordAnnualPayment(Now);   // a year left
        Assert.Equal(0, await Reminders().HandleAsync(default));
        Assert.Empty(email.Reminders);
    }

    [Fact]
    public async Task The_owner_gets_each_reminder_once_as_the_year_runs_out()
    {
        shop.RecordAnnualPayment(Now);
        var end = shop.PaidUntil!.Value;

        clock.UtcNow = end.AddDays(-29.5);
        Assert.Equal(1, await Reminders().HandleAsync(default));
        Assert.Equal(0, await Reminders().HandleAsync(default));   // running again the same day sends nothing
        clock.UtcNow = end.AddDays(-20);
        Assert.Equal(0, await Reminders().HandleAsync(default));

        clock.UtcNow = end.AddDays(-6.5);
        Assert.Equal(1, await Reminders().HandleAsync(default));
        clock.UtcNow = end.AddHours(-12);
        Assert.Equal(1, await Reminders().HandleAsync(default));
        clock.UtcNow = end.AddDays(1);
        Assert.Equal(1, await Reminders().HandleAsync(default));
        Assert.Equal(0, await Reminders().HandleAsync(default));

        Assert.Equal(4, email.Reminders.Count);
        Assert.All(email.Reminders, r => Assert.Equal("owner@shop.test", r.Email));
        Assert.Equal([30, 7, 1, -1], email.Reminders.Select(r => r.DaysLeft).ToArray());
    }

    [Fact]
    public async Task A_late_first_run_sends_only_the_latest_reminder_not_all_of_them()
    {
        shop.RecordAnnualPayment(Now);
        clock.UtcNow = shop.PaidUntil!.Value.AddDays(-3);   // the app was asleep until now
        Assert.Equal(1, await Reminders().HandleAsync(default));
        Assert.Single(email.Reminders);
    }

    [Fact]
    public async Task A_failed_send_is_tried_again_and_a_payment_starts_the_reminders_afresh()
    {
        shop.RecordAnnualPayment(Now);
        clock.UtcNow = shop.PaidUntil!.Value.AddDays(-10);
        email.FailReminders = true;
        Assert.Equal(0, await Reminders().HandleAsync(default));
        email.FailReminders = false;
        Assert.Equal(1, await Reminders().HandleAsync(default));

        shop.RecordAnnualPayment(clock.UtcNow);   // renewed: the next year has no reminders sent yet
        Assert.Equal(0, shop.RenewalReminderStage);
        clock.UtcNow = shop.PaidUntil!.Value.AddDays(-10);
        Assert.Equal(1, await Reminders().HandleAsync(default));
    }

    [Fact]
    public async Task Shops_without_an_active_owner_or_a_paid_year_are_skipped()
    {
        shop.RecordAnnualPayment(Now);
        clock.UtcNow = shop.PaidUntil!.Value.AddDays(-5);
        NewShop("unpaid");                                    // never paid
        var ownerless = NewShop("ownerless"); ownerless.RecordAnnualPayment(Now);
        typeof(Business).GetProperty(nameof(Business.OwnerUserId))!.SetValue(ownerless, null);
        owner.Deactivate();
        Assert.Equal(0, await Reminders().HandleAsync(default));
        Assert.Empty(email.Reminders);
    }

    // ---- payment records and invoices

    [Fact]
    public async Task A_payment_recorded_by_staff_is_kept_with_its_amounts_for_an_invoice()
    {
        var r = await new RecordPaymentHandler(businesses, payments, new AnnualFee(), clock, uow).HandleAsync(shop.Id, Staff, default);
        Assert.True(r.IsSuccess);
        var p = Assert.Single(payments.Items);
        Assert.True(p.IsPaid);
        Assert.Equal(500_000, p.BasePaise);
        Assert.Equal(90_000, p.GstPaise);
        Assert.Equal(590_000, p.AmountPaise);
        Assert.Equal(18, p.GstPercent);
        Assert.Matches(@"^OB-2026-[0-9A-F]{6}$", p.InvoiceNumber);
    }

    private async Task<Payment> PaidOnce()
    {
        await new RecordPaymentHandler(businesses, payments, new AnnualFee(), clock, uow).HandleAsync(shop.Id, Staff, default);
        return payments.Items.Single();
    }

    [Fact]
    public async Task The_owner_and_staff_see_the_payments_but_team_logins_and_strangers_do_not()
    {
        await PaidOnce();
        shop.AddMember(teammate.Id, Now);
        var list = new ListPaymentsHandler(businesses, payments);
        Assert.Single((await list.HandleAsync(shop.Id, Owner, default)).Value!);
        Assert.Single((await list.HandleAsync(shop.Id, Staff, default)).Value!);
        Assert.Equal(ErrorKind.Forbidden, (await list.HandleAsync(shop.Id, new CurrentUser(teammate.Id, UserRole.Owner), default)).Error!.Kind);
        Assert.Equal(ErrorKind.Forbidden, (await list.HandleAsync(shop.Id, new CurrentUser(stranger.Id, UserRole.Owner), default)).Error!.Kind);
    }

    [Fact]
    public async Task Without_a_gst_number_the_page_is_a_receipt_with_a_gst_number_it_is_a_tax_invoice()
    {
        var p = await PaidOnce();
        var receipt = (await new GetInvoiceHandler(businesses, payments, new InvoiceSeller()).HandleAsync(shop.Id, p.Id, Owner, default)).Value!;
        Assert.Contains("Payment receipt", receipt);
        Assert.Contains("not a GST tax invoice", receipt);
        Assert.Contains("Rs 5,000.00", receipt);
        Assert.Contains("GST at 18%", receipt);
        Assert.Contains("Rs 900.00", receipt);
        Assert.Contains("Rs 5,900.00", receipt);
        Assert.Contains(p.InvoiceNumber, receipt);

        var tax = (await new GetInvoiceHandler(businesses, payments, new InvoiceSeller("OnBazr Pvt", "29ABCDE1234F1Z5", "Belagavi")).HandleAsync(shop.Id, p.Id, Owner, default)).Value!;
        Assert.Contains("Tax invoice", tax);
        Assert.Contains("GSTIN 29ABCDE1234F1Z5", tax);
        Assert.DoesNotContain("not a GST tax invoice", tax);
    }

    [Fact]
    public async Task An_invoice_keeps_the_amounts_it_was_issued_with_when_the_fee_later_changes()
    {
        var p = await PaidOnce();
        // The same payment read back with a different fee configured still shows what was actually paid.
        var html = (await new GetInvoiceHandler(businesses, payments, new InvoiceSeller()).HandleAsync(shop.Id, p.Id, Owner, default)).Value!;
        Assert.Contains("Rs 5,900.00", html);
        clock.UtcNow = shop.PaidUntil!.Value.AddDays(-10);   // renewal only opens near the due date
        var later = await new RecordPaymentHandler(businesses, payments, new AnnualFee(600_000, 12), clock, uow).HandleAsync(shop.Id, Staff, default);
        Assert.True(later.IsSuccess);
        Assert.Contains("Rs 5,900.00", (await new GetInvoiceHandler(businesses, payments, new InvoiceSeller()).HandleAsync(shop.Id, p.Id, Owner, default)).Value!);
    }

    [Fact]
    public async Task Names_on_the_invoice_are_html_encoded_and_other_shops_payments_are_not_reachable()
    {
        var p = await PaidOnce();
        var nasty = NewShop("evil", "<img src=x onerror=alert(1)>");
        await new RecordPaymentHandler(businesses, payments, new AnnualFee(), clock, uow).HandleAsync(nasty.Id, Staff, default);
        var evilPayment = payments.Items.Single(x => x.BusinessId == nasty.Id);
        var html = (await new GetInvoiceHandler(businesses, payments, new InvoiceSeller()).HandleAsync(nasty.Id, evilPayment.Id, Owner, default)).Value!;
        Assert.DoesNotContain("<img src=x", html);
        Assert.Contains("&lt;img", html);

        // The owner of both shops asks for one shop's invoice through the other shop's address.
        var crossed = await new GetInvoiceHandler(businesses, payments, new InvoiceSeller()).HandleAsync(nasty.Id, p.Id, Owner, default);
        Assert.Equal(ErrorKind.NotFound, crossed.Error!.Kind);
    }
}
