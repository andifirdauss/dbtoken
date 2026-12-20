using System.Data;
using System.Globalization;
using Microsoft.Data.SqlClient;
using TokenDB.Adapters.Abstractions;
using TokenDB.Domain;

namespace TokenDB.Adapters.SqlServer;

public sealed partial class SqlServerAdapter
{
    /// <summary>Menyusun SELECT terbatas dengan nama dari katalog dan parameter nilai. Contoh: filter 0012 masuk @p0; kolom REDACT diambil sebagai NULL.</summary>
    private static void BuildReadCommand(SqlCommand command, ReadQuery query)
    {
        var projection = string.Join(", ", query.Columns.Select(column =>
            column.Action == ColumnAction.Redact ? "NULL" : QuoteIdentifier(column.Name)));
        var predicates = new List<string>(query.Filters.Count);
        for (var i = 0; i < query.Filters.Count; i++)
        {
            var filter = query.Filters[i];
            var parameter = $"@p{i.ToString(CultureInfo.InvariantCulture)}";
            var column = $"CONVERT(nvarchar(max), {QuoteIdentifier(filter.Column.Name)})";
            // BIN2 distinguishes case; the byte length also distinguishes SQL Server's padded comparisons.
            predicates.Add($"({column} COLLATE Latin1_General_100_BIN2 = {parameter} AND DATALENGTH({column}) = DATALENGTH({parameter}))");
            command.Parameters.Add(parameter, SqlDbType.NVarChar, -1).Value = filter.Value;
        }
        var where = predicates.Count == 0 ? "" : " WHERE " + string.Join(" AND ", predicates);
        command.CommandText = $"SELECT TOP (@rowLimit) {projection} FROM {QuoteIdentifier(query.Table.Schema)}.{QuoteIdentifier(query.Table.Name)}{where};";
        command.Parameters.Add("@rowLimit", SqlDbType.Int).Value = query.Limit;
    }
}
