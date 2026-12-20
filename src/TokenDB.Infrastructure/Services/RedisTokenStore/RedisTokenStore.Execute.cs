using StackExchange.Redis;
using TokenDB.Domain;

namespace TokenDB.Infrastructure;

public sealed partial class RedisTokenStore
{
    /// <summary>Menjalankan satu operasi atomik dan menyaring kegagalan. Contoh: koneksi Redis putus menghasilkan TOKEN_STORE_UNAVAILABLE.</summary>
    private string? Execute(string operation, ScopeRequest request, string groupKey = "", string prefix = "", string value = "")
    {
        var (owner, grant) = AccessKeys(request.Access);
        if (request.Access.PolicyVersion != _catalog.PolicyVersion) throw new ScopeException("SCOPE_EXPIRED");
        var id = request.Id.ToString("N");
        try
        {
            RedisKey[] keys = [_prefix + "active", _prefix + "scope:" + id, _prefix + "policy"];
            RedisValue[] args = [operation, id, owner, grant, (long)_limits.Idle.TotalMilliseconds, (long)_limits.Absolute.TotalMilliseconds,
                _limits.MaxScopes, _limits.MaxEntriesPerScope, _scopeBudget, groupKey, prefix, value, 512L + 6L * value.Length,
                _catalog.PolicyVersion];
            var result = (RedisResult[])_redis.ScriptEvaluate(_script, keys, args)!;
            if ((int)result[0] != 1) throw new ScopeException((string)result[1]!);
            return result.Length > 1 ? (string?)result[1] : null;
        }
        catch (Exception error) when (error is RedisException or ObjectDisposedException)
        {
            throw new ScopeException("TOKEN_STORE_UNAVAILABLE");
        }
    }
}
