namespace TokenDB.Adapters.Oracle;

public sealed partial class OracleAdapter
{
    /// <summary>Mengubah tipe Oracle ke tipe metadata umum. Contoh: VARCHAR2 menjadi string.</summary>
    private static string LogicalType(string type) => type switch
    {
        "VARCHAR2" or "NVARCHAR2" or "CHAR" or "NCHAR" or "CLOB" or "NCLOB" => "string",
        "NUMBER" or "FLOAT" or "BINARY_FLOAT" or "BINARY_DOUBLE" => "number",
        "DATE" => "datetime",
        "RAW" or "BLOB" => "binary",
        _ when type.StartsWith("TIMESTAMP", StringComparison.Ordinal) && !type.Contains("TIME ZONE", StringComparison.Ordinal) => "datetime",
        _ => "unsupported"
    };
}
