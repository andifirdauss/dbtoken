using MySqlConnector;
using TokenDB.Adapters.Abstractions;
using TokenDB.Domain;

namespace TokenDB.Adapters.MariaDb;

public sealed partial class MariaDbAdapter
{
    /// <summary>Membaca kolom lewat katalog dengan parameter dan hanya mengembalikan kolom yang disetujui. Contoh: nik muncul, salary berstatus DENY disembunyikan.</summary>
    public async Task<IReadOnlyDictionary<string, DatabaseColumn>> DescribeTableAsync(CatalogSource source, CatalogTable table,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(ConnectionString(source.SecretReference));
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandTimeout = 10;
        command.CommandText = """
            SELECT c.COLUMN_NAME, c.DATA_TYPE, c.IS_NULLABLE
            FROM information_schema.COLUMNS AS c
            JOIN information_schema.TABLES AS t ON BINARY t.TABLE_SCHEMA = BINARY c.TABLE_SCHEMA AND BINARY t.TABLE_NAME = BINARY c.TABLE_NAME
            WHERE BINARY c.TABLE_SCHEMA = BINARY @schema AND BINARY c.TABLE_NAME = BINARY @table
              AND t.TABLE_TYPE IN ('BASE TABLE', 'VIEW');
            """;
        command.Parameters.Add("@schema", MySqlDbType.VarChar).Value = table.Schema;
        command.Parameters.Add("@table", MySqlDbType.VarChar).Value = table.Name;
        var approved = table.Columns.Where(c => c.Action != ColumnAction.Deny).Select(c => c.Name).ToHashSet(StringComparer.Ordinal);
        var result = new Dictionary<string, DatabaseColumn>(StringComparer.Ordinal);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var name = reader.GetString(0);
            if (approved.Contains(name))
            {
                var type = reader.GetString(1);
                result.Add(name, new DatabaseColumn(LogicalType(type), reader.GetString(2) == "YES", type == "varchar"));
            }
        }
        return result;
    }
}
