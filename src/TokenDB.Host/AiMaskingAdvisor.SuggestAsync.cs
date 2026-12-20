using System.Text.Json;
using TokenDB.Domain;

namespace TokenDB.Host;

internal sealed partial class AiMaskingAdvisor
{
    /// <summary>Membagi metadata ke beberapa permintaan dan memeriksa jumlah serta aksi. Contoh: ALLOW dari model ditolak.</summary>
    public async Task<ColumnAction[]> SuggestAsync(ScanInput input, IReadOnlyList<ScanColumn> columns, CancellationToken cancellationToken)
    {
        var settings = Settings(input.AiProvider!, input.AiUrl);
        var result = new List<ColumnAction>(columns.Count);
        foreach (var batch in columns.Chunk(BatchSize))
        {
            var metadata = JsonSerializer.Serialize(batch, JsonSerializerOptions.Web);
            var text = await RequestAsync(settings, input.Model!, metadata, cancellationToken);
            using var doc = JsonDocument.Parse(text);
            var actions = doc.RootElement.GetProperty("actions");
            if (actions.GetArrayLength() != batch.Length) throw new ScopeException("INVALID_AI_RESPONSE");
            var i = 0;
            foreach (var item in actions.EnumerateArray())
            {
                result.Add(item.GetString() switch
                {
                    "TOKENIZE" when batch[i].CanTokenize => ColumnAction.Tokenize,
                    "TOKENIZE" or "REDACT" => ColumnAction.Redact,
                    "DENY" => ColumnAction.Deny,
                    _ => throw new ScopeException("INVALID_AI_RESPONSE")
                });
                i++;
            }
        }
        return result.ToArray();
    }
}
