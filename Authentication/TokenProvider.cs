using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Identity.Client;

namespace Mondadori.BrandLife.PRJ.BMonitor.Authentication
{
    public interface ITokenProvider
    {
        Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default);
    }

    public class TokenProvider : ITokenProvider
    {
        private readonly IConfidentialClientApplication _confidentialClient;
        private readonly string[] _scopes;
        private readonly IMemoryCache _cache;
        private const string CacheKey = "BMonitorAccessToken";

        public TokenProvider(IConfiguration configuration, IMemoryCache cache)
        {
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));

            var tenantId = configuration["AzureAd:TenantId"];
            var clientId = configuration["AzureAd:ClientId"];
            var clientSecret = configuration["AzureAd:ClientSecret"];
            var scope = configuration["AzureAd:Scope"]; // e.g. "api://{app-id}/.default"

            if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret) ||
                string.IsNullOrWhiteSpace(tenantId) || string.IsNullOrWhiteSpace(scope))
            {
                throw new ArgumentException("Missing AzureAd configuration (TenantId, ClientId, ClientSecret, Scope).");
            }

            _confidentialClient = ConfidentialClientApplicationBuilder
                .Create(clientId)
                .WithClientSecret(clientSecret)
                .WithAuthority(AzureCloudInstance.AzurePublic, tenantId)
                .Build();

            _scopes = new[] { scope };
        }

        public async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default)
        {
            if (_cache.TryGetValue<string>(CacheKey, out var cachedToken))
            {
                return cachedToken;
            }

            var result = await _confidentialClient
                .AcquireTokenForClient(_scopes)
                .ExecuteAsync(cancellationToken)
                .ConfigureAwait(false);

            // Cache token slightly before expiry
            var ttl = result.ExpiresOn - DateTimeOffset.UtcNow - TimeSpan.FromMinutes(1);
            if (ttl > TimeSpan.Zero)
            {
                _cache.Set(CacheKey, result.AccessToken, ttl);
            }

            return result.AccessToken;
        }
    }
}