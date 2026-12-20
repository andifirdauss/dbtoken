using TokenDB.Adapters.Abstractions;
using TokenDB.Domain;

namespace TokenDB.Application;

/// <summary>Menerima katalog izin dan pemilih adapter lewat DI. Contoh: deskripsi hr diperiksa di katalog sebelum memilih adapter SQL Server.</summary>
public sealed partial class DiscoveryService(ApprovedCatalog catalog, IAdapterRegistry adapters) : IDiscoveryService;
