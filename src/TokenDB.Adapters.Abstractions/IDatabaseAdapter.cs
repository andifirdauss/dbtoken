using TokenDB.Domain;

namespace TokenDB.Adapters.Abstractions;

public interface IDatabaseAdapter
{
    DatabaseProvider Provider { get; }
    /// <summary>Membaca metadata tabel melalui adapter provider. Contoh: kolom nik terdaftar sebagai string yang tidak boleh NULL.</summary>
    Task<IReadOnlyDictionary<string, DatabaseColumn>> DescribeTableAsync(
        CatalogSource source, CatalogTable table, CancellationToken cancellationToken);
}

public interface IConnectionSecrets
{
    /// <summary>Mengambil connection string dari penyimpanan rahasia berdasarkan referensi. Contoh: TOKENDB_DB_HR menunjuk ke koneksi HR.</summary>
    string GetConnectionString(string reference);
}

public interface IAdapterRegistry
{
    /// <summary>Memilih adapter berdasarkan provider terdaftar. Contoh: SqlServer mendapat SqlServerAdapter.</summary>
    IDatabaseAdapter Get(DatabaseProvider provider);
}

public sealed record DatabaseColumn(string LogicalType, bool Nullable, bool ExactText = false);
