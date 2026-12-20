using TokenDB.Domain;

namespace TokenDB.Tokenization;

public sealed partial class InMemoryTokenStore
{
    /// <summary>Memilih grup berdasarkan katalog dan izin, bukan label dari klien. Contoh: hr/attendance/employee_nik mengarah ke grup NIK pada hr.</summary>
    private (string Source, string Group) GetGroup(ScopeState state, string source, string table, string column)
    {
        if (!state.Sources.Contains(source)) throw new ScopeException("TOKEN_COLUMN_FORBIDDEN");
        var rule = _catalog.Sources.First(s => s.Id == source).Tables.FirstOrDefault(t => t.Id == table)?
            .Columns.FirstOrDefault(c => c.Name == column);
        if (rule is not { Action: ColumnAction.Tokenize, Group: { } group }) throw new ScopeException("TOKEN_COLUMN_FORBIDDEN");
        return (source, group);
    }
}
