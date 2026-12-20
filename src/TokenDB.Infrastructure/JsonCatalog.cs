using System.Text.Json;
using System.Text.Json.Serialization;
using TokenDB.Domain;

namespace TokenDB.Infrastructure;

public static class JsonCatalog
{
    private const int MaxBytes = 1024 * 1024;

    /// <summary>Membaca dan memvalidasi katalog JSON dengan batas ukuran. Contoh: tanpa path, hasilnya katalog kosong.</summary>
    public static ApprovedCatalog Load(string? path)
    {
        if (path is null)
            return new ApprovedCatalog([]);

        using var stream = File.OpenRead(path);
        var buffer = new byte[MaxBytes + 1];
        var length = stream.ReadAtLeast(buffer, buffer.Length, false);
        if (length > MaxBytes)
            throw new InvalidDataException("INVALID_CATALOG");

        return Parse(buffer.AsSpan(0, length));
    }

    /// <summary>Memvalidasi katalog tanpa menyimpannya. Contoh: aksi kolom tidak dikenal ditolak sebelum katalog digunakan.</summary>
    public static ApprovedCatalog Parse(ReadOnlySpan<byte> json)
    {
        if (json.Length > MaxBytes) throw new InvalidDataException("INVALID_CATALOG");
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            AllowDuplicateProperties = false,
            RespectRequiredConstructorParameters = true,
            MaxDepth = 12,
            Converters =
            {
                new JsonStringEnumConverter<DatabaseProvider>(allowIntegerValues: false),
                new JsonStringEnumConverter<ColumnAction>(allowIntegerValues: false)
            }
        };
        var config = JsonSerializer.Deserialize<CatalogFile>(json, options);
        return config is { Version: 1 } ? new ApprovedCatalog(config.Sources, config.PolicyVersion)
            : throw new InvalidDataException("INVALID_CATALOG");
    }

    private sealed record CatalogFile(int Version, IReadOnlyList<CatalogSource> Sources, int PolicyVersion = 1);
}
