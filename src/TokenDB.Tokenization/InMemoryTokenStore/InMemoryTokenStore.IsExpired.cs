namespace TokenDB.Tokenization;

public sealed partial class InMemoryTokenStore
{
    /// <summary>Membandingkan waktu monotonik dengan TTL idle dan absolut. Contoh: scope berumur 8 jam kedaluwarsa meski baru dipakai.</summary>
    private bool IsExpired(ScopeState state, long now) =>
        _clock.GetElapsedTime(state.Touched, now) >= _limits.Idle || _clock.GetElapsedTime(state.Created, now) >= _limits.Absolute;
}
