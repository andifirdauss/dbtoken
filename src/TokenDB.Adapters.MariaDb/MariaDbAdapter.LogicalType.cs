namespace TokenDB.Adapters.MariaDb;

public sealed partial class MariaDbAdapter
{
    /// <summary>Mengubah tipe katalog MariaDB ke tipe umum. Contoh: varchar menjadi string.</summary>
    private static string LogicalType(string type) => type switch
    {
        "char" or "varchar" or "tinytext" or "text" or "mediumtext" or "longtext" => "string",
        "tinyint" or "smallint" or "mediumint" or "int" or "bigint" => "integer",
        "decimal" or "float" or "double" => "number",
        "date" => "date",
        "datetime" or "timestamp" => "datetime",
        "time" => "time",
        "binary" or "varbinary" or "tinyblob" or "blob" or "mediumblob" or "longblob" => "binary",
        _ => "unsupported"
    };
}
