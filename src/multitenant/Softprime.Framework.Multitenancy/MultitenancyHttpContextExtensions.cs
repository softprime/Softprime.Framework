using System;
using Microsoft.AspNetCore.Http;

namespace Softprime.Framework.Multitenancy
{
    /// <summary>
    /// Multitenant extensions for <see cref="HttpContext"/>.
    /// </summary>
    public static class MultitenancyHttpContextExtensions
    {
        private const string TenantContextKey = "softprime.TenantContext";

        public static void SetTenantContext(this HttpContext context, TenantContext tenantContext)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(tenantContext);

            context.Items[TenantContextKey] = tenantContext;
        }

        public static TenantContext? GetTenantContext(this HttpContext context)
        {
            ArgumentNullException.ThrowIfNull(context);

            if (context.Items.TryGetValue(TenantContextKey, out var tenantContext))
            {
                return tenantContext as TenantContext;
            }

            return null;
        }

        public static TTenant? GetTenant<TTenant>(this HttpContext context) where TTenant : IAppTenant
        {
            ArgumentNullException.ThrowIfNull(context);

            var tenantContext = GetTenantContext(context);
            return tenantContext != null && tenantContext.Tenant is TTenant tenant
                ? tenant
                : default;
        }
    }
}
