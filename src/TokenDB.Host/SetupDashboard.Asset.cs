using Microsoft.AspNetCore.Http;

namespace TokenDB.Host;

internal static partial class SetupDashboard
{
    /// <summary>Membaca aset yang disertakan paket. Contoh: setup.js disajikan tanpa mencari file di direktori kerja.</summary>
    private static IResult Asset(string name, string contentType) => Results.Stream(
        typeof(SetupDashboard).Assembly.GetManifestResourceStream($"TokenDB.Setup.{name}")!, contentType);
}
