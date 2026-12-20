using System.Data;
using System.Globalization;
using System.Runtime.CompilerServices;
using MySqlConnector;
using TokenDB.Adapters.Abstractions;
using TokenDB.Domain;

namespace TokenDB.Adapters.MariaDb;

public sealed partial class MariaDbAdapter
{
    /// <summary>Membaca hasil SELECT berparameter dengan LIMIT. Contoh: token yang sudah pulih sebagai 0012 masuk parameter, bukan teks SQL.</summary>
    public async IAsyncEnumerable<object?[]> ReadAsync(ReadQuery query, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(ConnectionString(query.Source.SecretReference));
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandTimeout = 30;
        var columns = string.Join(", ", query.Columns.SelectMany(c => Projection(c, query.Metadata[c.Name])));
        var predicates = new List<string>();
        for (var i = 0; i < query.Filters.Count; i++)
        {
            var filter = query.Filters[i];
            var parameter = "@p" + i.ToString(CultureInfo.InvariantCulture);
            predicates.Add($"BINARY CONVERT({Quote(filter.Column.Name)} USING utf8mb4) = BINARY CONVERT({parameter} USING utf8mb4)");
            command.Parameters.Add(parameter, MySqlDbType.VarChar).Value = filter.Value;
        }
        var where = predicates.Count == 0 ? "" : " WHERE " + string.Join(" AND ", predicates);
        command.CommandText = $"SELECT {columns} FROM {Quote(query.Table.Schema)}.{Quote(query.Table.Name)}{where} LIMIT @rowLimit;";
        command.Parameters.Add("@rowLimit", MySqlDbType.Int32).Value = query.Limit;
        await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SequentialAccess, cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var row = new object?[query.Columns.Count];
            for (var i = 0; i < row.Length; i++)
            {
                if (reader.GetInt32(i * 2) != 0) throw new ScopeException("CELL_LIMIT_EXCEEDED");
                if (await reader.IsDBNullAsync(i * 2 + 1, cancellationToken)) continue;
                var value = reader.GetValue(i * 2 + 1);
                if (value is string { Length: > 16384 } or byte[] { Length: > 65536 })
                    throw new ScopeException("CELL_LIMIT_EXCEEDED");
                row[i] = value;
            }
            yield return row;
        }
    }
}
