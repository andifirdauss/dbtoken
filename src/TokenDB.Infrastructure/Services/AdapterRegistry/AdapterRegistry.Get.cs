using TokenDB.Adapters.Abstractions;
using TokenDB.Domain;

namespace TokenDB.Infrastructure;

public sealed partial class AdapterRegistry
{
    /// <summary>Mengambil adapter dari peta provider. Contoh: SqlServer memilih adapter yang terdaftar untuk SQL Server.</summary>
    public IDatabaseAdapter Get(DatabaseProvider provider) => _adapters.TryGetValue(provider, out var adapter)
        ? adapter : throw new InvalidOperationException("ADAPTER_UNAVAILABLE");
}
