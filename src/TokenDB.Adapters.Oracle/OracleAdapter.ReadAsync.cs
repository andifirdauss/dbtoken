using System.Globalization;
using System.Runtime.CompilerServices;
using Oracle.ManagedDataAccess.Client;
using TokenDB.Adapters.Abstractions;
using TokenDB.Domain;

namespace TokenDB.Adapters.Oracle;

public sealed partial class OracleAdapter
{
    /// <summary>Membaca proyeksi Oracle dengan parameter bernama dan batas baris. Contoh: 0012 dibinding ke p0 untuk perbandingan biner.</summary>
    public async IAsyncEnumerable<object?[]> ReadAsync(ReadQuery query, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using var connection = new OracleConnection(secrets.GetConnectionString(query.Source.SecretReference));
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.BindByName = true;
        command.CommandTimeout = 30;
        var projection = string.Join(", ", query.Columns.SelectMany(c => Projection(c, query.Metadata[c.Name])));
        var predicates = new List<string>();
        for (var i = 0; i < query.Filters.Count; i++)
        {
            var filter = query.Filters[i];
            if (filter.Value.Length == 0)
            {
                // Oracle treats an empty VARCHAR2 as NULL; eq on an empty string matches no rows.
                predicates.Add("1 = 0");
                continue;
            }
            var parameter = "p" + i.ToString(CultureInfo.InvariantCulture);
            predicates.Add($"{Quote(filter.Column.Name)} COLLATE BINARY = :{parameter}");
            command.Parameters.Add(parameter, OracleDbType.Varchar2).Value = filter.Value;
        }
        predicates.Add("ROWNUM <= :rowLimit");
        command.Parameters.Add("rowLimit", OracleDbType.Int32).Value = query.Limit;
        command.CommandText = $"SELECT {projection} FROM {Quote(query.Table.Schema)}.{Quote(query.Table.Name)} WHERE {string.Join(" AND ", predicates)}";
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var row = new object?[query.Columns.Count];
            for (var i = 0; i < row.Length; i++)
            {
                if (reader.GetInt32(i * 2) != 0) throw new ScopeException("CELL_LIMIT_EXCEEDED");
                if (await reader.IsDBNullAsync(i * 2 + 1, cancellationToken)) continue;
                var value = reader.GetValue(i * 2 + 1);
                if (value is string { Length: > 16384 } or byte[] { Length: > 65536 }) throw new ScopeException("CELL_LIMIT_EXCEEDED");
                row[i] = value;
            }
            yield return row;
        }
    }
}
