using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Softprime.Framework.DAL;
using Softprime.Framework.DAL.Repository;

namespace Softprime.Framework.EFCore
{
    /// <summary>
    /// Métodos de extensão para registrar o contexto, unidade de trabalho e repositórios do Softprime.Framework.EFCore10.
    /// </summary>
    public static class ServiceCollectionExtensions
    {
        /// <summary>
        /// Registra o <typeparamref name="TContext"/>, <see cref="IUnitOfWork"/>, <see cref="EFUnitOfWork{TContext}"/>
        /// e <see cref="IRepository{T}"/> no contêiner de injeção de dependências.
        /// </summary>
        /// <typeparam name="TContext">Tipo do contexto do Entity Framework Core.</typeparam>
        /// <param name="services">Coleção de serviços.</param>
        /// <param name="optionsAction">Ação de configuração do <see cref="DbContextOptionsBuilder"/>.</param>
        /// <returns>A própria coleção de serviços para encadeamento.</returns>
        public static IServiceCollection AddSoftprimeEFCore<TContext>(
            this IServiceCollection services,
            Action<DbContextOptionsBuilder> optionsAction)
            where TContext : DbContext =>
            AddSoftprimeEFCore<TContext>(services, optionsAction, enableDomainLifecycleHooks: false);

        /// <summary>
        /// Registra o <typeparamref name="TContext"/>, <see cref="IUnitOfWork"/>, <see cref="EFUnitOfWork{TContext}"/>,
        /// <see cref="IRepository{T}"/> e, opcionalmente, o <see cref="DomainEntitySaveChangesInterceptor"/>.
        /// </summary>
        /// <typeparam name="TContext">Tipo do contexto do Entity Framework Core.</typeparam>
        /// <param name="services">Coleção de serviços.</param>
        /// <param name="optionsAction">Ação de configuração do <see cref="DbContextOptionsBuilder"/>.</param>
        /// <param name="enableDomainLifecycleHooks">
        /// Quando <see langword="true"/>, registra o <see cref="DomainEntitySaveChangesInterceptor"/> para disparar
        /// <c>BeforeSave</c> e <c>AfterSave</c> em entidades de domínio.
        /// </param>
        /// <returns>A própria coleção de serviços para encadeamento.</returns>
        public static IServiceCollection AddSoftprimeEFCore<TContext>(
            this IServiceCollection services,
            Action<DbContextOptionsBuilder> optionsAction,
            bool enableDomainLifecycleHooks)
            where TContext : DbContext
        {
            ArgumentNullException.ThrowIfNull(services);
            ArgumentNullException.ThrowIfNull(optionsAction);

            if (enableDomainLifecycleHooks)
            {
                services.TryAddSingleton<DomainEntitySaveChangesInterceptor>();
                services.AddDbContext<TContext>((serviceProvider, options) =>
                {
                    optionsAction(options);
                    options.AddInterceptors(serviceProvider.GetRequiredService<DomainEntitySaveChangesInterceptor>());
                });
            }
            else
            {
                services.AddDbContext<TContext>(optionsAction);
            }

            services.TryAddScoped<DbContext>(serviceProvider => serviceProvider.GetRequiredService<TContext>());
            services.TryAddScoped<EFUnitOfWork<TContext>>();
            services.TryAddScoped<IUnitOfWork>(serviceProvider => serviceProvider.GetRequiredService<EFUnitOfWork<TContext>>());
            services.TryAddScoped(typeof(IRepository<>), typeof(EFRepository<>));

            return services;
        }
    }
}
