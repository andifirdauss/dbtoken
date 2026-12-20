using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using TokenDB.Domain;

namespace TokenDB.Host;

internal static partial class SetupDashboard
{
    private static readonly SemaphoreSlim ScanGate = new(1);
    private static readonly JsonSerializerOptions ScanJson = new(JsonSerializerOptions.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
        Converters = { new JsonStringEnumConverter<DatabaseProvider>(allowIntegerValues: false) }
    };
    private static readonly Regex Identifier = new(@"\A[A-Za-z_][A-Za-z0-9_]{0,127}\z", RegexOptions.NonBacktracking);
    private static readonly Regex Secret = new(@"\ATOKENDB_DB_[A-Z0-9_]{1,64}\z", RegexOptions.NonBacktracking);
    private static readonly Regex Model = new(@"\A[A-Za-z0-9][A-Za-z0-9_.:/-]{0,127}\z", RegexOptions.NonBacktracking);

    /// <summary>Memindai metadata dan menghasilkan draf tanpa mengaktifkannya. Contoh: scan tanpa AI memberi REDACT pada semua kolom yang didukung.</summary>
    private static async Task<IResult> ScanAsync(HttpRequest request, ISchemaInventory inventory, IAiMaskingAdvisor advisor, CancellationToken cancellationToken)
    {
        if (!request.HasJsonContentType()) return Results.StatusCode(415);
        ScanInput? input;
        try { input = JsonSerializer.Deserialize<ScanInput>(await ReadBodyAsync(request, cancellationToken), ScanJson); }
        catch (BadHttpRequestException error) { return Results.StatusCode(error.StatusCode); }
        catch (JsonException) { return Results.BadRequest(new { code = "INVALID_SCAN_INPUT" }); }
        if (input is null || (input.InventoryOnly && input.AiProvider is not null) ||
            (input.AiUrl is not null && (input.AiProvider != "9router" || input.AiUrl.Length is < 1 or > 512)) ||
            !Enum.IsDefined(input.Provider) || input.Source is not { } sourceId || !Identifier.IsMatch(sourceId) ||
            input.SecretReference is not { } secretReference || !Secret.IsMatch(secretReference) || (input.Schema is not null && !Identifier.IsMatch(input.Schema)) ||
            (input.AiProvider is not null && (!input.AllowMetadataSharing || input.AiProvider is not ("openai" or "claude" or "google" or "9router") ||
                !Model.IsMatch(input.Model ?? "") || (input.AiProvider == "google" && input.Model!.Contains('/')))))
            return Results.BadRequest(new { code = "INVALID_SCAN_INPUT" });
        if (!await ScanGate.WaitAsync(0, cancellationToken)) return Results.Conflict(new { code = "SCAN_BUSY" });

        var advising = false;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromMinutes(3));
        try
        {
            var all = await inventory.ScanAsync(input, deadline.Token);
            if (input.InventoryOnly) return Results.Json(new { inventory = all });
            var columns = all.Where(c => Identifier.IsMatch(c.Schema) && Identifier.IsMatch(c.Table) && Identifier.IsMatch(c.Column)).ToArray();
            advising = input.AiProvider is not null && columns.Length != 0;
            var actions = advising ? await advisor.SuggestAsync(input, columns, deadline.Token) :
                Enumerable.Repeat(ColumnAction.Redact, columns.Length).ToArray();
            var tables = DraftTables(columns, actions);
            return Results.Json(new { source = new CatalogSource(sourceId, input.Provider, secretReference, tables),
                scanned = all.Count, unsupported = all.Count - columns.Length,
                denied = actions.Count(action => action == ColumnAction.Deny) }, ScanResponseJson);
        }
        catch (ScopeException error) { return Results.BadRequest(new { code = error.Message }); }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        { return Results.Json(new { code = "SCAN_TIMEOUT" }, statusCode: 504); }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        { return Results.BadRequest(new { code = advising ? "AI_REQUEST_FAILED" : "METADATA_UNAVAILABLE" }); }
        finally { ScanGate.Release(); }
    }

    private static readonly JsonSerializerOptions ScanResponseJson = new(JsonSerializerOptions.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
}
