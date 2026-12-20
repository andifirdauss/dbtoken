namespace TokenDB.Host;

public sealed partial class QueryAdmission
{
    /// <summary>Melepas limiter saat host berhenti. Contoh: timer kuota dihentikan saat klien stdio keluar.</summary>
    public void Dispose()
    {
        _rate.Dispose();
        _concurrency.Dispose();
    }
}
