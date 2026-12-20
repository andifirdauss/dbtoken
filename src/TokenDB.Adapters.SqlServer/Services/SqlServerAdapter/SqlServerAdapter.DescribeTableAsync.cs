using System.Data;
using Microsoft.Data.SqlClient;
using TokenDB.Adapters.Abstractions;
using TokenDB.Domain;

namespace TokenDB.Adapters.SqlServer;

public sealed partial class SqlServerAdapter
{
    /// <summary>Membaca nama, tipe, dan aturan NULL dari katalog SQL Server dengan parameter, lalu menyaring kolom. Contoh: dbo.approved_employee mengembalikan nik yang disetujui tanpa membaca data pegawai.</summary>
    public async Task<IReadOnlyDictionary<string, DatabaseColumn>> DescribeTableAsync(
        CatalogSource source, CatalogTable table, CancellationToken cancellationToken)
    {
        var options = new SqlConnectionStringBuilder(secrets.GetConnectionString(source.SecretReference))
        {
            ApplicationIntent = ApplicationIntent.ReadOnly,
            ConnectTimeout = 10,
            PersistSecurityInfo = false
        };
        await using var connection = new SqlConnection(options.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandTimeout = 10;
        command.CommandText = """
            SELECT s.name, o.name, c.name, c.system_type_id, c.is_nullable
            FROM sys.schemas AS s
            JOIN sys.objects AS o ON o.schema_id = s.schema_id
            JOIN sys.columns AS c ON c.object_id = o.object_id
            WHERE s.name = @schema AND o.name = @table AND o.type IN ('U', 'V')
              AND o.is_ms_shipped = 0 AND c.is_hidden = 0;
            """;
        command.Parameters.Add("@schema", SqlDbType.NVarChar, 128).Value = table.Schema;
        command.Parameters.Add("@table", SqlDbType.NVarChar, 128).Value = table.Name;

        var approved = table.Columns.Where(c => c.Action is not ColumnAction.Deny)
            .Select(c => c.Name).ToHashSet(StringComparer.Ordinal);
        var result = new Dictionary<string, DatabaseColumn>(StringComparer.Ordinal);
        await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SingleResult, cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            if (reader.GetString(0) != table.Schema || reader.GetString(1) != table.Name)
                continue;
            var name = reader.GetString(2);
            if (approved.Contains(name))
                result.Add(name, new DatabaseColumn(GetLogicalType(reader.GetByte(3)), reader.GetBoolean(4)));
        }
        return result;
    }
}
