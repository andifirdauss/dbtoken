namespace TokenDB.Application;

public sealed record ColumnDescription(string Name, string Type, bool Nullable, string Action, string? TokenGroup);
public sealed record TableDescription(string Source, string Table, IReadOnlyList<ColumnDescription> Columns);

public sealed class DiscoveryException : Exception
{
    /// <summary>Menyimpan kode aman sebagai pesan. Contoh: NOT_FOUND dapat dikirim tanpa detail database.</summary>
    private DiscoveryException(string code) : base(code) { }
    /// <summary>Membuat kesalahan untuk target di luar daftar izin. Contoh: payroll yang tidak disetujui menghasilkan NOT_FOUND.</summary>
    public static DiscoveryException NotFound() => new("NOT_FOUND");
    /// <summary>Mengganti detail kegagalan dengan kode umum. Contoh: kolom fisik yang hilang menghasilkan METADATA_UNAVAILABLE.</summary>
    public static DiscoveryException Unavailable() => new("METADATA_UNAVAILABLE");
}
