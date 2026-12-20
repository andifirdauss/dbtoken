using TokenDB.Domain;

namespace TokenDB.Application;

public sealed partial class DiscoveryService
{
    /// <summary>Mencari ID sumber dengan kecocokan persis. Contoh: HR ditolak bila ID terdaftar hanya hr.</summary>
    private CatalogSource GetSource(string source) => catalog.Sources.FirstOrDefault(s => s.Id == source)
        ?? throw DiscoveryException.NotFound();
}
