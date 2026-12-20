namespace TokenDB.Adapters.SqlServer;

public sealed partial class SqlServerAdapter
{
    /// <summary>Mengubah ID tipe bawaan SQL Server ke tipe umum. Contoh: ID 231 (nvarchar) menjadi string.</summary>
    private static string GetLogicalType(byte systemTypeId) => systemTypeId switch
    {
        35 or 99 or 167 or 175 or 231 or 239 => "string",
        48 or 52 or 56 or 127 => "integer",
        59 or 60 or 62 or 106 or 108 or 122 => "number",
        104 => "boolean",
        40 => "date",
        41 => "time",
        42 or 43 or 58 or 61 => "datetime",
        36 => "uuid",
        34 or 165 or 173 or 189 => "binary",
        _ => "unsupported"
    };
}
