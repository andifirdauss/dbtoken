using TokenDB.Domain;

namespace TokenDB.Adapters.Abstractions;

public interface IReadQueryAdapter
{
    /// <summary>Membaca baris secara bertahap dari rencana internal yang sudah disetujui. Contoh: ambil hingga 100 baris dari attendance.</summary>
    IAsyncEnumerable<object?[]> ReadAsync(ReadQuery query, CancellationToken cancellationToken);
}

public sealed record ReadQuery(CatalogSource Source, CatalogTable Table, IReadOnlyList<CatalogColumn> Columns,
    IReadOnlyList<ReadFilter> Filters, int Limit)
{
    public IReadOnlyDictionary<string, DatabaseColumn> Metadata { get; init; } = new Dictionary<string, DatabaseColumn>();
}
public sealed record ReadFilter(CatalogColumn Column, string Value);
