namespace Softprime.Framework.Multitenancy
{
    public class TenantPipelineBuilderContext<TTenant> where TTenant : IAppTenant
    {
        public TenantContext TenantContext { get; set; } = default!;
        public TTenant Tenant { get; set; } = default!;
    }
}
