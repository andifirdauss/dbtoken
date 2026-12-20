using System.Text.Json;
using Microsoft.AspNetCore.Http;
using TokenDB.Infrastructure;

namespace TokenDB.Host;

internal static partial class SetupDashboard
{
    /// <summary>Memvalidasi lalu mengganti profil secara atomik. Contoh: aturan hr/employee tersimpan tanpa connection string.</summary>
    private static async Task<IResult> SaveCatalogAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        if (!request.HasJsonContentType()) return Results.StatusCode(415);
        await SaveGate.WaitAsync(cancellationToken);
        string? staged = null;
        try
        {
            var data = await ReadBodyAsync(request, cancellationToken);
            var draft = JsonCatalog.Parse(data);
            if (ExistingCatalogPath() is { } current && draft.PolicyVersion <= JsonCatalog.Load(current).PolicyVersion)
                return Results.Conflict(new { code = "POLICY_VERSION_NOT_ADVANCED" });
            Directory.CreateDirectory(Path.GetDirectoryName(CatalogPath)!);
            staged = CatalogPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            await File.WriteAllBytesAsync(staged, data, cancellationToken);
            File.Move(staged, CatalogPath, overwrite: true);
            staged = null;
            return Results.Json(new { saved = true });
        }
        catch (BadHttpRequestException error) { return Results.StatusCode(error.StatusCode); }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        { return Results.BadRequest(new { code = "INVALID_CATALOG" }); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        { return Results.Json(new { code = "CATALOG_SAVE_FAILED" }, statusCode: 500); }
        finally
        {
            try { if (staged is not null) File.Delete(staged); }
            finally { SaveGate.Release(); }
        }
    }
}
