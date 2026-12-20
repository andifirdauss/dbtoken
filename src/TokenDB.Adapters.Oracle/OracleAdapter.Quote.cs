namespace TokenDB.Adapters.Oracle;

public sealed partial class OracleAdapter
{
    /// <summary>Mengapit identifier Oracle tanpa mengubah kapitalisasi. Contoh: nik menjadi "nik".</summary>
    private static string Quote(string identifier) => $"\"{identifier.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
}
