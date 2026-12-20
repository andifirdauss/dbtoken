namespace TokenDB.Infrastructure;

public sealed partial class EnvironmentConnectionSecrets
{
    /// <summary>Membaca connection string dari environment dan menolak nilai kosong. Contoh: TOKENDB_DB_HR yang belum disetel menghasilkan DATABASE_SECRET_UNAVAILABLE.</summary>
    public string GetConnectionString(string reference) => Environment.GetEnvironmentVariable(reference) is { Length: > 0 } value
        ? value : throw new InvalidOperationException("DATABASE_SECRET_UNAVAILABLE");
}
