using TokenDB.Domain;

namespace TokenDB.Infrastructure;

public sealed partial class RedisTokenStore
{
    /// <summary>Menghapus scope dan slot bersama. Contoh: close_scope pada host A langsung menonaktifkannya pada host B.</summary>
    public void Expire(ScopeRequest request) => Execute("expire", request);
}
