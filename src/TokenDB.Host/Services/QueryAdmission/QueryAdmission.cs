using System.Threading.RateLimiting;

namespace TokenDB.Host;

public interface IQueryAdmission
{
    /// <summary>Mengambil izin sementara untuk query. Contoh: permintaan kelima saat empat query aktif langsung ditolak.</summary>
    RateLimitLease? TryEnter();
}

public sealed partial class QueryAdmission : IQueryAdmission, IDisposable
{
    private readonly ConcurrencyLimiter _concurrency = new(new() { PermitLimit = 4, QueueLimit = 0 });
    private readonly SlidingWindowRateLimiter _rate = new(new()
    {
        PermitLimit = 60, Window = TimeSpan.FromMinutes(1), SegmentsPerWindow = 6, QueueLimit = 0, AutoReplenishment = true
    });
}
