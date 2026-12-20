using TokenDB.Domain;

namespace TokenDB.Infrastructure;

public sealed partial class RedisTokenStore
{
    /// <summary>Mencari grup kolom yang disetujui pada sumber yang diizinkan. Contoh: hr/attendance/employee_nik memakai hr/NIK.</summary>
    private string GetGroup(ScopeRequest request, string source, string table, string column)
    {
        if (request.Access.Sources?.Contains(source, StringComparer.Ordinal) != true)
            throw new ScopeException("TOKEN_COLUMN_FORBIDDEN");
        var rule = _catalog.Sources.FirstOrDefault(s => s.Id == source)?.Tables.FirstOrDefault(t => t.Id == table)?
            .Columns.FirstOrDefault(c => c.Name == column);
        return rule is { Action: ColumnAction.Tokenize, Group: { } group } ? group : throw new ScopeException("TOKEN_COLUMN_FORBIDDEN");
    }
}
