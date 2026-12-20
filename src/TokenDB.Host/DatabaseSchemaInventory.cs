using TokenDB.Adapters.Abstractions;

namespace TokenDB.Host;

/// <summary>Menerima penyedia koneksi lewat DI. Contoh: metadata HR memakai TOKENDB_DB_HR.</summary>
internal sealed partial class DatabaseSchemaInventory(IConnectionSecrets secrets) : ISchemaInventory
{
    private const int MaxColumns = 2_000;
}
