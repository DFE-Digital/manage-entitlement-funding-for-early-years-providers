using Dfe.ManageEntitlementFunding.Api.Data;
using Dfe.ManageEntitlementFunding.Application.Children;
using Dfe.ManageEntitlementFunding.Application.Providers.GetMyProviders;
using Dfe.ManageEntitlementFunding.Application.Providers.GetProvider;

internal static class Setup
{
    public static IServiceCollection SetUpApplication(this IServiceCollection services)
    {
        services.AddScoped<IGetMyProvidersQueryHandler, GetMyProvidersQueryHandler>();
        services.AddScoped<IGetProviderQueryHandler, GetProviderQueryHandler>();

        services.AddScoped<IChildStore, DapperChildStore>();
        services.AddScoped<IGetChildrenQueryHandler, GetChildrenQueryHandler>();
        services.AddScoped<ICreateChildCommandHandler, CreateChildCommandHandler>();

        return services;
    }
}
