using System.Text.RegularExpressions;
using StackExchange.Redis;
using TokenDB.Domain;
using TokenDB.Tokenization;

namespace TokenDB.Infrastructure;

public sealed record RedisStoreOptions(string Namespace);

public sealed partial class RedisTokenStore : IAnalysisScopeService, ITokenizationService
{
    private readonly IDatabase _redis;
    private readonly ApprovedCatalog _catalog;
    private readonly TokenStoreLimits _limits;
    private readonly string _prefix;
    private readonly string _script;
    private readonly long _scopeBudget;

    /// <summary>Menyiapkan namespace dan batas Redis. Contoh: dua host dengan namespace demo berbagi pemetaan scope.</summary>
    public RedisTokenStore(IConnectionMultiplexer connection, ApprovedCatalog catalog, TokenStoreLimits limits, RedisStoreOptions options)
    {
        if (!Regex.IsMatch(options.Namespace, @"\A[a-zA-Z0-9_-]{1,64}\z") || limits.MaxScopes < 1 ||
            limits.Idle < TimeSpan.FromMilliseconds(1) || limits.Absolute < limits.Idle ||
            limits.MaxEntriesPerScope < 1 || limits.MaxValueLength < 1 || limits.BudgetBytes / limits.MaxScopes < 4096)
            throw new InvalidOperationException("INVALID_REDIS_STORE_CONFIG");
        _redis = connection.GetDatabase();
        _catalog = catalog;
        _limits = limits;
        _scopeBudget = limits.BudgetBytes / limits.MaxScopes;
        _prefix = $"tokendb:{{{options.Namespace}}}:v1:";
        using var resource = typeof(RedisTokenStore).Assembly.GetManifestResourceStream("TokenDB.RedisScopes.lua")!;
        using var text = new StreamReader(resource);
        _script = text.ReadToEnd();
    }
}
