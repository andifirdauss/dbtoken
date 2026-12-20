using TokenDB.Domain;

namespace TokenDB.Tokenization;

public sealed partial class InMemoryTokenStore : IAnalysisScopeService, ITokenizationService
{
    private const long ScopeCharge = 4096;
    private const long GroupCharge = 1024;
    private readonly object _gate = new();
    private readonly Dictionary<Guid, ScopeState> _scopes = new();
    private readonly TimeProvider _clock;
    private readonly TokenStoreLimits _limits;
    private readonly ApprovedCatalog _catalog;
    private long _charged;

    /// <summary>Menerima katalog, jam, dan batas kapasitas lewat DI. Contoh: jam tes dapat memajukan waktu tanpa menunggu TTL selesai.</summary>
    public InMemoryTokenStore(ApprovedCatalog catalog, TimeProvider clock, TokenStoreLimits limits)
    {
        if (limits.Idle <= TimeSpan.Zero || limits.Absolute < limits.Idle || limits.MaxScopes <= 0 ||
            limits.MaxEntriesPerScope <= 0 || limits.BudgetBytes < ScopeCharge || limits.MaxValueLength <= 0)
            throw new ArgumentOutOfRangeException(nameof(limits));
        _catalog = catalog;
        _clock = clock;
        _limits = limits;
    }

    /// <summary>Menyimpan pemilik, waktu awal, izin sumber, dan pemetaan scope. Contoh: satu scope demo memiliki grup hr/NIK.</summary>
    private sealed class ScopeState(AnalysisAccess access, HashSet<string> sources, long timestamp)
    {
        internal readonly string Principal = access.PrincipalId;
        internal readonly string Tenant = access.TenantId;
        internal readonly HashSet<string> Sources = sources;
        internal readonly long Created = timestamp;
        internal long Touched = timestamp;
        internal readonly Dictionary<(string Source, string Group), GroupState> Groups = new();
        internal long Charge = ScopeCharge;
        internal int Count;
    }

    private sealed class GroupState
    {
        internal readonly Dictionary<string, string> Forward = new(StringComparer.Ordinal);
        internal readonly Dictionary<string, string> Reverse = new(StringComparer.Ordinal);
        internal int Sequence;
    }
}
