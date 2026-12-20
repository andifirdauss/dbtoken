using System.Text.Json;
using Microsoft.AspNetCore.Http;
using TokenDB.Adapters.Abstractions;
using TokenDB.Domain;
using TokenDB.Infrastructure;

namespace TokenDB.Host;

internal static partial class SetupDashboard
{
    /// <summary>Menguji akses metadata memakai rahasia environment. Contoh: hr/employee lolos jika kolom nik terlihat.</summary>
    private static async Task<IResult> TestConnectionAsync(HttpRequest request, IEnumerable<IDatabaseAdapter> adapters, CancellationToken cancellationToken)
    {
        if (!request.HasJsonContentType()) return Results.StatusCode(415);
        ApprovedCatalog catalog;
        try { catalog = JsonCatalog.Parse(await ReadBodyAsync(request, cancellationToken)); }
        catch (BadHttpRequestException error) { return Results.StatusCode(error.StatusCode); }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        { return Results.BadRequest(new { code = "INVALID_CATALOG" }); }
        if (catalog.Sources.Count != 1 || catalog.Sources[0].Tables.Count != 1)
            return Results.BadRequest(new { code = "ONE_TABLE_REQUIRED" });
        var source = catalog.Sources[0];
        var table = source.Tables[0];
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(source.SecretReference)))
            return Results.BadRequest(new { code = "DATABASE_SECRET_UNAVAILABLE" });
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            var metadata = await adapters.Single(a => a.Provider == source.Provider).DescribeTableAsync(source, table, deadline.Token);
            deadline.Token.ThrowIfCancellationRequested();
            var missing = table.Columns.Where(c => c.Action != ColumnAction.Deny && !metadata.ContainsKey(c.Name)).Select(c => c.Name).ToArray();
            return missing.Length == 0 ? Results.Json(new { connected = true, columns = metadata }) :
                Results.BadRequest(new { code = "METADATA_UNAVAILABLE", missing });
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        { return Results.BadRequest(new { code = "METADATA_UNAVAILABLE" }); }
    }
}
