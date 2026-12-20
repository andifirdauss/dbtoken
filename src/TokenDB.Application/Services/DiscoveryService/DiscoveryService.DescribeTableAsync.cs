using TokenDB.Adapters.Abstractions;
using TokenDB.Domain;

namespace TokenDB.Application;

public sealed partial class DiscoveryService
{
    /// <summary>Memeriksa izin, membaca metadata dalam batas waktu, lalu membentuk deskripsi aman. Contoh: nik muncul sebagai string, sedangkan salary berstatus DENY tidak muncul.</summary>
    public async Task<TableDescription> DescribeTableAsync(string source, string table, CancellationToken cancellationToken)
    {
        var approvedSource = GetSource(source);
        var approvedTable = approvedSource.Tables.FirstOrDefault(t => t.Id == table) ?? throw DiscoveryException.NotFound();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(20));
        var adapter = adapters.Get(approvedSource.Provider);
        IReadOnlyDictionary<string, DatabaseColumn> metadata;
        try
        {
            metadata = await adapter.DescribeTableAsync(approvedSource, approvedTable, deadline.Token);
            deadline.Token.ThrowIfCancellationRequested();
        }
        catch (Exception)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw DiscoveryException.Unavailable();
        }

        var columns = new List<ColumnDescription>();
        foreach (var column in approvedTable.Columns.Where(c => c.Action is not ColumnAction.Deny))
        {
            if (!metadata.TryGetValue(column.Name, out var dbColumn))
                throw DiscoveryException.Unavailable();

            var (type, nullable) = column.Action switch
            {
                ColumnAction.Tokenize => ("string", dbColumn.Nullable),
                ColumnAction.Redact => ("string", true),
                _ when dbColumn.LogicalType is "string" or "integer" or "number" or "boolean" or "date" or
                    "time" or "datetime" or "uuid" or "binary" => (dbColumn.LogicalType, dbColumn.Nullable),
                _ => throw DiscoveryException.Unavailable()
            };
            columns.Add(new ColumnDescription(column.Name, type, nullable,
                column.Action.ToString().ToUpperInvariant(), column.Group));
        }
        return new TableDescription(approvedSource.Id, approvedTable.Id, columns);
    }
}
