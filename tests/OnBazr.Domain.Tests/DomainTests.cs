using OnBazr.Domain.Businesses;
using OnBazr.Domain.Common;
using OnBazr.Domain.Users;

namespace OnBazr.Domain.Tests;

public class SubdomainTests
{
    [Theory]
    [InlineData("lakhani-perfumes")]
    [InlineData("Haramain")]
    [InlineData("abc")]
    public void Accepts_valid_names(string value) => Assert.NotEmpty(Subdomain.Validate(value));

    [Theory]
    [InlineData("ab")]
    [InlineData("-bad")]
    [InlineData("bad-")]
    [InlineData("has space")]
    [InlineData("a--b")]
    [InlineData("www")]
    [InlineData("admin")]
    public void Rejects_invalid_or_reserved_names(string value) =>
        Assert.Throws<DomainException>(() => Subdomain.Validate(value));
}

public class BusinessTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 15, 0, 0, 0, TimeSpan.Zero);

    private static Business NewHosted() => Business.Register(
        "Lakhani Perfumes", "lakhani", Guid.NewGuid(), "Khade Bazaar", "Attars and perfumes",
        ["Attar", " attar ", "oud"], SiteSource.Template, HostingMode.Hosted, null, Now);

    [Fact]
    public void Keywords_are_trimmed_lowercased_and_deduplicated()
    {
        var b = NewHosted();
        Assert.Equal(["attar", "oud"], b.Keywords);
    }

    [Fact]
    public void Too_many_keywords_are_rejected()
    {
        var b = NewHosted();
        var many = Enumerable.Range(0, Business.MaxKeywords + 1).Select(i => $"kw{i}");
        Assert.Throws<DomainException>(() => b.SetKeywords(many));
    }

    [Fact]
    public void New_business_is_pending_and_not_live()
    {
        var b = NewHosted();
        Assert.Equal(BusinessStatus.Pending, b.Status);
        Assert.False(b.IsLive(Now));
    }

    [Fact]
    public void Annual_payment_activates_for_one_year_and_renewal_extends()
    {
        var b = NewHosted();
        b.RecordAnnualPayment(Now);
        Assert.True(b.IsLive(Now.AddDays(364)));
        Assert.False(b.IsLive(Now.AddYears(1).AddDays(1)));
        b.RecordAnnualPayment(Now.AddMonths(11));
        Assert.True(b.IsLive(Now.AddYears(1).AddDays(1)));
        Assert.Equal(Now.AddYears(2), b.PaidUntil);
    }

    [Fact]
    public void Listing_only_requires_valid_url()
    {
        Assert.Throws<DomainException>(() => Business.Register(
            "Lenskart", "lenskart", Guid.NewGuid(), "Belagavi", "", [], SiteSource.External,
            HostingMode.ListingOnly, "not a url", Now));
        var b = Business.Register(
            "Lenskart", "lenskart", Guid.NewGuid(), "Belagavi", "", [], SiteSource.External,
            HostingMode.ListingOnly, "https://lenskart.com", Now);
        Assert.Equal(SiteSource.External, b.SiteSource);
    }

    [Fact]
    public void Custom_domain_only_for_hosted_sites()
    {
        var listing = Business.Register(
            "Lenskart", "lenskart", Guid.NewGuid(), "Belagavi", "", [], SiteSource.External,
            HostingMode.ListingOnly, "https://lenskart.com", Now);
        Assert.Throws<DomainException>(() => listing.SetCustomDomain("lenskart.com"));
    }
}

public class EmailOtpTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 15, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Correct_code_is_consumed_once()
    {
        var otp = EmailOtp.Issue("A@B.com", "hash", Now);
        Assert.True(otp.TryConsume("hash", Now.AddMinutes(1)));
        Assert.False(otp.TryConsume("hash", Now.AddMinutes(2)));
    }

    [Fact]
    public void Expired_code_is_rejected() =>
        Assert.False(EmailOtp.Issue("a@b.com", "hash", Now).TryConsume("hash", Now.AddMinutes(11)));

    [Fact]
    public void Locks_after_max_wrong_attempts()
    {
        var otp = EmailOtp.Issue("a@b.com", "hash", Now);
        for (var i = 0; i < EmailOtp.MaxAttempts; i++) Assert.False(otp.TryConsume("wrong", Now));
        Assert.False(otp.TryConsume("hash", Now));
    }
}
