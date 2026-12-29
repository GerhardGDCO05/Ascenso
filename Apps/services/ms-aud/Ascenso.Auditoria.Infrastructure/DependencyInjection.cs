using Ascenso.Auditoria.Application.Auditoria.Comandos.RegistrarDecisionAuditada;
using Ascenso.Auditoria.Application.Auditoria.Consultas.ObtenerRegistrosAuditoria;
using Ascenso.Auditoria.Application.Auditoria.Consultas.VerificarIntegridadCadena;
using Ascenso.Auditoria.Application.Auditoria.Puertos;
using Ascenso.Auditoria.Application.AuditoriaExterna.Comandos;
using Ascenso.Auditoria.Application.AuditoriaExterna.Consultas;
using Ascenso.Auditoria.Application.AuditoriaExterna.Puertos;
using Ascenso.Auditoria.Application.Consentimientos.Comandos.OtorgarConsentimiento;
using Ascenso.Auditoria.Application.Consentimientos.Comandos.RevocarConsentimiento;
using Ascenso.Auditoria.Application.Consentimientos.Consultas;
using Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHechoHistorial;
using Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHitoAcademico;
using Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHitoPausa;
using Ascenso.Auditoria.Application.Historial.Consultas.BuscarBecarios;
using Ascenso.Auditoria.Application.Historial.Consultas.ObtenerHistorialIntegral;
using Ascenso.Auditoria.Application.Historial.Consultas.ObtenerMiHistorial;
using Ascenso.Auditoria.Application.Historial.Puertos;
using Ascenso.Auditoria.Application.Indicadores.Comandos.ProyectarEventoIndicadorDireccion;
using Ascenso.Auditoria.Application.Indicadores.Consultas.ObtenerIndicadoresDireccion;
using Ascenso.Auditoria.Application.Indicadores.Puertos;
using Ascenso.Auditoria.Application.Reportes.Comandos.ExportarReporteImpacto;
using Ascenso.Auditoria.Application.Reportes.Comandos.RegistrarHechoReporte;
using Ascenso.Auditoria.Application.Reportes.Consultas.ObtenerExportacion;
using Ascenso.Auditoria.Application.Reportes.Consultas.ObtenerPanelInstitucional;
using Ascenso.Auditoria.Application.Reportes.Consultas.ObtenerReporteImpactoDonante;
using Ascenso.Auditoria.Application.Reportes.Financiero;
using Ascenso.Auditoria.Application.Reportes.Puertos;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Interfaces;
using Ascenso.Auditoria.Infrastructure.Adapters.Indicadores;
using Ascenso.Auditoria.Infrastructure.Adapters.Mensajeria;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Lecturas;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Repositorios;
using Ascenso.Auditoria.Infrastructure.Adapters.Reporteria;
using Ascenso.Contratos.Auditoria;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ascenso.Auditoria.Infrastructure;

