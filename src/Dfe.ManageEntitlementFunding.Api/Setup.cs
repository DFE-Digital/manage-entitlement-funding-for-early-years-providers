using Dfe.ManageEntitlementFunding.Api.Children;
using Dfe.ManageEntitlementFunding.Api.Providers.GetMyProviders;
using Dfe.ManageEntitlementFunding.Api.Providers.GetProvider;

namespace Dfe.ManageEntitlementFunding.Api;

internal static class Setup
{
    public static IServiceCollection SetUpApplication(this IServiceCollection services)
    {
        services.AddScoped<IGetMyProvidersQueryHandler, GetMyProvidersQueryHandler>();
        services.AddScoped<IGetProviderQueryHandler, GetProviderQueryHandler>();

        services.AddScoped<IGetChildrenQueryHandler, GetChildrenQueryHandler>();
        services.AddScoped<ICreateChildCommandHandler, CreateChildCommandHandler>();
        services.AddScoped<IDeleteChildrenCommandHandler, DeleteChildrenCommandHandler>();

        return services;
    }
}
