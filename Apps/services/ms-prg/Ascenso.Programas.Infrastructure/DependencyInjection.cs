using Ascenso.Contratos.Auditoria;
using Ascenso.Programas.Application.Auditoria.Abstracciones;
using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Donantes.Abstracciones;
using Ascenso.Programas.Application.Programas.Abstracciones;
using Ascenso.Programas.Application.Programas.EventosIntegracion;
using Ascenso.Programas.Application.Universidades.Abstracciones;
using Ascenso.Programas.Domain.Excepciones;
using Ascenso.Programas.Domain.Interfaces;
using Ascenso.Programas.Infrastructure.Adapters.Consultas;
using Ascenso.Programas.Infrastructure.Adapters.Integraciones;
using Ascenso.Programas.Infrastructure.Adapters.Mensajeria;
using Ascenso.Programas.Infrastructure.Adapters.Seguridad;
using Ascenso.Programas.Infrastructure.Adapters.Trabajos;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Repositorios;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Ascenso.Programas.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AgregarCifradoCuentasProgramas(
        this IServiceCollection services,
        IConfiguration? configuration = null,
        bool permitirClaveEfimeraSiFalta = false)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<ICifradorCuentaInstitucional>(_ =>
        {
            try
            {
                return CifradorCuentaInstitucionalAesGcm.CrearDesdeConfiguracion(
                    configuration, permitirClaveEfimeraSiFalta);
            }
            catch (Exception error) when (error is FormatException or ArgumentException or InvalidOperationException)
            {
                // Las altas sin cuenta pueden continuar. Nunca persistir una cuenta sin proteger.
                return new CifradoNoDisponible();
            }
        });

        return services;
    }

    private sealed class CifradoNoDisponible : ICifradorCuentaInstitucional
    {
        public string CifrarSiEsNecesario(string numeroCuenta)
            => throw new CifradoInstitucionalNoDisponibleException();
    }

    public static IServiceCollection AgregarInfraestructuraProgramas(
        this IServiceCollection services,
        string cadenaConexion,
        IConfiguration? configuration = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        if (string.IsNullOrWhiteSpace(cadenaConexion))
        {
            throw new ArgumentException("La cadena de conexión 'Programas' es obligatoria.", nameof(cadenaConexion));
        }

        services.AddDbContext<ProgramasDbContext>(opciones =>
            opciones.UseNpgsql(
                cadenaConexion,
                npgsql => npgsql.MigrationsHistoryTable(
                    "__ef_migrations_history",
                    ProgramasDbContext.Esquema)));

        services.AddScoped<IUnitOfWork>(proveedor => proveedor.GetRequiredService<ProgramasDbContext>());
        services.AddScoped<IConvocatoriaTransactionExecutor, ConvocatoriaTransactionExecutor>();
        services.AddScoped<IDonanteRepository, DonanteRepository>();
        services.AddScoped<IUniversidadAliadaRepository, UniversidadAliadaRepository>();
        services.AddScoped<IProgramaBecaRepository, ProgramaBecaRepository>();
        services.AddScoped<IConvocatoriaRepository, ConvocatoriaRepository>();
        services.AddScoped<ICatalogoConvocatoriaReader, CatalogoConvocatoriaReader>();
        services.AddScoped<IProgramaInternoReader, ProgramaInternoReader>();
        services.AddScoped<IUniversidadInternaReader, UniversidadInternaReader>();
        services.AddScoped<IIdempotenciaOperacionStore, IdempotenciaOperacionStore>();
        services.AddScoped<CerrarConvocatoriasVencidasJob>();
        services.AddScoped<ExpirarReservasPendientesJob>();
        services.AddScoped<IIntegrationEventPublisher, MassTransitIntegrationEventPublisher>();
        services.AddSingleton<IAuditoriaIntegracionLogger, AuditoriaIntegracionLogger>();
        services.AgregarCifradoCuentasProgramas(configuration, permitirClaveEfimeraSiFalta: true);

        if (configuration is not null)
        {
            services.Configure<PeriodoAcademicoOptions>(
                configuration.GetSection(PeriodoAcademicoOptions.Seccion));
        }
        else
        {
            services.AddOptions<PeriodoAcademicoOptions>();
        }

        var periodos = services.AddHttpClient<IPeriodoAcademicoClient, PeriodoAcademicoClient>((proveedor, cliente) =>
        {
            var opciones = proveedor.GetRequiredService<IOptions<PeriodoAcademicoOptions>>().Value;
            cliente.Timeout = TimeSpan.FromSeconds(opciones.TimeoutSegundos > 0 ? opciones.TimeoutSegundos : 10);
        });

        if (configuration?.GetValue<bool>("ServiciosExternos:PeriodoAcademico:UsaServiceToken") == true)
        {
            services.AddHttpClient("KeycloakPeriodos")
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
            services.AddTransient<TokenPeriodoHandler>();
            periodos.AddHttpMessageHandler<TokenPeriodoHandler>();
        }

        var opcionesMensajeria = new OpcionesMensajeriaProgramas();
        configuration?.GetSection(OpcionesMensajeriaProgramas.Seccion).Bind(opcionesMensajeria);

        var transporte = string.IsNullOrWhiteSpace(opcionesMensajeria.Transporte)
            ? OpcionesMensajeriaProgramas.TransporteInMemory
            : opcionesMensajeria.Transporte.Trim();

        var opcionesRabbitMq = new OpcionesRabbitMqProgramas();
        configuration?.GetSection(OpcionesRabbitMqProgramas.Seccion).Bind(opcionesRabbitMq);

        if (string.Equals(transporte, OpcionesMensajeriaProgramas.TransporteRabbitMq, StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(opcionesRabbitMq.Host))
            {
                throw new InvalidOperationException(
                    "La configuración 'RabbitMq:Host' es obligatoria cuando 'Mensajeria:Transporte' es 'RabbitMq'.");
            }
        }
        else if (!string.Equals(transporte, OpcionesMensajeriaProgramas.TransporteInMemory, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"El transporte de mensajería '{transporte}' no es válido. Valores permitidos: 'RabbitMq' o 'InMemory'.");
        }

        services.AddMassTransit(bus =>
        {
            bus.AddEntityFrameworkOutbox<ProgramasDbContext>(outbox =>
            {
                outbox.UsePostgres();
                outbox.UseBusOutbox();
            });

            if (string.Equals(transporte, OpcionesMensajeriaProgramas.TransporteRabbitMq, StringComparison.OrdinalIgnoreCase))
            {
                bus.UsingRabbitMq((contexto, configuracion) =>
                {
                    var virtualHost = string.IsNullOrWhiteSpace(opcionesRabbitMq.VirtualHost)
                        ? "/"
                        : opcionesRabbitMq.VirtualHost.Trim();

                    configuracion.Host(
                        opcionesRabbitMq.Host.Trim(),
                        opcionesRabbitMq.Port > 0 ? opcionesRabbitMq.Port : (ushort)5672,
                        virtualHost,
                        host =>
                        {
                            if (!string.IsNullOrWhiteSpace(opcionesRabbitMq.Username))
                            {
                                host.Username(opcionesRabbitMq.Username);
                                host.Password(opcionesRabbitMq.Password);
                            }
                        });

                    configuracion.Message<EventoIntegracion<HechoReportable>>(
                        m => m.SetEntityName("Ascenso.Auditoria:HechoReportable"));
                    configuracion.Message<EventoIntegracion<MovimientoFinancieroPrograma>>(
                        m => m.SetEntityName("Ascenso.Programas:MovimientoFinancieroPrograma"));
                    configuracion.Message<PresupuestoProgramaConfirmado>(
                        m => m.SetEntityName("Ascenso.Programas:PresupuestoProgramaConfirmado"));

                    configuracion.ConfigureEndpoints(contexto);
                });
            }
            else
            {
                bus.UsingInMemory((contexto, configuracion) =>
                {
                    configuracion.Message<EventoIntegracion<HechoReportable>>(
                        m => m.SetEntityName("Ascenso.Auditoria:HechoReportable"));
                    configuracion.Message<EventoIntegracion<MovimientoFinancieroPrograma>>(
                        m => m.SetEntityName("Ascenso.Programas:MovimientoFinancieroPrograma"));
                    configuracion.Message<PresupuestoProgramaConfirmado>(
                        m => m.SetEntityName("Ascenso.Programas:PresupuestoProgramaConfirmado"));

                    configuracion.ConfigureEndpoints(contexto);
                });
            }
        });

        return services;
    }
}

