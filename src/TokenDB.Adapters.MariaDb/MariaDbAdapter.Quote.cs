namespace TokenDB.Adapters.MariaDb;

public sealed partial class MariaDbAdapter
{
    /// <summary>Mengapit identifier dengan backtick dan menggandakan backtick internal. Contoh: employee menjadi `employee`.</summary>
    private static string Quote(string name) => $"`{name.Replace("`", "``", StringComparison.Ordinal)}`";
}
