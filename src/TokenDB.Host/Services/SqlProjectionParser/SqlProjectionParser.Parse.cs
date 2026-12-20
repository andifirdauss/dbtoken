using Microsoft.SqlServer.TransactSql.ScriptDom;
using TokenDB.Application;
using TokenDB.Domain;

namespace TokenDB.Host;

public sealed partial class SqlProjectionParser
{
    /// <summary>Memilih grammar provider lalu membangun kontrak query. Contoh: MariaDB menerima SELECT nik FROM employee;.</summary>
    public QueryInput Parse(DatabaseProvider provider, string source, string sql, int limit) => provider switch
    {
        DatabaseProvider.SqlServer => Parse(source, sql, limit),
        DatabaseProvider.MariaDb or DatabaseProvider.Oracle => ParseRestricted(provider, source, sql, limit),
        _ => throw new ScopeException("SQL_UNSUPPORTED")
    };

    /// <summary>Memeriksa bentuk AST dan membangun ulang proyeksi dari nama sederhana. Contoh: SELECT nik, department FROM employee diterima.</summary>
    public QueryInput Parse(string source, string sql, int limit)
    {
        if (sql is not { Length: > 0 and <= 4096 }) throw new ScopeException("SQL_UNSUPPORTED");
        using var input = new StringReader(sql);
        var fragment = new TSql170Parser(true).Parse(input, out var errors);
        if (errors.Count != 0 || fragment is not TSqlScript { Batches: [{ Statements: [SelectStatement select] }] } ||
            select.QueryExpression is not QuerySpecification { FromClause.TableReferences: [NamedTableReference table] } query ||
            table.SchemaObject.Identifiers is not [Identifier tableName] || !IsIdentifier(tableName))
            throw new ScopeException("SQL_UNSUPPORTED");

        var columns = new List<string>();
        foreach (var element in query.SelectElements)
        {
            if (element is not SelectScalarExpression { ColumnName: null, Expression: ColumnReferenceExpression
                { ColumnType: ColumnType.Regular, MultiPartIdentifier.Identifiers: [Identifier column] } } || !IsIdentifier(column))
                throw new ScopeException("SQL_UNSUPPORTED");
            columns.Add(column.Value);
        }

        // Validate the complete token stream against the AST-derived form. Features the AST also accepts
        // (hints, predicates, ordering, aliases, expressions, extra batches) must not silently disappear.
        string[] expected = ["SELECT", .. columns.SelectMany((name, i) => i == 0 ? new[] { name } : [",", name]), "FROM", tableName.Value];
        var actual = fragment.ScriptTokenStream.Where(t => t.TokenType is not (TSqlTokenType.WhiteSpace or TSqlTokenType.EndOfFile)).ToArray();
        if (actual.Length == expected.Length + 1 && actual[^1].TokenType == TSqlTokenType.Semicolon) actual = actual[..^1];
        if (actual.Length != expected.Length) throw new ScopeException("SQL_UNSUPPORTED");
        for (var i = 0; i < actual.Length; i++)
            if (!string.Equals(expected[i], actual[i].Text,
                i == 0 || i == expected.Length - 2 ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                throw new ScopeException("SQL_UNSUPPORTED");

        return new QueryInput(source, tableName.Value, columns.ToArray(), Limit: limit);
    }
}
