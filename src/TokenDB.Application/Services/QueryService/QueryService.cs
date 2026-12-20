using TokenDB.Adapters.Abstractions;
using TokenDB.Domain;
using TokenDB.Tokenization;

namespace TokenDB.Application;

/// <summary>Menerima katalog, adapter, dan layanan scope/token melalui DI. Contoh: query hr hanya memakai adapter provider yang disetujui.</summary>
public sealed partial class QueryService(ApprovedCatalog catalog, IAdapterRegistry adapters,
    IAnalysisScopeService scopes, ITokenizationService tokens) : IQueryService
{
    private const int MaxResponseBytes = 2 * 1024 * 1024;
}
