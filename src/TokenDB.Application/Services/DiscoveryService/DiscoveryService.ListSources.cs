namespace TokenDB.Application;

public sealed partial class DiscoveryService
{
    /// <summary>Mengambil ID sumber saja dari katalog. Contoh: hasil berisi hr, tanpa nama variabel connection string.</summary>
    public IReadOnlyList<string> ListSources() => catalog.Sources.Select(s => s.Id).ToArray();
}
