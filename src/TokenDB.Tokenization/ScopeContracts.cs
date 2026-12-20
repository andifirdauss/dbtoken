using TokenDB.Domain;

namespace TokenDB.Tokenization;

public interface IAnalysisScopeService
{
    /// <summary>Membuat scope terikat pada izin tepercaya. Contoh: scope untuk demo/lab hanya bisa dipakai akun demo pada tenant lab.</summary>
    Guid Create(AnalysisAccess access);
    /// <summary>Memeriksa akses scope dengan versi kebijakan saat ini. Contoh: scope versi 1 ditolak saat izin berubah ke versi 2.</summary>
    void Validate(ScopeRequest request);
    /// <summary>Menutup scope beserta seluruh pemetaannya. Contoh: scope yang ditutup tidak bisa memakai NIK_1 lagi.</summary>
    void Expire(ScopeRequest request);
}

public interface ITokenizationService
{
    /// <summary>Menerjemahkan nilai string di kolom yang disetujui menjadi token. Contoh: 0012 menjadi NIK_1.</summary>
    string? Tokenize(ScopeRequest request, string source, string table, string column, string? value);
    /// <summary>Menerjemahkan token hanya dalam scope dan grup kolom yang disetujui. Contoh: NIK_1 kembali menjadi 0012 untuk parameter internal.</summary>
    string Resolve(ScopeRequest request, string source, string table, string column, string token);
}

public sealed record TokenStoreLimits
{
    public TimeSpan Idle { get; init; } = TimeSpan.FromMinutes(30);
    public TimeSpan Absolute { get; init; } = TimeSpan.FromHours(8);
    public int MaxScopes { get; init; } = 128;
    public int MaxEntriesPerScope { get; init; } = 100_000;
    public long BudgetBytes { get; init; } = 128L * 1024 * 1024;
    public int MaxValueLength { get; init; } = 4096;
}
