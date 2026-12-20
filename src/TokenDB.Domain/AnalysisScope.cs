namespace TokenDB.Domain;

/// <summary>Bukti otorisasi dari host tepercaya, bukan DTO klien. Contoh: akun demo di tenant lab boleh mengakses sumber hr.</summary>
public sealed record AnalysisAccess(string PrincipalId, string TenantId, IReadOnlyCollection<string> Sources, int PolicyVersion);

/// <summary>Referensi scope untuk operasi internal. Contoh: host memasangkan scope buatan server dengan identitas klien yang sudah diautentikasi.</summary>
public sealed record ScopeRequest(Guid Id, AnalysisAccess Access);

public sealed class ScopeException : Exception
{
    /// <summary>Menyimpan kode aman tanpa data mentah. Contoh: TOKEN_UNKNOWN tidak memuat token yang dikirim.</summary>
    public ScopeException(string code) : base(code) { }
}
