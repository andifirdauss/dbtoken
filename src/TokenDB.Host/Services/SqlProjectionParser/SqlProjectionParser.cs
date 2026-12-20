using TokenDB.Application;
using TokenDB.Domain;

namespace TokenDB.Host;

public interface ISqlProjectionParser
{
    /// <summary>Menerjemahkan proyeksi SQL terbatas. Contoh: SELECT nik FROM employee menjadi query terstruktur.</summary>
    QueryInput Parse(string source, string sql, int limit);
    /// <summary>Memilih parser sesuai provider. Contoh: Oracle memakai grammar proyeksi tanpa titik koma.</summary>
    QueryInput Parse(DatabaseProvider provider, string source, string sql, int limit);
}

public sealed partial class SqlProjectionParser : ISqlProjectionParser;
