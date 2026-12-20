using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;
using TokenDB.Infrastructure;
using TokenDB.Tokenization;

namespace TokenDB.Host;

internal static partial class TokenStoreRegistration
{
    /// <summary>Memilih satu penyimpanan untuk kedua kontrak. Contoh: dua host HTTPS memakai namespace Redis yang sama tanpa fallback lokal.</summary>
    internal static void Configure(IServiceCollection services, bool remote)
    {
        var endpoint = Environment.GetEnvironmentVariable("TOKENDB_REDIS");
        if (endpoint is null && !remote)
        {
            services.AddSingleton<InMemoryTokenStore>();
            services.AddSingleton<IAnalysisScopeService>(s => s.GetRequiredService<InMemoryTokenStore>());
            services.AddSingleton<ITokenizationService>(s => s.GetRequiredService<InMemoryTokenStore>());
            return;
        }

        var domain = Environment.GetEnvironmentVariable("TOKENDB_REDIS_NAMESPACE");
        if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(domain))
            throw new InvalidOperationException("INVALID_REDIS_STORE_CONFIG");
        var options = ConfigurationOptions.Parse(endpoint);
        if (remote && !options.Ssl) throw new InvalidOperationException("REDIS_TLS_REQUIRED");
        options.AbortOnConnectFail = false;
        options.BacklogPolicy = BacklogPolicy.FailFast;
        options.ConnectTimeout = 2000;
        options.SyncTimeout = 1500;
        services.AddSingleton(new RedisStoreOptions(domain));
        services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(options));
        services.AddSingleton<RedisTokenStore>();
        services.AddSingleton<IAnalysisScopeService>(s => s.GetRequiredService<RedisTokenStore>());
        services.AddSingleton<ITokenizationService>(s => s.GetRequiredService<RedisTokenStore>());
    }
}
