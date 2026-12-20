using System.Text.Json;
using TokenDB.Adapters.Abstractions;
using TokenDB.Domain;

namespace TokenDB.Application;

public sealed partial class QueryService
{
    /// <summary>Membatasi waktu dan ukuran, mengolah setiap baris, lalu memeriksa scope kembali. Contoh: respons terlalu besar ditolak tanpa mengirim sebagian data.</summary>
    public async Task<QueryResult> ExecuteAsync(ScopeRequest scope, QueryInput input, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var query = BuildReadQuery(scope, input);
        var adapter = adapters.Get(query.Source.Provider);
        if (adapter is not IReadQueryAdapter reader) throw new ScopeException("QUERY_UNAVAILABLE");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        var rows = new List<object?[]>();
        var columns = query.Columns.Select(c => c.Name).ToArray();
        long bytes = JsonSerializer.SerializeToUtf8Bytes(columns, JsonSerializerOptions.Web).Length + 24;
        try
        {
            var metadata = await adapter.DescribeTableAsync(query.Source, query.Table, deadline.Token);
            foreach (var column in query.Columns.Concat(query.Filters.Select(f => f.Column)))
            {
                if (!metadata.TryGetValue(column.Name, out var type) ||
                    (column.Action == ColumnAction.Tokenize && !type.ExactText))
                    throw new ScopeException("COLUMN_TYPE_UNSUPPORTED");
            }
            foreach (var filter in query.Filters)
                if (!metadata[filter.Column.Name].ExactText) throw new ScopeException("FILTER_TYPE_UNSUPPORTED");

            await foreach (var row in reader.ReadAsync(query with { Metadata = metadata }, deadline.Token))
            {
                deadline.Token.ThrowIfCancellationRequested();
                if (rows.Count >= query.Limit || row.Length != columns.Length) throw new ScopeException("QUERY_UNAVAILABLE");
                var safeRow = ProtectRow(scope, query, row);
                bytes += JsonSerializer.SerializeToUtf8Bytes(safeRow, JsonSerializerOptions.Web).LongLength + 1;
                if (bytes > MaxResponseBytes) throw new ScopeException("RESPONSE_LIMIT_EXCEEDED");
                rows.Add(safeRow);
            }
            deadline.Token.ThrowIfCancellationRequested();
            scopes.Validate(scope);
            return new QueryResult(columns, rows);
        }
        catch (ScopeException) { throw; }
        catch (Exception)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new ScopeException(deadline.IsCancellationRequested ? "QUERY_TIMEOUT" : "QUERY_UNAVAILABLE");
        }
    }
}
