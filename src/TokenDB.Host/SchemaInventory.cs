using TokenDB.Domain;

namespace TokenDB.Host;

internal sealed record ScanInput(DatabaseProvider Provider, string Source, string SecretReference, string? Schema, string? AiProvider, string? Model, bool AllowMetadataSharing, string? AiUrl = null, bool InventoryOnly = false);
internal sealed record ScanColumn(string Schema, string Table, string Column, string Type, bool CanTokenize);

internal interface ISchemaInventory
{
    /// <summary>Membaca daftar tabel dan kolom yang terlihat pada satu koneksi. Contoh: hr menampilkan employee.nik tanpa nilainya.</summary>
    Task<IReadOnlyList<ScanColumn>> ScanAsync(ScanInput input, CancellationToken cancellationToken);
}
