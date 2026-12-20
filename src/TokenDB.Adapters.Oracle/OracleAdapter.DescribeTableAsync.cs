using Oracle.ManagedDataAccess.Client;
using TokenDB.Adapters.Abstractions;
using TokenDB.Domain;

namespace TokenDB.Adapters.Oracle;

public sealed partial class OracleAdapter
{
    /// <summary>Mencari metadata kolom tabel atau view Oracle yang disetujui. Contoh: NIK pada EMPLOYEE dipetakan ke string.</summary>
    public async Task<IReadOnlyDictionary<string, DatabaseColumn>> DescribeTableAsync(CatalogSource source, CatalogTable table,
        CancellationToken cancellationToken)
    {
        await using var connection = new OracleConnection(secrets.GetConnectionString(source.SecretReference));
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.BindByName = true;
        command.CommandTimeout = 10;
        command.CommandText = """
            SELECT c.COLUMN_NAME, c.DATA_TYPE, c.NULLABLE
            FROM ALL_TAB_COLUMNS c
            WHERE c.OWNER = :p_owner AND c.TABLE_NAME = :p_table
            AND EXISTS (SELECT 1 FROM ALL_OBJECTS o WHERE o.OWNER = c.OWNER AND o.OBJECT_NAME = c.TABLE_NAME
                AND o.OBJECT_TYPE IN ('TABLE', 'VIEW'))
            """;
        command.Parameters.Add("p_owner", OracleDbType.Varchar2).Value = table.Schema;
        command.Parameters.Add("p_table", OracleDbType.Varchar2).Value = table.Name;
        var approved = table.Columns.Where(c => c.Action != ColumnAction.Deny).Select(c => c.Name).ToHashSet(StringComparer.Ordinal);
        var result = new Dictionary<string, DatabaseColumn>(StringComparer.Ordinal);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var name = reader.GetString(0);
            if (!approved.Contains(name)) continue;
            var type = reader.GetString(1);
            result.Add(name, new DatabaseColumn(LogicalType(type), reader.GetString(2) == "Y", type == "VARCHAR2"));
        }
        return result;
    }
}
