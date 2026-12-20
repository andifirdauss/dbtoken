using TokenDB.Domain;

namespace TokenDB.Host;

internal static partial class SetupDashboard
{
    /// <summary>Membuat ID tabel unik dan grup terpisah per kolom. Contoh: dua tabel bernama employee mendapat ID berbeda.</summary>
    private static CatalogTable[] DraftTables(ScanColumn[] columns, ColumnAction[] actions)
    {
        var groups = columns.Select((column, index) => (column, index)).GroupBy(item => (item.column.Schema, item.column.Table));
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var tables = new List<CatalogTable>();
        var serial = 0;
        var occupied = columns.Select(c => c.Table).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var group in groups)
        {
            var rules = group.Select(item => new CatalogColumn(item.column.Column, actions[item.index],
                actions[item.index] == ColumnAction.Tokenize ? $"MASK_{item.index + 1}" : null, false)).ToArray();
            if (rules.All(rule => rule.Action == ColumnAction.Deny)) continue;
            if (rules.Length > 128 || rules.Select(rule => rule.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != rules.Length || tables.Count == 256)
                throw new ScopeException("SCAN_CATALOG_LIMIT_EXCEEDED");
            var id = group.Key.Table;
            if (!ids.Add(id))
            {
                do { id = $"scan_table_{++serial}"; } while (occupied.Contains(id) || !ids.Add(id));
            }
            tables.Add(new(id, group.Key.Schema, group.Key.Table, rules));
        }
        return tables.ToArray();
    }
}
