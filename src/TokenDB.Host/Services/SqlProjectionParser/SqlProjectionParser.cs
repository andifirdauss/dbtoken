using TokenDB.Application;

namespace TokenDB.Host;

public interface ISqlProjectionParser
{
    /// <summary>Menerjemahkan proyeksi SQL terbatas. Contoh: SELECT nik FROM employee menjadi query terstruktur.</summary>
    QueryInput Parse(string source, string sql, int limit);
}

public sealed partial class SqlProjectionParser : ISqlProjectionParser;
