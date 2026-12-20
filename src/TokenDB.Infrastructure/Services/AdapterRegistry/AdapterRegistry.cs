using TokenDB.Adapters.Abstractions;
using TokenDB.Domain;

namespace TokenDB.Infrastructure;

public sealed partial class AdapterRegistry : IAdapterRegistry
{
    private readonly Dictionary<DatabaseProvider, IDatabaseAdapter> _adapters = new();

    /// <summary>Menyusun peta adapter dari DI dan memeriksa kebutuhan katalog. Contoh: dua adapter SqlServer menyebabkan startup gagal.</summary>
    public AdapterRegistry(IEnumerable<IDatabaseAdapter> adapters, ApprovedCatalog catalog)
    {
        foreach (var adapter in adapters)
            if (!_adapters.TryAdd(adapter.Provider, adapter))
                throw new InvalidOperationException("DUPLICATE_ADAPTER");

        if (catalog.Sources.Any(s => !_adapters.ContainsKey(s.Provider)))
            throw new InvalidOperationException("ADAPTER_UNAVAILABLE");
    }
}
