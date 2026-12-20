using TokenDB.Adapters.Abstractions;
using TokenDB.Domain;

namespace TokenDB.Adapters.SqlServer;

/// <summary>Menerima penyedia rahasia lewat DI. Contoh: saat metadata HR dibutuhkan, adapter meminta koneksi dari TOKENDB_DB_HR.</summary>
public sealed partial class SqlServerAdapter(IConnectionSecrets secrets) : IDatabaseAdapter, IReadQueryAdapter
{
    public DatabaseProvider Provider => DatabaseProvider.SqlServer;
}
