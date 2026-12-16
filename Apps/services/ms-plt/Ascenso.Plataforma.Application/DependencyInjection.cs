using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Plataforma.Application;

public static class DependencyInjection
{
    public static IServiceCollection AgregarAplicacionPlataforma(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        return services;
    }
}