/// <summary>
/// Registro de los adaptadores de infraestructura de MS-AUD.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AgregarPersistenciaAuditoria(
        this IServiceCollection services,
        string cadenaConexion,
        OpcionesReporteria? opcionesReporteria = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(cadenaConexion);

        services.AddDbContext<AuditoriaDbContext>(opciones => opciones.UseNpgsql(
            cadenaConexion,
            npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", AuditoriaDbContext.Esquema)));
        services.AddScoped<IRegistroAuditoriaRepository, RegistroAuditoriaRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IRegistroAuditoriaLectura, RegistroAuditoriaLectura>();
        services.AddScoped<RegistrarDecisionAuditadaCommandHandler>();
        services.AddScoped<ObtenerRegistrosAuditoriaQueryHandler>();
        services.AddScoped<VerificarIntegridadCadenaQueryHandler>();
        services.AddScoped<IEventoHistorialBecarioRepository, EventoHistorialBecarioRepository>();
        services.AddScoped<IHistorialBecarioLectura, HistorialBecarioLectura>();
        services.AddScoped<RegistrarHechoHistorialCommandHandler>();
        services.AddScoped<IContextoBecaHistorial, ContextoBecaHistorialLectura>();
        services.AddScoped<RegistrarHitoPausaCommandHandler>();
        services.AddScoped<RegistrarHitoAcademicoCommandHandler>();
        services.AddScoped<ObtenerMiHistorialQueryHandler>();
        services.AddScoped<IRegistroAccesoConsultaRepository, RegistroAccesoConsultaRepository>();
        services.AddScoped<ObtenerHistorialIntegralQueryHandler>();
        services.AddScoped<BuscarBecariosQueryHandler>();
        services.AddScoped<IRegistroFinanciero, RegistroFinanciero>();
        services.AddScoped<ReporteFinancieroHandler>();
        services.AddSingleton<IGeneradorFinanciero, GeneradorFinanciero>();
        services.AddScoped<IHechoReporteRepository, HechoReporteRepository>();
        services.AddScoped<RegistrarHechoReporteCommandHandler>();
        services.AddScoped<ObtenerPanelInstitucionalQueryHandler>();
        services.AddScoped<IConsentimientoDatosBecarioRepository, ConsentimientoDatosBecarioRepository>();
        services.AddScoped<IImpactoDonanteLectura, ImpactoDonanteLectura>();
        services.AddScoped<OtorgarConsentimientoCommandHandler>();
        services.AddScoped<RevocarConsentimientoCommandHandler>();
        services.AddScoped<ObtenerMisConsentimientosQueryHandler>();
        services.AddScoped<ObtenerReporteImpactoDonanteQueryHandler>();
        services.AddScoped<IExportacionReporteRepository, ExportacionReporteRepository>();
        services.AddSingleton<IGeneradorDocumentoImpacto, GeneradorDocumentoImpacto>();
        services.AddScoped<ExportarReporteImpactoCommandHandler>();
        services.AddScoped<ObtenerExportacionQueryHandler>();
        services.AddScoped<IPlantillaExportacionRepository, PlantillaExportacionRepository>();
        services.AddScoped<PlantillasExportacionCommandHandler>();
        services.AddScoped<PlantillasExportacionQueryHandler>();
        services.AddScoped<IExportacionAuditoriaExternaRepository, ExportacionAuditoriaExternaRepository>();
        services.AddScoped<IPaqueteAuditoriaLectura, PaqueteAuditoriaLectura>();
        services.AddSingleton<IGeneradorPaqueteAuditoria, GeneradorPaqueteAuditoria>();
        services.AddScoped<GenerarPaqueteAuditoriaCommandHandler>();
        services.AddScoped<ObtenerPaqueteAuditoriaQueryHandler>();
        services.AddScoped<IIndicadoresDireccionRepository, IndicadoresDireccionRepository>();
        services.AddScoped<IIndicadoresDireccionLectura, IndicadoresDireccionLectura>();
        services.TryAddSingleton<INotificadorIndicadoresDireccion, NotificadorIndicadoresDireccionNoOp>();
        services.AddScoped<ProyectarEventoIndicadorDireccionCommandHandler>();
        services.AddScoped<ObtenerIndicadoresDireccionQueryHandler>();
        services.AddSingleton(TimeProvider.System);
        services.AgregarReporteriaAislada(cadenaConexion, opcionesReporteria ?? new OpcionesReporteria());

        return services;
    }

    /// <summary>
    /// HU-34B: el panel se sirve desde cortes precalculados, con un pool de conexiones
    /// propio, de solo lectura y con tiempo máximo por consulta.
    /// </summary>
    private static void AgregarReporteriaAislada(
        this IServiceCollection services,
        string cadenaConexion,
        OpcionesReporteria opciones)
    {
        opciones.Validar();

        services.AddSingleton(opciones);
        services.AddSingleton(new FabricaContextoReportes(opciones.CadenaConexionLectura ?? cadenaConexion, opciones));
        services.AddSingleton<CalculoPanelInstitucional>(proveedor =>
        {
            var fabrica = proveedor.GetRequiredService<FabricaContextoReportes>();
            return async (filtro, fechaCorte, cancellationToken) =>
            {
                await using var dbContext = fabrica.Crear();
                return await new ReporteInstitucionalLectura(dbContext)
                    .ObtenerPanelAsync(filtro, fechaCorte, cancellationToken)
                    .ConfigureAwait(false);
            };
        });
        services.AddSingleton<CorteReporteInstitucional>();
        services.AddSingleton<IReporteInstitucionalLectura>(proveedor => proveedor.GetRequiredService<CorteReporteInstitucional>());

        if (opciones.ActualizacionHabilitada)
        {
            services.AddHostedService<ActualizadorCorteInstitucional>();
        }
    }

    /// <summary>
    /// Configura MassTransit sobre RabbitMQ para recibir <see cref="DecisionAuditable"/> y
    /// los hechos del historial de MS-BEC. Los mensajes inválidos no se reintentan:
    /// pasan directo a la cola de error.
    /// </summary>
    public static IServiceCollection AgregarMensajeriaAuditoria(
        this IServiceCollection services,
        OpcionesRabbitMq opciones)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(opciones);

        services.AddMassTransit(bus =>
        {
            bus.AddConsumer<DecisionAuditableConsumidor>();
            bus.AddConsumer<EventoSeguridadOtpConsumidor>();
            bus.AddConsumer<HechoHistorialBecarioConsumidor>();
            bus.AddConsumer<PausaBecaConsumidor>();
            bus.AddConsumer<SeguimientoAcademicoConsumidor>();
            bus.AddConsumer<MovimientoFinancieroConsumidor>();
            bus.AddConsumer<HechoReportableConsumidor>();
            bus.AddConsumer<IndicadoresDireccionConsumidor>();

            bus.UsingRabbitMq((contexto, transporte) =>
            {
                transporte.Host(opciones.Host, opciones.Puerto, opciones.VirtualHost, host =>
                {
                    host.Username(opciones.Usuario);
                    host.Password(opciones.Clave);
                });

                transporte.Message<EventoIntegracion<DecisionAuditable>>(
                    mensaje => mensaje.SetEntityName(NombresMensajeria.IntercambioDecisionAuditable));

                transporte.ReceiveEndpoint(NombresMensajeria.ColaSeguridadOtp, endpoint =>
                {
                    endpoint.ConfigureConsumeTopology = false;
                    endpoint.Bind(NombresMensajeria.IntercambioSeguridadOtp);
                    endpoint.UseMessageRetry(reintentos =>
                    {
                        reintentos.Ignore<DecisionAuditadaInvalidaException>();
                        reintentos.Exponential(5, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(5));
                    });
                    endpoint.ConfigureConsumer<EventoSeguridadOtpConsumidor>(contexto);
                });

                transporte.ReceiveEndpoint(NombresMensajeria.ColaRegistroAuditoria, endpoint =>
                {
                    endpoint.UseMessageRetry(reintentos =>
                    {
                        reintentos.Ignore<DecisionAuditadaInvalidaException>();
                        reintentos.Exponential(5, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(5));
                    });
                    endpoint.ConfigureConsumer<DecisionAuditableConsumidor>(contexto);
                });

                // El intercambio lo declara MS-BEC; MS-AUD solo enlaza su cola a él.
                transporte.ReceiveEndpoint(NombresMensajeria.ColaHistorialBecario, endpoint =>
                {
                    endpoint.ConfigureConsumeTopology = false;
                    endpoint.Bind(NombresMensajeria.IntercambioHechoHistorialBecario);
                    endpoint.UseMessageRetry(reintentos =>
                    {
                        reintentos.Ignore<HechoHistorialInvalidoException>();
                        reintentos.Exponential(5, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(5));
                    });
                    endpoint.ConfigureConsumer<HechoHistorialBecarioConsumidor>(contexto);
                });

                // Hitos de pausa de MS-BEC (RF-27). Si la beca aún no tiene hechos, la entrega
                // se reintenta: los eventos pueden llegar fuera de orden.
                transporte.ReceiveEndpoint(NombresMensajeria.ColaPausasBeca, endpoint =>
                {
                    endpoint.ConfigureConsumeTopology = false;
                    foreach (var intercambio in NombresMensajeria.IntercambiosPausaBeca)
                    {
                        endpoint.Bind(intercambio);
                    }

                    endpoint.UseMessageRetry(reintentos =>
                    {
                        reintentos.Ignore<HechoHistorialInvalidoException>();
                        reintentos.Exponential(8, TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(2), TimeSpan.FromSeconds(5));
                    });
                    endpoint.ConfigureConsumer<PausaBecaConsumidor>(contexto);
                });

                // Hitos de seguimiento académico de MS-BEC (reporte, evaluación y consecuencia).
                // Igual que las pausas: si la beca aún no tiene hechos, la entrega se reintenta.
                transporte.ReceiveEndpoint(NombresMensajeria.ColaSeguimientoAcademico, endpoint =>
                {
                    endpoint.ConfigureConsumeTopology = false;
                    foreach (var intercambio in NombresMensajeria.IntercambiosSeguimientoAcademico)
                    {
                        endpoint.Bind(intercambio);
                    }

                    endpoint.UseMessageRetry(reintentos =>
                    {
                        reintentos.Ignore<HechoHistorialInvalidoException>();
                        reintentos.Exponential(8, TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(2), TimeSpan.FromSeconds(5));
                    });
                    endpoint.ConfigureConsumer<SeguimientoAcademicoConsumidor>(contexto);
                });

                transporte.ReceiveEndpoint("ms-aud.movimiento-financiero-programa", endpoint =>
                {
                    endpoint.ConfigureConsumeTopology = false;
                    endpoint.Bind("Ascenso.Programas:MovimientoFinancieroPrograma");
                    endpoint.UseMessageRetry(r =>
                    {
                        r.Ignore<ArgumentException>();
                        r.Interval(3, TimeSpan.FromSeconds(1));
                    });
                    endpoint.ConfigureConsumer<MovimientoFinancieroConsumidor>(contexto);
                });

                transporte.Message<EventoIntegracion<HechoReportable>>(
                    mensaje => mensaje.SetEntityName(NombresMensajeria.IntercambioHechoReportable));

                transporte.ReceiveEndpoint(NombresMensajeria.ColaReporteInstitucional, endpoint =>
                {
                    endpoint.UseMessageRetry(reintentos =>
                    {
                        reintentos.Ignore<HechoReporteInvalidoException>();
                        reintentos.Exponential(5, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(5));
                    });
                    endpoint.ConfigureConsumer<HechoReportableConsumidor>(contexto);
                });

                // Cola dedicada de RF-40: enlaza los 5 intercambios existentes con concurrencia acotada
                // y reintentos exponenciales (incluyendo ContextoBecaNoDisponibleException).
                transporte.ReceiveEndpoint(NombresMensajeria.ColaIndicadoresDireccion, endpoint =>
                {
                    endpoint.ConfigureConsumeTopology = false;
                    endpoint.ConcurrentMessageLimit = 1;
                    foreach (var intercambio in NombresMensajeria.IntercambiosIndicadoresDireccion)
                    {
                        endpoint.Bind(intercambio);
                    }

                    endpoint.UseMessageRetry(reintentos =>
                    {
                        reintentos.Ignore<HechoReporteInvalidoException>();
                        reintentos.Ignore<HechoHistorialInvalidoException>();
                        reintentos.Ignore<IndicadorDireccionInvalidoException>();
                        reintentos.Exponential(8, TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(2), TimeSpan.FromSeconds(5));
                    });
                    endpoint.ConfigureConsumer<IndicadoresDireccionConsumidor>(contexto);
                });
            });
        });

        return services;
    }
}
