using OnBazr.Application.Abstractions;
using OnBazr.Application.Businesses;
using OnBazr.Application.Common;
using OnBazr.Application.Sites;
using OnBazr.Domain.Businesses;
using OnBazr.Domain.Users;

namespace OnBazr.Application.Tests;

public class RemoveBusinessTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);

    private sealed class Storage : ISiteStorage
    {
        public List<string> Deleted = [];
        public bool Fail;
        public Task ReplaceAsync(string s, IReadOnlyList<SiteFile> f, CancellationToken ct) => Task.CompletedTask;
        public Task<StoredFile?> OpenAsync(string s, string p, CancellationToken ct) => Task.FromResult<StoredFile?>(null);
        public Task DeleteAllAsync(string s, CancellationToken ct)
        {
            if (Fail) throw new IOException("locked");
            Deleted.Add(s);
            return Task.CompletedTask;
        }
    }

    private readonly FakeBusinesses businesses = new();
    private readonly FakeUow uow = new();
    private readonly Storage storage = new();
    private readonly Business shop;

    public RemoveBusinessTests()
    {
        shop = Business.Register("Noor", "noor", Guid.NewGuid(), "Camp", "", [], SiteSource.Template, HostingMode.Hosted, null, Now);
        businesses.Items.Add(shop);
    }

    private RemoveBusinessHandler Handler() => new(businesses, storage, uow);

    [Fact]
    public async Task An_admin_removes_the_business_and_its_site_files()
    {
        var r = await Handler().HandleAsync(shop.Id, new CurrentUser(Guid.NewGuid(), UserRole.Admin), default);
        Assert.True(r.IsSuccess);
        Assert.Empty(businesses.Items);
        Assert.Equal(["noor"], storage.Deleted);
    }

    [Theory]
    [InlineData(UserRole.Manager)]
    [InlineData(UserRole.Owner)]
    public async Task Only_an_admin_may_remove_a_business(UserRole role)
    {
        var r = await Handler().HandleAsync(shop.Id, new CurrentUser(Guid.NewGuid(), role), default);
        Assert.Equal(ErrorKind.Forbidden, r.Error!.Kind);
        Assert.Single(businesses.Items);
        Assert.Empty(storage.Deleted);
    }

    [Fact]
    public async Task The_owner_of_the_business_cannot_remove_it_either()
    {
        var owner = Guid.NewGuid();
        shop.AssignOwner(owner);
        var r = await Handler().HandleAsync(shop.Id, new CurrentUser(owner, UserRole.Owner), default);
        Assert.Equal(ErrorKind.Forbidden, r.Error!.Kind);
        Assert.Single(businesses.Items);
    }

    [Fact]
    public async Task An_unknown_business_is_not_found()
    {
        var r = await Handler().HandleAsync(Guid.NewGuid(), new CurrentUser(Guid.NewGuid(), UserRole.Admin), default);
        Assert.Equal(ErrorKind.NotFound, r.Error!.Kind);
    }

    [Fact]
    public async Task Locked_site_files_do_not_undo_the_removal()
    {
        storage.Fail = true;
        var r = await Handler().HandleAsync(shop.Id, new CurrentUser(Guid.NewGuid(), UserRole.Admin), default);
        Assert.True(r.IsSuccess);
        Assert.Empty(businesses.Items);
    }
}
