namespace TokenDB.Tokenization;

public sealed partial class InMemoryTokenStore
{
    /// <summary>Melepas seluruh pemetaan dan membebaskan anggaran scope saat lock dipegang. Contoh: slot akun demo kembali tersedia setelah expire.</summary>
    private void Remove(Guid id, ScopeState state)
    {
        _scopes.Remove(id);
        _charged -= state.Charge;
    }
}
