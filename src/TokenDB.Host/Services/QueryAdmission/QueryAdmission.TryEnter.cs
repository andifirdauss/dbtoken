using System.Threading.RateLimiting;

namespace TokenDB.Host;

public sealed partial class QueryAdmission
{
    /// <summary>Memeriksa slot aktif dan kuota laju tanpa antrean. Contoh: jika kuota laju habis, slot aktif dikembalikan.</summary>
    public RateLimitLease? TryEnter()
    {
        var slot = _concurrency.AttemptAcquire();
        if (slot.IsAcquired)
        {
            using var credit = _rate.AttemptAcquire();
            if (credit.IsAcquired) return slot;
        }
        slot.Dispose();
        return null;
    }
}
