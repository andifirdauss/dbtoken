using TokenDB.Adapters.Abstractions;
using TokenDB.Domain;

namespace TokenDB.Adapters.Oracle;

/// <summary>Menerima penyedia rahasia lewat DI. Contoh: Oracle HR membaca TOKENDB_DB_HR saat membuka sesi.</summary>
public sealed partial class OracleAdapter(IConnectionSecrets secrets) : IDatabaseAdapter, IReadQueryAdapter
{
    public DatabaseProvider Provider => DatabaseProvider.Oracle;
}
