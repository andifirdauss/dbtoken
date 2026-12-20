using TokenDB.Adapters.Abstractions;
using TokenDB.Domain;

namespace TokenDB.Application;

public sealed partial class QueryService
{
    /// <summary>Mengubah nilai menurut kebijakan proyeksi. Contoh: NIK asli menjadi token, REDACT menjadi NULL, dan department dipertahankan.</summary>
    private object?[] ProtectRow(ScopeRequest scope, ReadQuery query, object?[] row)
    {
        var result = new object?[row.Length];
        for (var i = 0; i < row.Length; i++)
        {
            var column = query.Columns[i];
            result[i] = column.Action switch
            {
                ColumnAction.Redact => null,
                ColumnAction.Tokenize when row[i] is null or string =>
                    tokens.Tokenize(scope, query.Source.Id, query.Table.Id, column.Name, (string?)row[i]),
                ColumnAction.Allow when row[i] is null or string or bool or byte or short or int or long or decimal or float or double
                    or DateOnly or TimeOnly or TimeSpan or DateTime or DateTimeOffset or Guid or byte[] => row[i],
                _ => throw new ScopeException("COLUMN_TYPE_UNSUPPORTED")
            };
        }
        return result;
    }
}
