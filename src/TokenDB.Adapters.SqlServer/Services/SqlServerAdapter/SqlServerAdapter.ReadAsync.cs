using System.Data;
using System.Runtime.CompilerServices;
using Microsoft.Data.SqlClient;
using TokenDB.Adapters.Abstractions;

namespace TokenDB.Adapters.SqlServer;

public sealed partial class SqlServerAdapter
{
    /// <summary>Membuka koneksi untuk satu query, membaca baris berurutan, lalu melepas koneksi. Contoh: pembatalan saat membaca attendance menghentikan enumerasi.</summary>
    public async IAsyncEnumerable<object?[]> ReadAsync(ReadQuery query, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(GetReadConnectionString(query.Source.SecretReference));
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandTimeout = 30;
        BuildReadCommand(command, query);
        await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SingleResult | CommandBehavior.SequentialAccess, cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var row = new object?[query.Columns.Count];
            for (var i = 0; i < row.Length; i++)
                row[i] = await reader.IsDBNullAsync(i, cancellationToken) ? null : await reader.GetFieldValueAsync<object>(i, cancellationToken);
            yield return row;
        }
    }
}
