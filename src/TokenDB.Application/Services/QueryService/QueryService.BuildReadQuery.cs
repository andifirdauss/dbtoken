using TokenDB.Adapters.Abstractions;
using TokenDB.Domain;

namespace TokenDB.Application;

public sealed partial class QueryService
{
    /// <summary>Menerjemahkan ID klien ke katalog dan memvalidasi aturan filter. Contoh: eq pada NIK_1 diizinkan, filter NIK literal ditolak.</summary>
    private ReadQuery BuildReadQuery(ScopeRequest scope, QueryInput input)
    {
        scopes.Validate(scope);
        if (input.Columns is not { Length: > 0 and <= 128 } || input.Filters is { Length: > 16 } ||
            input.Limit is < 1 or > 1_000 || input.Columns.Distinct(StringComparer.Ordinal).Count() != input.Columns.Length)
            throw new ScopeException("INVALID_QUERY");

        var source = catalog.Sources.FirstOrDefault(s => s.Id == input.Source && scope.Access.Sources.Contains(s.Id, StringComparer.Ordinal))
            ?? throw new ScopeException("NOT_FOUND");
        var table = source.Tables.FirstOrDefault(t => t.Id == input.Table) ?? throw new ScopeException("NOT_FOUND");
        var columns = input.Columns.Select(name => table.Columns.FirstOrDefault(c => c.Name == name && c.Action != ColumnAction.Deny)
            ?? throw new ScopeException("COLUMN_FORBIDDEN")).ToArray();
        var filters = new List<ReadFilter>();
        foreach (var filter in input.Filters ?? [])
        {
            if (filter is not { Operator: "eq", Value: { Length: <= 4096 } }) throw new ScopeException("INVALID_FILTER");
            var column = table.Columns.FirstOrDefault(c => c.Name == filter.Column);
            if (column is not { FilterEnabled: true }) throw new ScopeException("FILTER_FORBIDDEN");
            var value = (column?.Action, filter.ValueKind) switch
            {
                (ColumnAction.Allow, "literal") => filter.Value,
                (ColumnAction.Tokenize, "token") => tokens.Resolve(scope, source.Id, table.Id, column.Name, filter.Value),
                _ => throw new ScopeException("FILTER_FORBIDDEN")
            };
            filters.Add(new ReadFilter(column!, value));
        }
        return new ReadQuery(source, table, columns, filters, input.Limit);
    }
}
