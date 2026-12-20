using TokenDB.Domain;

namespace TokenDB.Tokenization;

public sealed partial class InMemoryTokenStore
{
    /// <summary>Memvalidasi hak pemilik lalu menghapus scope secara atomik. Contoh: NIK_1 tidak dapat dipakai lagi setelah scope diakhiri.</summary>
    public void Expire(ScopeRequest request)
    {
        lock (_gate) Remove(request.Id, GetScope(request));
    }
}
