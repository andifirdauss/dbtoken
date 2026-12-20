using TokenDB.Domain;

namespace TokenDB.Infrastructure;

public sealed partial class RedisTokenStore
{
    /// <summary>Membuat ID server dan mencadangkan kapasitas bersama. Contoh: setelah batas scope tercapai, pembuatan ditolak.</summary>
    public Guid Create(AnalysisAccess access)
    {
        var id = Guid.NewGuid();
        Execute("create", new(id, access));
        return id;
    }
}
