namespace TokenDB.Application;

public enum QueryOutcome { Rejected, Succeeded, Cancelled }

public sealed record QueryAuditEvent(Guid RequestId, QueryOutcome Outcome, int PolicyVersion, int RowCount, long DurationMs);

public interface IQueryAuditSink
{
    /// <summary>Mencatat metadata yang tidak memuat input atau baris. Contoh: query sukses dengan 2 baris hanya mencatat jumlahnya.</summary>
    void Record(QueryAuditEvent entry);
}
