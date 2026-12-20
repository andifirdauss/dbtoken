using TokenDB.Adapters.Abstractions;
using TokenDB.Domain;

namespace TokenDB.Adapters.Oracle;

public sealed partial class OracleAdapter
{
    /// <summary>Memproyeksikan flag ukuran dan nilai Oracle. Contoh: CLOB besar menghasilkan flag 1 tanpa mengirim isi CLOB.</summary>
    private static string[] Projection(CatalogColumn column, DatabaseColumn metadata)
    {
        if (column.Action == ColumnAction.Redact) return ["0", "NULL"];
        var name = Quote(column.Name);
        var condition = metadata.LogicalType switch
        {
            "string" => $"LENGTH({name}) > 16384",
            "binary" => $"LENGTH({name}) > 65536",
            "number" or "datetime" => null,
            _ => throw new ScopeException("COLUMN_TYPE_UNSUPPORTED")
        };
        return condition is null ? ["0", name] :
            [$"CASE WHEN {condition} THEN 1 ELSE 0 END", $"CASE WHEN {condition} THEN NULL ELSE {name} END"];
    }
}
