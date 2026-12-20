using System.Text.RegularExpressions;
using TokenDB.Application;
using TokenDB.Domain;

namespace TokenDB.Host;

public sealed partial class SqlProjectionParser
{
    private const string IdentifierPattern = "[A-Za-z_][A-Za-z0-9_]*";
    private const string Space = "[ \\t\\r\\n]";
    private static readonly Regex Projection = new(
        $@"\A{Space}*(?i:SELECT){Space}+(?<columns>{IdentifierPattern}(?:{Space}*,{Space}*{IdentifierPattern})*){Space}+(?i:FROM){Space}+(?<table>{IdentifierPattern}){Space}*(?<end>;?){Space}*\z",
        RegexOptions.NonBacktracking | RegexOptions.CultureInvariant);

    /// <summary>Mengurai grammar tertutup menjadi proyeksi dan satu sumber lineage. Contoh: nik, department berasal langsung dari ID employee.</summary>
    private static QueryInput ParseRestricted(DatabaseProvider provider, string source, string sql, int limit)
    {
        if (sql is not { Length: > 0 and <= 4096 }) throw new ScopeException("SQL_UNSUPPORTED");
        var match = Projection.Match(sql);
        if (!match.Success || (provider == DatabaseProvider.Oracle && match.Groups["end"].Length != 0))
            throw new ScopeException("SQL_UNSUPPORTED");
        var table = match.Groups["table"].Value;
        var columns = match.Groups["columns"].Value.Split(',', StringSplitOptions.TrimEntries);
        if (table.Length > 128 || columns.Any(c => c.Length > 128)) throw new ScopeException("SQL_UNSUPPORTED");
        return new QueryInput(source, table, columns, Limit: limit);
    }
}
