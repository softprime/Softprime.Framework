using System;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Softprime.Framework.Multitenancy
{
    /// <summary>
    /// Extensões de registro de serviços multitenancy em <see cref="IServiceCollection"/>.
    /// </summary>
    public static class MultitenancyServiceCollectionExtensions
    {
        /// <summary>
        /// Registra os serviços de resolução e acesso ao tenant atual utilizando o resolvedor especificado.
        /// </summary>
        /// <typeparam name="TResolver">Tipo do resolvedor de tenant.</typeparam>
        /// <param name="services">Coleção de serviços.</param>
        /// <returns>A própria coleção de serviços.</returns>
        public static IServiceCollection AddMultitenancy<TResolver>(this IServiceCollection services)
            where TResolver : class, ITenantResolver
        {
            ArgumentNullException.ThrowIfNull(services);

            services.AddScoped<ITenantResolver, TResolver>();
            services.TryAddSingleton<IHttpContextAccessor, HttpContextAccessor>();
            services.AddScoped(prov => prov.GetService<IHttpContextAccessor>()?.HttpContext?.GetTenantContext()!);
            services.AddScoped(prov => prov.GetService<TenantContext>()?.Tenant!);
            services.AddScoped<ITenant<IAppTenant>>(prov => new TenantWrapper<IAppTenant>(prov.GetService<IAppTenant>()));

            if (typeof(MemoryCacheTenantResolver).IsAssignableFrom(typeof(TResolver)))
            {
                services.AddMemoryCache();
            }

            return services;
        }

        /// <summary>
        /// Registra os serviços de multitenancy e expõe o tenant tipado <typeparamref name="TTenant"/> e <see cref="ITenant{TTenant}"/>.
        /// </summary>
        /// <typeparam name="TTenant">Tipo concreto ou de contrato do tenant.</typeparam>
        /// <typeparam name="TResolver">Tipo do resolvedor de tenant.</typeparam>
        /// <param name="services">Coleção de serviços.</param>
        /// <returns>A própria coleção de serviços.</returns>
        public static IServiceCollection AddMultitenancy<TTenant, TResolver>(this IServiceCollection services)
            where TTenant : class, IAppTenant
            where TResolver : class, ITenantResolver
        {
            services.AddMultitenancy<TResolver>();

            if (typeof(TTenant) != typeof(IAppTenant))
            {
                services.AddScoped(prov => (prov.GetService<TenantContext>()?.Tenant as TTenant)!);
                services.AddScoped<ITenant<TTenant>>(prov => new TenantWrapper<TTenant>(prov.GetService<TTenant>()));
            }

            return services;
        }
    }
}
