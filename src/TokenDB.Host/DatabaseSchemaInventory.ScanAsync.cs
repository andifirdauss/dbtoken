using System.Data.Common;
using Microsoft.Data.SqlClient;
using MySqlConnector;
using Oracle.ManagedDataAccess.Client;
using TokenDB.Domain;

namespace TokenDB.Host;

internal sealed partial class DatabaseSchemaInventory
{
    /// <summary>Menjalankan satu query katalog tetap sesuai provider, dalam batas waktu dan ukuran. Contoh: schema dbo membatasi inventaris SQL Server.</summary>
    public async Task<IReadOnlyList<ScanColumn>> ScanAsync(ScanInput input, CancellationToken cancellationToken)
    {
        var connectionString = secrets.GetConnectionString(input.SecretReference);
        await using DbConnection connection = input.Provider switch
        {
            DatabaseProvider.SqlServer => new SqlConnection(new SqlConnectionStringBuilder(connectionString)
                { ApplicationIntent = ApplicationIntent.ReadOnly, ConnectTimeout = 10, PersistSecurityInfo = false }.ConnectionString),
            DatabaseProvider.MariaDb => new MySqlConnection(new MySqlConnectionStringBuilder(connectionString)
                { ConnectionTimeout = 10, AllowLoadLocalInfile = false, PersistSecurityInfo = false }.ConnectionString),
            DatabaseProvider.Oracle => new OracleConnection(connectionString),
            _ => throw new ScopeException("INVALID_PROVIDER")
        };
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandTimeout = 15;
        if (command is OracleCommand oracle) oracle.BindByName = true;
        command.CommandText = input.Provider switch
        {
            DatabaseProvider.SqlServer => """
                SELECT s.name, o.name, c.name, TYPE_NAME(c.system_type_id)
                FROM sys.columns c JOIN sys.objects o ON c.object_id=o.object_id JOIN sys.schemas s ON o.schema_id=s.schema_id
                WHERE o.type IN ('U','V') AND o.is_ms_shipped=0 AND c.is_hidden=0
                AND HAS_PERMS_BY_NAME(QUOTENAME(s.name)+'.'+QUOTENAME(o.name), 'OBJECT', 'SELECT')=1
                AND (@owner IS NULL OR s.name=@owner) ORDER BY s.name,o.name,c.column_id
                """,
            DatabaseProvider.MariaDb => """
                SELECT c.TABLE_SCHEMA,c.TABLE_NAME,c.COLUMN_NAME,c.DATA_TYPE FROM information_schema.COLUMNS c
                JOIN information_schema.TABLES t ON BINARY t.TABLE_SCHEMA=BINARY c.TABLE_SCHEMA AND BINARY t.TABLE_NAME=BINARY c.TABLE_NAME
                WHERE c.TABLE_SCHEMA NOT IN ('information_schema','mysql','performance_schema','sys')
                AND t.TABLE_TYPE IN ('BASE TABLE','VIEW') AND FIND_IN_SET('select',LOWER(c.PRIVILEGES))>0
                AND (@owner IS NULL OR BINARY c.TABLE_SCHEMA=BINARY @owner) ORDER BY c.TABLE_SCHEMA,c.TABLE_NAME,c.ORDINAL_POSITION
                """,
            _ => """
                SELECT c.OWNER,c.TABLE_NAME,c.COLUMN_NAME,c.DATA_TYPE FROM ALL_TAB_COLUMNS c
                JOIN ALL_USERS u ON u.USERNAME=c.OWNER
                WHERE u.ORACLE_MAINTAINED='N' AND (:p_owner IS NULL OR c.OWNER=:p_owner)
                AND EXISTS (SELECT 1 FROM ALL_OBJECTS o WHERE o.OWNER=c.OWNER AND o.OBJECT_NAME=c.TABLE_NAME AND o.OBJECT_TYPE IN ('TABLE','VIEW'))
                ORDER BY c.OWNER,c.TABLE_NAME,c.COLUMN_ID
                """
        };
        var owner = command.CreateParameter();
        owner.ParameterName = input.Provider == DatabaseProvider.Oracle ? "p_owner" : "@owner";
        owner.DbType = System.Data.DbType.String;
        owner.Size = 128;
        owner.Value = (object?)input.Schema ?? DBNull.Value;
        command.Parameters.Add(owner);

        var columns = new List<ScanColumn>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            if (columns.Count == MaxColumns) throw new ScopeException("SCAN_LIMIT_EXCEEDED");
            var type = reader.IsDBNull(3) ? "unknown" : reader.GetString(3);
            var canTokenize = input.Provider switch
            {
                DatabaseProvider.SqlServer => type is "varchar" or "nvarchar",
                DatabaseProvider.MariaDb => type == "varchar",
                _ => type == "VARCHAR2"
            };
            columns.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2), type, canTokenize));
        }
        return columns;
    }
}
