using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;

namespace Softprime.Framework.Multitenancy.Internal
{
    public class PrimaryHostnameRedirectMiddleware<TTenant> where TTenant : IAppTenant
    {
        private readonly Func<TTenant, string?> _primaryHostnameAccessor;
        private readonly bool _permanentRedirect;
        private readonly RequestDelegate _next;

        public PrimaryHostnameRedirectMiddleware(
            RequestDelegate next,
            Func<TTenant, string?> primaryHostnameAccessor,
            bool permanentRedirect)
        {
            ArgumentNullException.ThrowIfNull(next);
            ArgumentNullException.ThrowIfNull(primaryHostnameAccessor);

            _next = next;
            _primaryHostnameAccessor = primaryHostnameAccessor;
            _permanentRedirect = permanentRedirect;
        }

        public async Task Invoke(HttpContext context)
        {
            ArgumentNullException.ThrowIfNull(context);

            var tenantContext = context.GetTenantContext();

            if (tenantContext?.Tenant is TTenant tenant)
            {
                var primaryHostname = _primaryHostnameAccessor(tenant);

                if (!string.IsNullOrWhiteSpace(primaryHostname))
                {
                    if (!string.Equals(context.Request.Host.Value, primaryHostname, StringComparison.OrdinalIgnoreCase))
                    {
                        Redirect(context, primaryHostname);
                        return;
                    }
                }
            }

            // otherwise continue processing
            await _next(context);
        }

        private void Redirect(HttpContext context, string primaryHostname)
        {
            var builder = new UriBuilder(context.Request.GetEncodedUrl());
            builder.Host = primaryHostname;

            context.Response.Redirect(builder.Uri.AbsoluteUri, _permanentRedirect);
        }
    }
}
