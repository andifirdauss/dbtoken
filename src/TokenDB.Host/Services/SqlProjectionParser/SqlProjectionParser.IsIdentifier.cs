using Microsoft.SqlServer.TransactSql.ScriptDom;

namespace TokenDB.Host;

public sealed partial class SqlProjectionParser
{
    /// <summary>Menerima identifier sederhana sesuai katalog. Contoh: employee_nik diterima, identifier dalam kurung siku ditolak.</summary>
    private static bool IsIdentifier(Identifier identifier) => identifier.QuoteType == QuoteType.NotQuoted &&
        identifier.Value is { Length: > 0 and <= 128 } value && (char.IsAsciiLetter(value[0]) || value[0] == '_') &&
        value.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');
}
