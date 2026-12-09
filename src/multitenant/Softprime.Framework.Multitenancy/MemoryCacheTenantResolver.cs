using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Primitives;

namespace Softprime.Framework.Multitenancy
{
    /// <summary>
    /// Classe base para resolução de tenants com cache em memória (<see cref="IMemoryCache"/>).
    /// </summary>
    /// <remarks>
    /// A consulta ao cache utiliza a chave retornada por <see cref="GetContextIdentifier(HttpContext)"/>,
    /// enquanto o armazenamento do contexto resolvido utiliza a chave retornada por
    /// <see cref="GetTenantIdentifier(TenantContext)"/>. Quando ambas retornam o mesmo identificador
    /// canônico, o cache evita novas resoluções; caso divirjam (por exemplo, alias de requisição versus
    /// chave canônica do tenant), a entrada permanece indexada apenas pela chave de
    /// <see cref="GetTenantIdentifier(TenantContext)"/>.
    /// </remarks>
    public abstract class MemoryCacheTenantResolver : ITenantResolver
    {
        protected readonly IMemoryCache Cache;
        protected readonly MemoryCacheTenantResolverOptions Options;

        public MemoryCacheTenantResolver(IMemoryCache cache)
            : this(cache, new MemoryCacheTenantResolverOptions())
        {
        }

        public MemoryCacheTenantResolver(IMemoryCache cache, MemoryCacheTenantResolverOptions options)
        {
            ArgumentNullException.ThrowIfNull(cache);
            ArgumentNullException.ThrowIfNull(options);

            Cache = cache;
            Options = options;
        }

        protected virtual MemoryCacheEntryOptions CreateCacheEntryOptions()
        {
            return new MemoryCacheEntryOptions().SetSlidingExpiration(new TimeSpan(1, 0, 0));
        }

        protected virtual void DisposeTenantContext(object cacheKey, TenantContext? tenantContext)
        {
            tenantContext?.Dispose();
        }

        /// <summary>
        /// Extrai do <see cref="HttpContext"/> a chave de consulta utilizada para buscar o
        /// <see cref="TenantContext"/> no <see cref="IMemoryCache"/>.
        /// </summary>
        /// <param name="context">Contexto HTTP da requisição atual.</param>
        /// <returns>
        /// Identificador de consulta no cache ou <see langword="null"/> quando não for possível
        /// identificar o contexto na requisição.
        /// </returns>
        protected abstract string? GetContextIdentifier(HttpContext context);

        /// <summary>
        /// Obtém a chave de armazenamento sob a qual o <see cref="TenantContext"/> resolvido será
        /// gravado no <see cref="IMemoryCache"/> (distinta da chave de consulta de
        /// <see cref="GetContextIdentifier(HttpContext)"/> caso seja usado um identificador canônico).
        /// </summary>
        /// <param name="context">Contexto do tenant recém-resolvido.</param>
        /// <returns>
        /// Identificador de armazenamento no cache; se nulo ou em branco, o contexto não é armazenado em cache.
        /// </returns>
        protected abstract string? GetTenantIdentifier(TenantContext context);

        /// <summary>
        /// Resolve o <see cref="TenantContext"/> quando não há ocorrência válida no cache para a chave
        /// obtida por <see cref="GetContextIdentifier(HttpContext)"/>.
        /// </summary>
        /// <param name="context">Contexto HTTP da requisição atual.</param>
        /// <returns>O <see cref="TenantContext"/> resolvido ou <see langword="null"/> se não encontrado.</returns>
        protected abstract Task<TenantContext?> ResolveAsync(HttpContext context);

        async Task<TenantContext?> ITenantResolver.ResolveAsync(HttpContext context)
        {
            ArgumentNullException.ThrowIfNull(context);

            var cacheKey = GetContextIdentifier(context);

            if (cacheKey == null)
            {
                return null;
            }

            var tenantContext = Cache.Get(cacheKey) as TenantContext;

            if (tenantContext == null)
            {
                tenantContext = await ResolveAsync(context);

                if (tenantContext != null)
                {
                    var tenantIdentifier = GetTenantIdentifier(tenantContext);

                    if (!string.IsNullOrWhiteSpace(tenantIdentifier))
                    {
                        var cacheEntryOptions = GetCacheEntryOptions();

                        Cache.Set(tenantIdentifier, tenantContext, cacheEntryOptions);
                    }
                }
            }

            return tenantContext;
        }

        private MemoryCacheEntryOptions GetCacheEntryOptions()
        {
            var cacheEntryOptions = CreateCacheEntryOptions();

            if (Options.EvictAllEntriesOnExpiry)
            {
                var tokenSource = new CancellationTokenSource();

                cacheEntryOptions
                    .RegisterPostEvictionCallback(
                        (key, value, reason, state) =>
                        {
                            tokenSource.Cancel();
                        })
                    .AddExpirationToken(new CancellationChangeToken(tokenSource.Token));
            }

            if (Options.DisposeOnEviction)
            {
                cacheEntryOptions
                    .RegisterPostEvictionCallback(
                        (key, value, reason, state) =>
                        {
                            DisposeTenantContext(key, value as TenantContext);
                        });
            }

            return cacheEntryOptions;
        }
    }
}
