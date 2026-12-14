using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Softprime.Framework.Multitenancy.Internal
{
    public class TenantPipelineMiddleware<TTenant> where TTenant : IAppTenant
    {
        private readonly RequestDelegate _next;
        private readonly IApplicationBuilder _rootApp;
        private readonly Action<TenantPipelineBuilderContext<TTenant>, IApplicationBuilder> _configuration;

        private readonly ConcurrentDictionary<TTenant, Lazy<RequestDelegate>> _pipelines
            = new ConcurrentDictionary<TTenant, Lazy<RequestDelegate>>();

        public TenantPipelineMiddleware(
            RequestDelegate next,
            IApplicationBuilder rootApp,
            Action<TenantPipelineBuilderContext<TTenant>, IApplicationBuilder> configuration)
        {
            ArgumentNullException.ThrowIfNull(next);
            ArgumentNullException.ThrowIfNull(rootApp);
            ArgumentNullException.ThrowIfNull(configuration);

            _next = next;
            _rootApp = rootApp;
            _configuration = configuration;
        }

        public async Task Invoke(HttpContext context)
        {
            ArgumentNullException.ThrowIfNull(context);

            var tenantContext = context.GetTenantContext();

            if (tenantContext?.Tenant is TTenant tenant)
            {
                var tenantPipeline = _pipelines.GetOrAdd(
                    tenant,
                    static (resolvedTenant, state) => new Lazy<RequestDelegate>(
                        () => state.Middleware.BuildTenantPipeline(state.TenantContext, resolvedTenant)),
                    (Middleware: this, TenantContext: tenantContext));

                await tenantPipeline.Value(context);
            }
        }

        private RequestDelegate BuildTenantPipeline(TenantContext tenantContext, TTenant tenant)
        {
            var branchBuilder = _rootApp.New();
            branchBuilder.Properties.Remove("__GlobalEndpointRouteBuilder");
            branchBuilder.Properties.Remove("__EndpointRouteBuilder");

            var builderContext = new TenantPipelineBuilderContext<TTenant>
            {
                TenantContext = tenantContext,
                Tenant = tenant
            };

            _configuration(builderContext, branchBuilder);

            // register root pipeline at the end of the tenant branch
            branchBuilder.Run(_next);

            return branchBuilder.Build();
        }
    }
}
