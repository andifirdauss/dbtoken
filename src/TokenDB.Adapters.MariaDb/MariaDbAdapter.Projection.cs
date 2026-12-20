using TokenDB.Adapters.Abstractions;
using TokenDB.Domain;

namespace TokenDB.Adapters.MariaDb;

public sealed partial class MariaDbAdapter
{
    /// <summary>Membentuk flag dan sel yang dibatasi di server. Contoh: teks lebih dari 16.384 karakter dikirim sebagai flag 1 dan NULL.</summary>
    private static string[] Projection(CatalogColumn column, DatabaseColumn metadata)
    {
        if (column.Action == ColumnAction.Redact) return ["0", "NULL"];
        var name = Quote(column.Name);
        var condition = metadata.LogicalType switch
        {
            "string" => $"CHAR_LENGTH({name}) > 16384",
            "binary" => $"OCTET_LENGTH({name}) > 65536",
            "integer" or "number" or "date" or "datetime" or "time" => null,
            _ => throw new ScopeException("COLUMN_TYPE_UNSUPPORTED")
        };
        return condition is null ? ["0", name] :
            [$"CASE WHEN {condition} THEN 1 ELSE 0 END", $"CASE WHEN {condition} THEN NULL ELSE {name} END"];
    }
}
