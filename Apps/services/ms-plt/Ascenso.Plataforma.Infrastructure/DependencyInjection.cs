using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Infrastructure.Adapters.Auditoria;
using Ascenso.Plataforma.Infrastructure.Adapters.Keycloak;
using Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria;
using Ascenso.Plataforma.Infrastructure.Adapters.Programas;
using Ascenso.Plataforma.Infrastructure.Persistence;
using Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;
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

        services.AddScoped<IPermisoRepository, PermisoRepository>();
        services.AddScoped<IRolRepository, RolRepository>();
        services.AddScoped<IUsuarioRepository, UsuarioRepository>();

        RegistrarKeycloakAdmin(services, configuration);
        RegistrarProgramasExternos(services, configuration);
        RegistrarMensajeria(services, configuration);

        services.AddScoped<IPublicadorAuditoria, PublicadorAuditoriaSinOperacion>();
        services.AddScoped<IRegistradorFalloAuditoria, RegistradorFalloAuditoriaLogger>();

        return services;
    }

    private static void RegistrarKeycloakAdmin(
        IServiceCollection services,
        IConfiguration? configuration)
    {
        var opciones = configuration is not null
            ? OpcionesKeycloakAdmin.Leer(configuration)
            : new OpcionesKeycloakAdmin();

        services.AddSingleton(opciones);

        if (opciones.Habilitado)
        {
            var urlBase = NormalizarUrlBase(opciones.UrlBase);

            services.AddHttpClient<ISincronizadorRolesKeycloak, SincronizadorRolesKeycloakHttp>(cliente =>
            {
                cliente.BaseAddress = urlBase;
                cliente.Timeout = TimeSpan.FromSeconds(opciones.TimeoutSegundos);
            });

            services.AddHttpClient<ISincronizadorUsuariosKeycloak, SincronizadorUsuariosKeycloakHttp>(cliente =>
            {
                cliente.BaseAddress = urlBase;
                cliente.Timeout = TimeSpan.FromSeconds(opciones.TimeoutSegundos);
            });
        }
        else
        {
            services.AddScoped<ISincronizadorRolesKeycloak, SincronizadorRolesKeycloakSinOperacion>();
            services.AddScoped<ISincronizadorUsuariosKeycloak, SincronizadorUsuariosKeycloakSinOperacion>();
        }
    }

    private static void RegistrarProgramasExternos(
        IServiceCollection services,
        IConfiguration? configuration)
    {
        var opciones = configuration is not null
            ? OpcionesProgramasExternos.Leer(configuration)
            : new OpcionesProgramasExternos();

        services.AddSingleton(opciones);

        if (opciones.Habilitado)
        {
            var urlBase = NormalizarUrlBase(opciones.UrlBase);

            services.AddHttpClient<IValidadorProgramasClient, ValidadorProgramasHttpClient>(cliente =>
            {
                cliente.BaseAddress = urlBase;
                cliente.Timeout = TimeSpan.FromSeconds(opciones.TimeoutSegundos);
            });
        }
        else
        {
            services.AddScoped<IValidadorProgramasClient, ValidadorProgramasSinOperacion>();
        }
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

            services.AddScoped<IPublicadorEventosPlataforma, PublicadorEventosPlataformaMassTransit>();
        }
        else
        {
            services.AddScoped<IPublicadorEventosPlataforma, PublicadorEventosPlataformaSinOperacion>();
        }
    }

    private static Uri NormalizarUrlBase(string urlBase)
    {
        var conBarra = urlBase.EndsWith('/') ? urlBase : $"{urlBase}/";
        return new Uri(conBarra, UriKind.Absolute);
    }
}
