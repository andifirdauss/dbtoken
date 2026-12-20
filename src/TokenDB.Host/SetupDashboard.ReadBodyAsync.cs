using Microsoft.AspNetCore.Http;

namespace TokenDB.Host;

internal static partial class SetupDashboard
{
    private const int MaxBodyBytes = 1024 * 1024;

    /// <summary>Membaca rancangan dengan batas ukuran. Contoh: payload di atas 1 MiB menghasilkan 413.</summary>
    private static async Task<byte[]> ReadBodyAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        var buffer = new byte[MaxBodyBytes + 1];
        var length = await request.Body.ReadAtLeastAsync(buffer, buffer.Length, false, cancellationToken);
        if (length == buffer.Length) throw new BadHttpRequestException("CATALOG_TOO_LARGE", 413);
        return buffer[..length];
    }
}
