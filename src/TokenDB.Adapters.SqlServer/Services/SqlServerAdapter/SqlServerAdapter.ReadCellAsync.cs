using Microsoft.Data.SqlClient;
using TokenDB.Domain;

namespace TokenDB.Adapters.SqlServer;

public sealed partial class SqlServerAdapter
{
    /// <summary>Membaca sel teks/biner hanya sampai batas tetap. Contoh: teks lebih dari 16.384 karakter ditolak sebelum dimuat seluruhnya.</summary>
    private static async Task<object?> ReadCellAsync(SqlDataReader reader, int ordinal, CancellationToken cancellationToken)
    {
        if (await reader.IsDBNullAsync(ordinal, cancellationToken)) return null;
        var type = reader.GetFieldType(ordinal);
        if (type == typeof(string))
        {
            using var text = reader.GetTextReader(ordinal);
            var chars = new char[16_385];
            var length = await text.ReadBlockAsync(chars.AsMemory(), cancellationToken);
            if (length == chars.Length) throw new ScopeException("CELL_LIMIT_EXCEEDED");
            return new string(chars, 0, length);
        }
        if (type == typeof(byte[]))
        {
            await using var stream = reader.GetStream(ordinal);
            var bytes = new byte[65_537];
            var length = await stream.ReadAtLeastAsync(bytes.AsMemory(), bytes.Length, false, cancellationToken);
            if (length == bytes.Length) throw new ScopeException("CELL_LIMIT_EXCEEDED");
            return bytes.AsSpan(0, length).ToArray();
        }
        if (type == typeof(bool) || type == typeof(byte) || type == typeof(short) || type == typeof(int) ||
            type == typeof(long) || type == typeof(decimal) || type == typeof(float) || type == typeof(double) ||
            type == typeof(DateTime) || type == typeof(DateTimeOffset) || type == typeof(TimeSpan) || type == typeof(Guid))
            return await reader.GetFieldValueAsync<object>(ordinal, cancellationToken);

        throw new ScopeException("COLUMN_TYPE_UNSUPPORTED");
    }
}
