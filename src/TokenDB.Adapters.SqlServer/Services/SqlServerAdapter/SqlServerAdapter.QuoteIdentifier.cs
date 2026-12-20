namespace TokenDB.Adapters.SqlServer;

public sealed partial class SqlServerAdapter
{
    /// <summary>Mengapit nama fisik sesuai aturan SQL Server, termasuk menggandakan kurung penutup. Contoh: employee menjadi [employee].</summary>
    private static string QuoteIdentifier(string name) => $"[{name.Replace("]", "]]", StringComparison.Ordinal)}]";
}
