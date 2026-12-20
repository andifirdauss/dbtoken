using Microsoft.AspNetCore.Http;

namespace TokenDB.Host;

internal static partial class SetupDashboard
{
    /// <summary>Membaca profil lokal. Contoh: profil baru berisi daftar sumber kosong.</summary>
    private static IResult ReadCatalog() => ExistingCatalogPath() is { } path
        ? Results.File(Path.GetFullPath(path), "application/json") : Results.Json(new { version = 1, policyVersion = 0, sources = Array.Empty<object>() });
}
