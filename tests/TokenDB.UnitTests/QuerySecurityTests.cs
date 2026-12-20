using System.Runtime.CompilerServices;
using TokenDB.Adapters.Abstractions;
using TokenDB.Application;
using TokenDB.Domain;
using TokenDB.Infrastructure;
using TokenDB.Tokenization;
using Xunit;

namespace TokenDB.UnitTests;

public sealed class QuerySecurityTests
{
    /// <summary>Memastikan kebijakan proyeksi tidak otomatis memberi izin filter. Contoh: department dapat dilihat tetapi tidak boleh dipakai sebagai predikat.</summary>
    [Fact]
    public async Task ProjectableColumnCanRejectFiltering()
    {
        var (service, _, scope, _) = Create(filterEnabled: false);
        var error = await Assert.ThrowsAsync<ScopeException>(() => service.ExecuteAsync(scope,
            new("hr", "employee", ["department"], [new("department", "eq", "Engineering", "literal")]), TestContext.Current.CancellationToken));
        Assert.Equal("FILTER_FORBIDDEN", error.Message);
    }
    /// <summary>Menutup scope saat pembacaan aktif. Contoh: baris yang sudah dibaca tidak dipublikasikan setelah scope dihapus.</summary>
    [Fact]
    public async Task ClosingInFlightScopePreventsPublication()
    {
        var (service, store, scope, adapter) = Create();
        adapter.AfterRead = () => store.Expire(scope);
        var error = await Assert.ThrowsAsync<ScopeException>(() => service.ExecuteAsync(scope,
            new("hr", "employee", ["department"]), TestContext.Current.CancellationToken));
        Assert.Equal("SCOPE_EXPIRED", error.Message);
    }

    /// <summary>Membatalkan permintaan saat pembacaan aktif. Contoh: baris yang sudah terkumpul tidak dikembalikan setelah klien batal.</summary>
    [Fact]
    public async Task CancellingInFlightRequestDiscardsRows()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var (service, _, scope, adapter) = Create();
        adapter.AfterRead = cancellation.Cancel;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.ExecuteAsync(scope,
            new("hr", "employee", ["department"]), cancellation.Token));
    }

    /// <summary>Memastikan akumulasi sel aman tetap tunduk pada batas respon. Contoh: 200 baris 16 KiB ditolak seluruhnya.</summary>
    [Fact]
    public async Task OversizedPayloadIsRejected()
    {
        var (service, _, scope, adapter) = Create();
        adapter.Value = new string('x', 16_384);
        adapter.Count = 200;
        var error = await Assert.ThrowsAsync<ScopeException>(() => service.ExecuteAsync(scope,
            new("hr", "employee", ["department"], Limit: 200), TestContext.Current.CancellationToken));
        Assert.Equal("RESPONSE_LIMIT_EXCEEDED", error.Message);
    }

    /// <summary>Menyusun layanan dengan katalog dan adapter sintetis. Contoh: satu kolom department tersedia pada hr.</summary>
    private static (QueryService Service, InMemoryTokenStore Store, ScopeRequest Scope, FixtureAdapter Adapter) Create(bool filterEnabled = true)
    {
        var catalog = new ApprovedCatalog([new("hr", DatabaseProvider.SqlServer, "TOKENDB_DB_HR",
            [new("employee", "dbo", "employee", [new("department", ColumnAction.Allow, FilterEnabled: filterEnabled)])])]);
        var access = new AnalysisAccess("demo", "lab", ["hr"], catalog.PolicyVersion);
        var store = new InMemoryTokenStore(catalog, TimeProvider.System, new());
        var adapter = new FixtureAdapter();
        return (new(catalog, new AdapterRegistry([adapter], catalog), store, store), store, new(store.Create(access), access), adapter);
    }

    private sealed class FixtureAdapter : IDatabaseAdapter, IReadQueryAdapter
    {
        public DatabaseProvider Provider => DatabaseProvider.SqlServer;
        public Action? AfterRead { get; set; }
        public string Value { get; set; } = "Engineering";
        public int Count { get; set; } = 1;

        /// <summary>Mengembalikan skema sintetis tetap. Contoh: department bertipe string dan tidak nullable.</summary>
        public Task<IReadOnlyDictionary<string, DatabaseColumn>> DescribeTableAsync(CatalogSource source, CatalogTable table,
            CancellationToken cancellationToken) => Task.FromResult<IReadOnlyDictionary<string, DatabaseColumn>>(
            new Dictionary<string, DatabaseColumn> { ["department"] = new("string", false, true) });

        /// <summary>Mengirim baris tes dan menjalankan aksi sebelum pembacaan selesai. Contoh: aksi penutupan scope berjalan setelah baris pertama.</summary>
        public async IAsyncEnumerable<object?[]> ReadAsync(ReadQuery query, [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await Task.Yield();
            for (var i = 0; i < Count; i++) yield return [Value];
            AfterRead?.Invoke();
        }
    }
}
