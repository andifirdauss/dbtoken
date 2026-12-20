using StackExchange.Redis;
using TokenDB.Domain;
using TokenDB.Infrastructure;
using TokenDB.Tokenization;
using Xunit;

namespace TokenDB.UnitTests;

public sealed class RedisTokenStoreTests
{
    /// <summary>Menguji dua koneksi live dengan data sintetis. Contoh: host B memulihkan 0012 yang ditokenisasi host A.</summary>
    [Fact]
    public async Task SharedScopeRoundTripsAndFailsClosed()
    {
        var endpoint = Environment.GetEnvironmentVariable("TOKENDB_TEST_REDIS");
        Assert.SkipWhen(endpoint is null, "Set TOKENDB_TEST_REDIS using tests/redis_docker.ps1.");
        using var connection = await ConnectionMultiplexer.ConnectAsync(endpoint!);
        using var second = await ConnectionMultiplexer.ConnectAsync(endpoint!);
        var names = new RedisStoreOptions(Guid.NewGuid().ToString("N"));
        var catalog = new ApprovedCatalog([new("hr", DatabaseProvider.SqlServer, "TOKENDB_DB_HR",
            [new("employee", "dbo", "employee", [new("nik", ColumnAction.Tokenize, "NIK")])])]);
        var limits = new TokenStoreLimits { MaxScopes = 1, MaxEntriesPerScope = 1 };
        var firstStore = new RedisTokenStore(connection, catalog, limits, names);
        var secondStore = new RedisTokenStore(second, catalog, limits, names);
        var access = new AnalysisAccess("demo", "tenant", ["hr"], catalog.PolicyVersion);
        var scope = new ScopeRequest(firstStore.Create(access), access);
        Assert.Equal("SCOPE_LIMIT_EXCEEDED", Assert.Throws<ScopeException>(() => secondStore.Create(access)).Message);
        Parallel.For(0, 24, i => Assert.Equal("NIK_1", (i % 2 == 0 ? firstStore : secondStore).Tokenize(scope, "hr", "employee", "nik", "0012")));
        Assert.Equal("TOKEN_LIMIT_EXCEEDED", Assert.Throws<ScopeException>(() => secondStore.Tokenize(scope, "hr", "employee", "nik", "0013")).Message);
        Assert.Equal("0012", secondStore.Resolve(scope, "hr", "employee", "nik", "NIK_1"));
        Assert.Equal("SCOPE_FORBIDDEN", Assert.Throws<ScopeException>(() => secondStore.Validate(scope with { Access = access with { TenantId = "other" } })).Message);
        secondStore.Expire(scope);
        Assert.Equal("SCOPE_EXPIRED", Assert.Throws<ScopeException>(() => firstStore.Validate(scope)).Message);
        var changed = new RedisTokenStore(second, new ApprovedCatalog(catalog.Sources, 2), limits, names);
        changed.Expire(new(changed.Create(access with { PolicyVersion = 2 }), access with { PolicyVersion = 2 }));
        Assert.Equal("SCOPE_EXPIRED", Assert.Throws<ScopeException>(() => firstStore.Create(access)).Message);
        connection.Dispose();
        Assert.Equal("TOKEN_STORE_UNAVAILABLE", Assert.Throws<ScopeException>(() => firstStore.Validate(scope)).Message);
    }

    /// <summary>Menguji TTL dan penggunaan ulang kuota. Contoh: scope idle yang kedaluwarsa membebaskan satu slot.</summary>
    [Fact]
    public async Task ExpiredScopeReleasesSharedSlot()
    {
        var endpoint = Environment.GetEnvironmentVariable("TOKENDB_TEST_REDIS");
        Assert.SkipWhen(endpoint is null, "Set TOKENDB_TEST_REDIS using tests/redis_docker.ps1.");
        using var connection = await ConnectionMultiplexer.ConnectAsync(endpoint!);
        var names = new RedisStoreOptions(Guid.NewGuid().ToString("N"));
        var catalog = new ApprovedCatalog([new("hr", DatabaseProvider.SqlServer, "TOKENDB_DB_HR", [])]);
        var limits = new TokenStoreLimits { MaxScopes = 1, Idle = TimeSpan.FromMilliseconds(150), Absolute = TimeSpan.FromSeconds(1) };
        var store = new RedisTokenStore(connection, catalog, limits, names);
        var access = new AnalysisAccess("demo", "tenant", ["hr"], catalog.PolicyVersion);
        var old = new ScopeRequest(store.Create(access), access);
        await Task.Delay(350, TestContext.Current.CancellationToken);
        Assert.NotEqual(old.Id, store.Create(access));
        Assert.Equal("SCOPE_EXPIRED", Assert.Throws<ScopeException>(() => store.Validate(old)).Message);
    }
}
