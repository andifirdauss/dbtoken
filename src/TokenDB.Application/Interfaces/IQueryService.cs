using TokenDB.Domain;
using System.Text.Json.Serialization;

namespace TokenDB.Application;

public interface IQueryService
{
    /// <summary>Memvalidasi, membaca, lalu melindungi baris sebelum dikirim. Contoh: nik 0012 dikirim hanya sebagai NIK_1.</summary>
    Task<QueryResult> ExecuteAsync(ScopeRequest scope, QueryInput input, CancellationToken cancellationToken);
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record QueryInput(string Source, string Table, string[] Columns, QueryFilter[]? Filters = null, int Limit = 100);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record QueryFilter(string Column, string Operator, string Value, string ValueKind);
public sealed record QueryResult(string[] Columns, IReadOnlyList<object?[]> Rows);
