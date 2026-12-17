#if (sample)
using App.Template.Business.Orders;
#endif
using App.Template.Data;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace App.Template.Business;

public static class DependencyInjection
{
    public static IServiceCollection AddBusiness(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddData(configuration);
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);
#if (sample)
        services.AddScoped<OrderService>();
#endif
        return services;
    }
}
