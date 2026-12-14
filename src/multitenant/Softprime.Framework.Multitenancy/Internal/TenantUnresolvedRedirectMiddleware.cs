using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace Softprime.Framework.Multitenancy.Internal
{
    public class TenantUnresolvedRedirectMiddleware<TTenant> where TTenant : IAppTenant
    {
        private readonly string _redirectLocation;
        private readonly bool _permanentRedirect;
        private readonly RequestDelegate _next;

        public TenantUnresolvedRedirectMiddleware(
            RequestDelegate next,
            string redirectLocation,
            bool permanentRedirect)
        {
            ArgumentNullException.ThrowIfNull(next);
            ArgumentNullException.ThrowIfNull(redirectLocation);

            _next = next;
            _redirectLocation = redirectLocation;
            _permanentRedirect = permanentRedirect;
        }

        public async Task Invoke(HttpContext context)
        {
            ArgumentNullException.ThrowIfNull(context);

            var tenantContext = context.GetTenantContext();

            if (tenantContext == null)
            {
                Redirect(context, _redirectLocation);
                return;
            }

            await _next(context);
        }

        private void Redirect(HttpContext context, string redirectLocation)
        {
            context.Response.Redirect(redirectLocation, _permanentRedirect);
        }
    }
}
