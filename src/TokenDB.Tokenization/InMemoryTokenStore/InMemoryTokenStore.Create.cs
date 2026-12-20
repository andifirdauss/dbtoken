using TokenDB.Domain;

namespace TokenDB.Tokenization;

public sealed partial class InMemoryTokenStore
{
    /// <summary>Memeriksa akses, membersihkan scope kedaluwarsa, lalu membuat ID server baru. Contoh: akun demo mendapat satu slot untuk sumber hr.</summary>
    public Guid Create(AnalysisAccess access)
    {
        if (access.PolicyVersion != _catalog.PolicyVersion || access.PrincipalId is not { Length: > 0 and <= 256 } ||
            access.TenantId is not { Length: > 0 and <= 256 } || access.Sources is null || access.Sources.Count is < 1 or > 32)
            throw new ScopeException("SCOPE_FORBIDDEN");
        var sources = access.Sources.ToHashSet(StringComparer.Ordinal);
        if (sources.Any(id => !_catalog.Sources.Any(source => source.Id == id)))
            throw new ScopeException("SCOPE_FORBIDDEN");

        lock (_gate)
        {
            var now = _clock.GetTimestamp();
            foreach (var (id, state) in _scopes)
                if (IsExpired(state, now)) Remove(id, state);
            if (_scopes.Count >= _limits.MaxScopes || ScopeCharge > _limits.BudgetBytes - _charged)
                throw new ScopeException("SCOPE_LIMIT_EXCEEDED");
            var created = Guid.NewGuid();
            _scopes.Add(created, new ScopeState(access, sources, now));
            _charged += ScopeCharge;
            return created;
        }
    }
}
