using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Infrastructure.Adapters.Auditoria;
using Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria;
using Ascenso.Plataforma.Infrastructure.Persistence;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ascenso.Plataforma.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AgregarInfraestructuraPlataforma(
        this IServiceCollection services,
        string cadenaConexion,
        IConfiguration? configuration = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        if (string.IsNullOrWhiteSpace(cadenaConexion))
        {
            throw new ArgumentException(
                "La cadena de conexión 'Plataforma' es obligatoria.",
                nameof(cadenaConexion));
        }

        services.TryAddSingleton(TimeProvider.System);

        services.AddDbContext<PlataformaDbContext>(opciones =>
            opciones.UseNpgsql(
                cadenaConexion,
                npgsql => npgsql.MigrationsHistoryTable(
                    "__ef_migrations_history",
                    PlataformaDbContext.Esquema)));

        services.AddScoped<IUnitOfWork>(proveedor =>
            proveedor.GetRequiredService<PlataformaDbContext>());

        RegistrarMensajeria(services, configuration);

        services.AddScoped<IPublicadorAuditoria, PublicadorAuditoriaSinOperacion>();
        services.AddScoped<IRegistradorFalloAuditoria, RegistradorFalloAuditoriaLogger>();

        return services;
    }

    private static void RegistrarMensajeria(
        IServiceCollection services,
        IConfiguration? configuration)
    {
        var opciones = configuration is not null
            ? OpcionesMensajeria.Leer(configuration)
            : new OpcionesMensajeria();

        services.AddSingleton(opciones);

        if (opciones.Habilitada)
        {
            services.AddMassTransit(bus =>
            {
                bus.UsingRabbitMq((_, cfg) =>
                {
                    cfg.Host(opciones.Host, opciones.Puerto, opciones.VirtualHost, host =>
                    {
                        host.Username(opciones.Usuario);
                        host.Password(opciones.Contrasena);
                    });
                });
            });
        }
    }
}
