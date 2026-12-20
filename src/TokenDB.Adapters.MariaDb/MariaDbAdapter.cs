using TokenDB.Adapters.Abstractions;
using TokenDB.Domain;

namespace TokenDB.Adapters.MariaDb;

/// <summary>Menerima penyedia rahasia dari DI. Contoh: sumber hr mengambil koneksi dari TOKENDB_DB_HR.</summary>
public sealed partial class MariaDbAdapter(IConnectionSecrets secrets) : IDatabaseAdapter, IReadQueryAdapter
{
    public DatabaseProvider Provider => DatabaseProvider.MariaDb;
}
