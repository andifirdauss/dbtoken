using TokenDB.Domain;

namespace TokenDB.Tokenization;

public sealed partial class InMemoryTokenStore
{
    /// <summary>Memeriksa scope secara atomik sebelum akses. Contoh: scope yang sudah ditutup menghasilkan SCOPE_EXPIRED.</summary>
    public void Validate(ScopeRequest request)
    {
        lock (_gate) _ = GetScope(request);
    }
}
