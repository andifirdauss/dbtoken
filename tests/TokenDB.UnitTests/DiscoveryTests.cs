using TokenDB.Adapters.Abstractions;
using TokenDB.Application;
using TokenDB.Domain;
using TokenDB.Infrastructure;
using Xunit;

namespace TokenDB.UnitTests;

public sealed class DiscoveryTests
{
    /// <summary>Menguji daftar dan deskripsi dari konfigurasi; misalnya kolom NIK bertipe string walau tipe fisiknya integer.</summary>
    [Fact]
    public async Task OnlyApprovedMetadataIsPublished()
    {
        var adapter = new StubAdapter(_ => Task.FromResult<IReadOnlyDictionary<string, DatabaseColumn>>(
            new Dictionary<string, DatabaseColumn>
            {
                ["nik"] = new("integer", false), ["salary"] = new("number", false), ["unknown"] = new("string", true)
            }));
        var service = CreateService(adapter);

        Assert.Equal(["hr"], service.ListSources());
        Assert.Equal(["employee"], service.ListTables("hr"));
        var description = await service.DescribeTableAsync("hr", "employee", TestContext.Current.CancellationToken);
        Assert.Equal(new ColumnDescription("nik", "string", false, "TOKENIZE", "NIK"), Assert.Single(description.Columns));
    }

    /// <summary>Memastikan ID yang tidak disetujui ditolak sebelum akses database; contohnya tabel payroll.</summary>
    [Theory]
    [InlineData("hr", "payroll")]
    [InlineData("ops", "employee")]
    [InlineData("HR", "employee")]
    public async Task UnapprovedIdsNeverReachAdapter(string source, string table)
    {
        var adapter = new StubAdapter(_ => throw new InvalidOperationException());
        var error = await Assert.ThrowsAsync<DiscoveryException>(() =>
            CreateService(adapter).DescribeTableAsync(source, table, TestContext.Current.CancellationToken));

        Assert.Equal("NOT_FOUND", error.Message);
        Assert.Equal(0, adapter.Calls);
    }

    /// <summary>Memastikan perubahan skema atau kegagalan driver tidak bocor; contoh: driver mengirim SECRET_CANARY.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AdapterFailureOrSchemaDriftReturnsSafeError(bool driverFailed)
    {
        var adapter = new StubAdapter(_ => driverFailed ? throw new InvalidOperationException("SECRET_CANARY") :
            Task.FromResult<IReadOnlyDictionary<string, DatabaseColumn>>(new Dictionary<string, DatabaseColumn>()));
        var error = await Assert.ThrowsAsync<DiscoveryException>(() =>
            CreateService(adapter).DescribeTableAsync("hr", "employee", TestContext.Current.CancellationToken));

        Assert.Equal("METADATA_UNAVAILABLE", error.Message);
        Assert.Null(error.InnerException);
    }

    /// <summary>Memastikan pembatalan klien diteruskan tanpa mengembalikan pesan mentah; contoh: permintaan sudah dibatalkan sebelum membaca katalog.</summary>
    [Fact]
    public async Task CancellationDoesNotExposeDriverError()
    {
        using var cancellation = new CancellationTokenSource();
        var adapter = new StubAdapter(ct => { Assert.True(ct.IsCancellationRequested); throw new InvalidOperationException("SECRET_CANARY"); });
        await cancellation.CancelAsync();

        var error = await Assert.ThrowsAsync<OperationCanceledException>(() =>
            CreateService(adapter).DescribeTableAsync("hr", "employee", cancellation.Token));
        Assert.Null(error.InnerException);
        Assert.DoesNotContain("SECRET_CANARY", error.Message);
    }

    /// <summary>Memastikan konfigurasi kosong tidak membuka akses; contoh: environment belum punya TOKENDB_CATALOG_PATH.</summary>
    [Fact]
    public void MissingCatalogApprovesNothing() => Assert.Empty(JsonCatalog.Load(null).Sources);

    /// <summary>Memastikan katalog menolak aturan kolom yang ambigu; contoh: kolom nik dan NIK dianggap duplikat.</summary>
    [Fact]
    public void RejectsAmbiguousColumnNames() => Assert.Throws<InvalidDataException>(() => new ApprovedCatalog(
        [new("hr", DatabaseProvider.SqlServer, "TOKENDB_DB_HR", [new("employee", "dbo", "employees",
            [new("nik", ColumnAction.Allow), new("NIK", ColumnAction.Deny)])])]));

    /// <summary>Membuat fixture discovery dari adapter palsu dan katalog kecil; misalnya hr/employee yang mengekspos nik.</summary>
    private static DiscoveryService CreateService(IDatabaseAdapter adapter)
    {
        var catalog = new ApprovedCatalog([new("hr", DatabaseProvider.SqlServer, "TOKENDB_DB_HR",
            [new("employee", "dbo", "employees", [new("nik", ColumnAction.Tokenize, "NIK"), new("salary", ColumnAction.Deny)])])]);
        return new DiscoveryService(catalog, new AdapterRegistry([adapter], catalog));
    }

    /// <summary>Menerima skenario uji lewat konstruktor. Contoh: skenario mengembalikan metadata nik saat dipanggil.</summary>
    private sealed class StubAdapter(Func<CancellationToken, Task<IReadOnlyDictionary<string, DatabaseColumn>>> describe) : IDatabaseAdapter
    {
        public DatabaseProvider Provider => DatabaseProvider.SqlServer;
        public int Calls { get; private set; }

        /// <summary>Mencatat panggilan lalu menjalankan skenario fixture; contohnya mengembalikan metadata nik.</summary>
        public Task<IReadOnlyDictionary<string, DatabaseColumn>> DescribeTableAsync(
            CatalogSource source, CatalogTable table, CancellationToken cancellationToken)
        {
            Calls++;
            return describe(cancellationToken);
        }
    }
}
