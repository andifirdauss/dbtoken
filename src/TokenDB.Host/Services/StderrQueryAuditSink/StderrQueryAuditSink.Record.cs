using System.Text.Json;
using TokenDB.Application;

namespace TokenDB.Host;

public sealed partial class StderrQueryAuditSink
{
    /// <summary>Menulis metadata audit sebagai satu baris ke stderr. Contoh: peristiwa untuk 2 baris tidak memuat nama kolom atau nilainya.</summary>
    public void Record(QueryAuditEvent entry) => Console.Error.WriteLine(JsonSerializer.Serialize(entry, JsonSerializerOptions.Web));
}
