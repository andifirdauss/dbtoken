namespace TokenDB.Host;

internal static partial class SetupDashboard
{
    private static string CatalogPath => Path.Combine(Environment.GetEnvironmentVariable("TOKENDB_PROFILE_DIR") ??
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolderOption.DoNotVerify), "TokenDB"), "catalog.json");
    private static readonly SemaphoreSlim SaveGate = new(1);

    /// <summary>Mengambil profil lokal bila sudah dibuat. Contoh: tokendb mcp sebelum setup berjalan dengan katalog kosong.</summary>
    internal static string? ExistingCatalogPath() => File.Exists(CatalogPath) ? CatalogPath : null;
}
