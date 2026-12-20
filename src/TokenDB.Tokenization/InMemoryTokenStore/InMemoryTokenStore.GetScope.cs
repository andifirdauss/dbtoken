using TokenDB.Domain;

namespace TokenDB.Tokenization;

public sealed partial class InMemoryTokenStore
{
    /// <summary>Memeriksa pemilik, versi, akses sumber, dan umur dengan lock aktif. Contoh: mengganti tenant lab menjadi prod menghasilkan SCOPE_FORBIDDEN.</summary>
    private ScopeState GetScope(ScopeRequest request)
    {
        if (!_scopes.TryGetValue(request.Id, out var state)) throw new ScopeException("SCOPE_EXPIRED");
        var access = request.Access;
        if (state.Principal != access.PrincipalId || state.Tenant != access.TenantId)
            throw new ScopeException("SCOPE_FORBIDDEN");
        var now = _clock.GetTimestamp();
        if (IsExpired(state, now) || access.PolicyVersion != _catalog.PolicyVersion ||
            access.Sources is null || access.Sources.Count is < 1 or > 32 || !state.Sources.SetEquals(access.Sources))
        {
            Remove(request.Id, state);
            throw new ScopeException("SCOPE_EXPIRED");
        }
        state.Touched = now;
        return state;
    }
}
