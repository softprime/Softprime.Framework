using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace Softprime.Framework.Multitenancy.Internal
{
    public class TenantResolutionMiddleware
    {
        private readonly RequestDelegate _next;

        public TenantResolutionMiddleware(RequestDelegate next)
        {
            ArgumentNullException.ThrowIfNull(next);

            _next = next;
        }

        public async Task Invoke(HttpContext context, ITenantResolver tenantResolver)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(tenantResolver);

            var tenantContext = await tenantResolver.ResolveAsync(context);

            if (tenantContext != null)
            {
                context.SetTenantContext(tenantContext);
            }

            await _next(context);
        }
    }
}
