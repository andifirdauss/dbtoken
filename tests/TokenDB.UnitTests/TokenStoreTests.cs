using TokenDB.Domain;
using TokenDB.Tokenization;
using Xunit;

namespace TokenDB.UnitTests;

public sealed class TokenStoreTests
{
    private static readonly AnalysisAccess Access = new("demo", "lab", ["hr", "ops"], 2);

    /// <summary>Menguji kesetaraan lintas tabel dan bentuk string. Contoh: 0012 tetap berbeda dari 12 dan nilainya pulih persis.</summary>
    [Fact]
    public void PreservesExactValuesAcrossApprovedTables()
    {
        var store = CreateStore();
        var scope = new ScopeRequest(store.Create(Access), Access);
        Assert.Null(store.Tokenize(scope, "hr", "employee", "nik", null));
        Assert.Equal("NIK_1", store.Tokenize(scope, "hr", "employee", "nik", "0012"));
        Assert.Equal("NIK_2", store.Tokenize(scope, "hr", "attendance", "nik", "12"));
        Assert.Equal("NIK_1", store.Tokenize(scope, "hr", "attendance", "nik", "0012"));
        Assert.Equal("0012", store.Resolve(scope, "hr", "attendance", "nik", "NIK_1"));
        Assert.Equal("NIK_3", store.Tokenize(scope, "hr", "employee", "nik", ""));
        Assert.Equal("", store.Resolve(scope, "hr", "employee", "nik", "NIK_3"));
    }

    /// <summary>Menguji isolasi grup, sumber, scope, dan tenant. Contoh: NIK_1 untuk hr tidak otomatis dikenal oleh ops.</summary>
    [Fact]
    public void DoesNotShareMappingsAcrossBoundaries()
    {
        var store = CreateStore();
        var first = new ScopeRequest(store.Create(Access), Access);
        var second = new ScopeRequest(store.Create(Access), Access);
        store.Tokenize(first, "hr", "employee", "nik", "0012");
        Assert.Equal("TOKEN_UNKNOWN", Assert.Throws<ScopeException>(() => store.Resolve(second, "hr", "employee", "nik", "NIK_1")).Message);
        Assert.Equal("TOKEN_UNKNOWN", Assert.Throws<ScopeException>(() => store.Resolve(first, "ops", "employee", "nik", "NIK_1")).Message);
        Assert.Equal("TOKEN_UNKNOWN", Assert.Throws<ScopeException>(() => store.Resolve(first, "hr", "employee", "name", "NIK_1")).Message);
        Assert.Equal("SCOPE_FORBIDDEN", Assert.Throws<ScopeException>(() => store.Validate(first with { Access = Access with { TenantId = "other" } })).Message);
        Assert.Equal("SCOPE_EXPIRED", Assert.Throws<ScopeException>(() => store.Validate(first with { Access = Access with { PolicyVersion = 3 } })).Message);
        Assert.Throws<ScopeException>(() => store.Validate(first));
    }

    /// <summary>Mengakses banyak nilai secara paralel. Contoh: kemunculan 17 berkali-kali tetap memakai satu token yang hanya mengarah ke 17.</summary>
    [Fact]
    public void ConcurrentMapsAreBidirectionalAndUnique()
    {
        var store = CreateStore();
        var scope = new ScopeRequest(store.Create(Access), Access);
        var tokens = new string?[1024];
        Parallel.For(0, tokens.Length, i => tokens[i] = store.Tokenize(scope, "hr", "employee", "nik", $"{i % 64}"));
        Assert.Equal(64, tokens.Distinct().Count());
        for (var i = 0; i < tokens.Length; i++)
            Assert.Equal($"{i % 64}", store.Resolve(scope, "hr", "attendance", "nik", tokens[i]!));
    }

    /// <summary>Menguji penolakan kuota tanpa mengubah peta lama. Contoh: setelah slot pertama penuh, 0012 masih pulih dari NIK_1.</summary>
    [Fact]
    public void RejectsAllocationsWithoutLosingMappings()
    {
        var store = CreateStore(limits: new TokenStoreLimits { MaxEntriesPerScope = 1, MaxScopes = 1 });
        var scope = new ScopeRequest(store.Create(Access), Access);
        store.Tokenize(scope, "hr", "employee", "nik", "0012");
        Assert.Equal("TOKEN_LIMIT_EXCEEDED", Assert.Throws<ScopeException>(() => store.Tokenize(scope, "hr", "employee", "name", "demo")).Message);
        Assert.Equal("SCOPE_LIMIT_EXCEEDED", Assert.Throws<ScopeException>(() => store.Create(Access)).Message);
        Assert.Equal("0012", store.Resolve(scope, "hr", "employee", "nik", "NIK_1"));
        store.Expire(scope);
        Assert.NotEqual(scope.Id, store.Create(Access));
    }

    /// <summary>Menguji batas idle, absolut, dan anggaran global dengan jam palsu. Contoh: scope aktif detik ke-9 tetap kedaluwarsa pada detik ke-10.</summary>
    [Fact]
    public void EnforcesExpirationAndGlobalBudget()
    {
        var clock = new ManualClock();
        var store = CreateStore(clock, new TokenStoreLimits { Idle = TimeSpan.FromSeconds(5), Absolute = TimeSpan.FromSeconds(10), BudgetBytes = 4096 * 2 });
        var old = new ScopeRequest(store.Create(Access), Access);
        clock.Seconds = 4;
        store.Validate(old);
        var idle = new ScopeRequest(store.Create(Access), Access);
        Assert.Equal("TOKEN_LIMIT_EXCEEDED", Assert.Throws<ScopeException>(() => store.Tokenize(old, "hr", "employee", "nik", "0012")).Message);
        clock.Seconds = 8;
        store.Validate(old);
        clock.Seconds = 9;
        var fresh = new ScopeRequest(store.Create(Access), Access);
        Assert.Throws<ScopeException>(() => store.Validate(idle));
        clock.Seconds = 10;
        Assert.Throws<ScopeException>(() => store.Validate(old));
        Assert.Equal("NIK_1", store.Tokenize(fresh, "hr", "employee", "nik", "0012"));
    }

    /// <summary>Membuat katalog sintetis untuk tes. Contoh: employee dan attendance memakai NIK pada sumber hr.</summary>
    private static InMemoryTokenStore CreateStore(TimeProvider? clock = null, TokenStoreLimits? limits = null)
    {
        CatalogTable[] tables = [new("employee", "dbo", "employee", [new("nik", ColumnAction.Tokenize, "NIK"), new("name", ColumnAction.Tokenize, "NAME")]),
            new("attendance", "dbo", "attendance", [new("nik", ColumnAction.Tokenize, "NIK")])];
        return new InMemoryTokenStore(new ApprovedCatalog([new("hr", DatabaseProvider.SqlServer, "TOKENDB_DB_HR", tables),
            new("ops", DatabaseProvider.SqlServer, "TOKENDB_DB_OPS", tables)], 2), clock ?? TimeProvider.System, limits ?? new());
    }

    private sealed class ManualClock : TimeProvider
    {
        public long Seconds { get; set; }
        public override long TimestampFrequency => 1;
        /// <summary>Mengembalikan waktu yang diatur tes. Contoh: Seconds=4 menghasilkan timestamp 4.</summary>
        public override long GetTimestamp() => Seconds;
    }
}
