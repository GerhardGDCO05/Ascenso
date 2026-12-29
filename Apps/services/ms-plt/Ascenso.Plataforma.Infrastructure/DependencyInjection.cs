using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Application.Comunicaciones.Opciones;
using Ascenso.Plataforma.Application.Identidad.Servicios;
using Ascenso.Plataforma.Application.Mensajeria.Interfaces;
using Ascenso.Plataforma.Application.Mensajeria.Opciones;
using Ascenso.Plataforma.Application.SeguridadOtp.Interfaces;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Infrastructure.Adapters.Auditoria;
using Ascenso.Plataforma.Infrastructure.Adapters.Calendario;
using Ascenso.Plataforma.Infrastructure.Adapters.Correo;
using Ascenso.Plataforma.Infrastructure.Adapters.Keycloak;
using Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria;
using Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Consumidores;
using Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Contratos;
using Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Contratos.Becas;
using Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Contratos.Postulaciones;
using Ascenso.Plataforma.Infrastructure.Adapters.Programas;
using Ascenso.Plataforma.Infrastructure.Adapters.Referencias;
using Ascenso.Plataforma.Infrastructure.Adapters.Seguridad;
using Ascenso.Plataforma.Infrastructure.Persistence;
using Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;
using Ascenso.Plataforma.Infrastructure.Trabajos;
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

        services.AddScoped<INotificacionRepository, NotificacionRepository>();
        services.AddScoped<IConfiguracionRecordatorioRepository, ConfiguracionRecordatorioRepository>();
        services.AddScoped<IPlazoVigiladoRepository, PlazoVigiladoRepository>();
        services.AddScoped<IExpedienteDestinatarioRepository, ExpedienteDestinatarioRepository>();
        services.AddScoped<IRegistroRecordatorioRepository, RegistroRecordatorioRepository>();
        services.AddScoped<IEventoIntegracionProcesadoRepository, EventoIntegracionProcesadoRepository>();
        services.AddScoped<IResolvedorDestinatarioCorreo, ResolvedorDestinatarioCorreoEf>();
        services.AddScoped<IResolvedorCoordinadoresPrograma, ResolvedorCoordinadoresProgramaEf>();
        services.AddScoped<EnviarRecordatoriosPreventivosJob>();
        services.AddScoped<IConsultaRepository, ConsultaRepository>();
        services.AddScoped<IDespachadorAvisoRespuestaOffline, DespachadorAvisoRespuestaOffline>();
        services.AddScoped<IPeriodoAcademicoRepository, PeriodoAcademicoRepository>();
        services.AddHttpClient(nameof(VerificadorUsoPeriodoAcademicoHttp))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddScoped<IVerificadorUsoPeriodoAcademico, VerificadorUsoPeriodoAcademicoHttp>();
        services.AddScoped<IAutorizacionOtpRepository, AutorizacionOtpRepository>();
        services.AddSingleton<IProveedorCodigoOtp, ProveedorCodigoOtpCriptografico>();

        RegistrarComunicaciones(services, configuration);
        RegistrarMensajeriaConsultas(services, configuration);
        RegistrarCorreo(services, configuration);
        RegistrarKeycloakAdmin(services, configuration);
        RegistrarServiceToken(services, configuration);
        RegistrarProgramasExternos(services, configuration);
        RegistrarReferenciasExternas(services, configuration);
        RegistrarMensajeria(services, configuration);

        services.AddScoped<IRegistradorFalloAuditoria, RegistradorFalloAuditoriaLogger>();

        return services;
    }

    private static void RegistrarComunicaciones(
        IServiceCollection services,
        IConfiguration? configuration)
    {
        var opciones = new OpcionesComunicaciones();
        configuration?.GetSection(OpcionesComunicaciones.Seccion).Bind(opciones);
        services.Replace(ServiceDescriptor.Singleton(opciones));
    }

    private static void RegistrarMensajeriaConsultas(
        IServiceCollection services,
        IConfiguration? configuration)
    {
        var opciones = new OpcionesMensajeriaConsultas();
        configuration?.GetSection(OpcionesMensajeriaConsultas.SeccionConfiguracion).Bind(opciones);
        opciones.Validar();
        services.Replace(ServiceDescriptor.Singleton(opciones));
    }

    private static void RegistrarReferenciasExternas(
        IServiceCollection services,
        IConfiguration? configuration)
    {
        var opciones = configuration is not null
            ? OpcionesReferenciasExternas.Leer(configuration)
            : new OpcionesReferenciasExternas();

        services.AddSingleton(opciones);

        if (opciones.Postulaciones.Habilitado || opciones.Becas.Habilitado)
        {
            if (opciones.Postulaciones.Habilitado)
            {
                var urlPostulaciones = NormalizarUrlBase(opciones.Postulaciones.UrlBase);
                services.AddHttpClient(VerificadorTitularidadReferenciaHttpClient.ClientePostulaciones, cliente =>
                {
                    cliente.BaseAddress = urlPostulaciones;
                    cliente.Timeout = TimeSpan.FromSeconds(opciones.Postulaciones.TimeoutSegundos);
                });
            }

            if (opciones.Becas.Habilitado)
            {
                var urlBecas = NormalizarUrlBase(opciones.Becas.UrlBase);
                services.AddHttpClient(VerificadorTitularidadReferenciaHttpClient.ClienteBecas, cliente =>
                {
                    cliente.BaseAddress = urlBecas;
                    cliente.Timeout = TimeSpan.FromSeconds(opciones.Becas.TimeoutSegundos);
                });
            }

            services.AddScoped<IVerificadorTitularidadReferenciaClient, VerificadorTitularidadReferenciaHttpClient>();
        }
        else
        {
            services.AddScoped<IVerificadorTitularidadReferenciaClient, VerificadorTitularidadReferenciaSinOperacion>();
        }

        // RF-29 / RF-30: MS-POS indica el usuario dueño de cada expediente de postulante.
        if (opciones.Postulaciones.Habilitado)
        {
            services.AddScoped<IDirectorioPostulantesClient, DirectorioPostulantesHttpClient>();
        }
        else
        {
            services.AddScoped<IDirectorioPostulantesClient, DirectorioPostulantesSinOperacion>();
        }
    }

    private static void RegistrarCorreo(
        IServiceCollection services,
        IConfiguration? configuration)
    {
        var opciones = configuration is not null
            ? OpcionesSmtp.Leer(configuration)
            : new OpcionesSmtp();

        services.AddSingleton(opciones);

        if (opciones.Habilitado)
        {
            services.AddScoped<IServicioCorreoElectronico, ServicioCorreoSmtp>();
        }
        else
        {
            services.AddScoped<IServicioCorreoElectronico, ServicioCorreoSinOperacion>();
        }
    }

    private static void RegistrarKeycloakAdmin(
        IServiceCollection services,
        IConfiguration? configuration)
    {
        var opciones = configuration is not null
            ? OpcionesKeycloakAdmin.Leer(configuration)
            : new OpcionesKeycloakAdmin();

        services.AddHttpClient<IDirectorioComite, DirectorioComiteKeycloak>(cliente =>
        {
            if (opciones.Habilitado)
            {
                cliente.BaseAddress = NormalizarUrlBase(opciones.UrlBase);
                cliente.Timeout = TimeSpan.FromSeconds(opciones.TimeoutSegundos);
            }
        });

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

            services.AddHttpClient<IResolvedorUsuarioPostulante, ResolvedorUsuarioPostulanteKeycloakHttp>(cliente =>
            {
                cliente.BaseAddress = urlBase;
                cliente.Timeout = TimeSpan.FromSeconds(opciones.TimeoutSegundos);
            });
        }
        else
        {
            services.AddScoped<ISincronizadorRolesKeycloak, SincronizadorRolesKeycloakSinOperacion>();
            services.AddScoped<ISincronizadorUsuariosKeycloak, SincronizadorUsuariosKeycloakSinOperacion>();
            services.AddScoped<IResolvedorUsuarioPostulante, ResolvedorUsuarioPostulanteSinOperacion>();
        }
    }

    private static void RegistrarServiceToken(
        IServiceCollection services,
        IConfiguration? configuration)
    {
        var opciones = configuration is not null
            ? OpcionesServiceTokenPlataforma.Leer(configuration)
            : new OpcionesServiceTokenPlataforma();

        services.TryAddSingleton(opciones);
        services.AddHttpClient(nameof(ProveedorServiceTokenPlataforma), cliente =>
        {
            cliente.Timeout = TimeSpan.FromSeconds(opciones.TimeoutSegundos > 0 ? opciones.TimeoutSegundos : 3);
        });
        services.TryAddSingleton(proveedor =>
        {
            var factory = proveedor.GetRequiredService<IHttpClientFactory>();
            var httpClient = factory.CreateClient(nameof(ProveedorServiceTokenPlataforma));
            var opcionesToken = proveedor.GetRequiredService<OpcionesServiceTokenPlataforma>();
            var timeProvider = proveedor.GetRequiredService<TimeProvider>();
            return new ProveedorServiceTokenPlataforma(httpClient, opcionesToken, timeProvider);
        });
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

            services.AddHttpClient<ICalendarioProgramaClient, CalendarioProgramaHttpClient>(cliente =>
            {
                cliente.BaseAddress = urlBase;
                cliente.Timeout = TimeSpan.FromSeconds(opciones.TimeoutSegundos);
            });
        }
        else
        {
            services.AddScoped<IValidadorProgramasClient, ValidadorProgramasSinOperacion>();
            services.AddScoped<ICalendarioProgramaClient, CalendarioProgramaSinOperacion>();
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
                bus.AddConsumer<EvaluadoresAsignadosAPostulacionConsumidor>();
                bus.AddConsumer<EvaluacionCompletadaConsumidor>();
                bus.AddConsumer<AsignacionEvaluacionDesasignadaPorConflictoConsumidor>();
                bus.AddConsumer<ReporteAcademicoEntregadoConsumidor>();
                bus.AddConsumer<AlertaReporteAcademicoTardioConsumidor>();
                bus.AddConsumer<EvaluacionPermanenciaRegistradaConsumidor>();
                bus.AddConsumer<ConsecuenciaPermanenciaAplicadaConsumidor>();
                bus.AddConsumer<BecaActivadaConsumidor>();
                bus.AddConsumer<HitosBecarioConsumidor>();
                bus.AddConsumer<HitosPostulacionConsumidor>();

                bus.AddEntityFrameworkOutbox<PlataformaDbContext>(outbox => outbox.UsePostgres());

                bus.UsingRabbitMq((contexto, cfg) =>
                {
                    cfg.Host(opciones.Host, opciones.Puerto, opciones.VirtualHost, host =>
                    {
                        host.Username(opciones.Usuario);
                        host.Password(opciones.Contrasena);
                    });

                    cfg.Message<EvaluadoresAsignadosAPostulacionMensaje>(m =>
                        m.SetEntityName(RutasMensajeriaComite.ExchangeEvaluadoresAsignados));
                    cfg.Message<EvaluacionCompletadaMensaje>(m =>
                        m.SetEntityName(RutasMensajeriaComite.ExchangeEvaluacionCompletada));
                    cfg.Message<AsignacionEvaluacionDesasignadaPorConflictoMensaje>(m =>
                        m.SetEntityName(RutasMensajeriaComite.ExchangeAsignacionDesasignadaPorConflicto));
                    cfg.Message<Ascenso.Contratos.Auditoria.EventoIntegracion<Ascenso.Contratos.Auditoria.DecisionAuditable>>(m =>
                        m.SetEntityName("Ascenso.Auditoria:DecisionAuditable"));
                    cfg.Message<EventoSeguridadOtpMensaje>(m =>
                        m.SetEntityName(RutasMensajeriaSeguridadOtp.ExchangeEventoSeguridadOtp));

                    cfg.ReceiveEndpoint("ms-plt-evaluadores-asignados", endpoint =>
                    {
                        endpoint.UseEntityFrameworkOutbox<PlataformaDbContext>(contexto);
                        endpoint.ConfigureConsumer<EvaluadoresAsignadosAPostulacionConsumidor>(contexto);
                    });

                    cfg.ReceiveEndpoint("ms-plt-evaluacion-completada", endpoint =>
                    {
                        endpoint.UseEntityFrameworkOutbox<PlataformaDbContext>(contexto);
                        endpoint.ConfigureConsumer<EvaluacionCompletadaConsumidor>(contexto);
                    });

                    cfg.ReceiveEndpoint("ms-plt-asignacion-desasignada-conflicto", endpoint =>
                    {
                        endpoint.UseEntityFrameworkOutbox<PlataformaDbContext>(contexto);
                        endpoint.ConfigureConsumer<AsignacionEvaluacionDesasignadaPorConflictoConsumidor>(contexto);
                    });

                    // Intercambios declarados por MS-BEC: MS-PLT solo enlaza su cola dedicada.
                    cfg.ReceiveEndpoint(RutasMensajeriaEventosAcademicosBecas.ColaEventosAcademicosBecas, endpoint =>
                    {
                        endpoint.ConfigureConsumeTopology = false;
                        foreach (var exchange in RutasMensajeriaEventosAcademicosBecas.ExchangesEventosAcademicos)
                        {
                            endpoint.Bind(exchange);
                        }

                        endpoint.UseMessageRetry(reintentos =>
                        {
                            reintentos.Ignore<NotificacionComiteInvalidaException>();
                            reintentos.Ignore<ArgumentException>();
                            reintentos.Exponential(
                                5,
                                TimeSpan.FromSeconds(1),
                                TimeSpan.FromSeconds(30),
                                TimeSpan.FromSeconds(5));
                        });

                        endpoint.ConfigureConsumer<ReporteAcademicoEntregadoConsumidor>(contexto);
                        endpoint.ConfigureConsumer<AlertaReporteAcademicoTardioConsumidor>(contexto);
                        endpoint.ConfigureConsumer<EvaluacionPermanenciaRegistradaConsumidor>(contexto);
                        endpoint.ConfigureConsumer<ConsecuenciaPermanenciaAplicadaConsumidor>(contexto);
                    });

                    // RF-29 / RF-30: hitos del becario declarados por MS-BEC.
                    cfg.ReceiveEndpoint(RutasMensajeriaHitosBecario.ColaHitosBecario, endpoint =>
                    {
                        endpoint.ConfigureConsumeTopology = false;
                        foreach (var exchange in RutasMensajeriaHitosBecario.Exchanges)
                        {
                            endpoint.Bind(exchange);
                        }

                        ConfigurarReintentosHitos(endpoint);
                        endpoint.ConfigureConsumer<HitosBecarioConsumidor>(contexto);
                    });

                    // RF-29 / RF-30: hitos del postulante declarados por MS-POS.
                    cfg.ReceiveEndpoint(RutasMensajeriaHitosPostulacion.ColaHitosPostulacion, endpoint =>
                    {
                        endpoint.ConfigureConsumeTopology = false;
                        foreach (var exchange in RutasMensajeriaHitosPostulacion.Exchanges)
                        {
                            endpoint.Bind(exchange);
                        }

                        ConfigurarReintentosHitos(endpoint);
                        endpoint.ConfigureConsumer<HitosPostulacionConsumidor>(contexto);
                    });

                    // Exchange declarado por MS-BEC: MS-PLT enlaza su cola dedicada de sincronización de rol BECARIO.
                    cfg.ReceiveEndpoint(RutasMensajeriaEventosBecasIdentidad.ColaAsignacionRolBecario, endpoint =>
                    {
                        endpoint.ConfigureConsumeTopology = false;
                        endpoint.Bind(RutasMensajeriaEventosBecasIdentidad.ExchangeBecaActivada);

                        endpoint.UseMessageRetry(reintentos =>
                        {
                            reintentos.Ignore<ArgumentException>();
                            reintentos.Exponential(
                                5,
                                TimeSpan.FromSeconds(1),
                                TimeSpan.FromSeconds(30),
                                TimeSpan.FromSeconds(5));
                        });

                        endpoint.ConfigureConsumer<BecaActivadaConsumidor>(contexto);
                    });
                });
            });

            services.AddScoped<IPublicadorEventosPlataforma, PublicadorEventosPlataformaMassTransit>();
            services.AddScoped<IPublicadorAuditoria, PublicadorAuditoriaMassTransit>();
        }
        else
        {
            services.AddScoped<IPublicadorEventosPlataforma, PublicadorEventosPlataformaSinOperacion>();
            services.AddScoped<IPublicadorAuditoria, PublicadorAuditoriaSinOperacion>();
        }
    }

    private static Uri NormalizarUrlBase(string urlBase)
    {
        var conBarra = urlBase.EndsWith('/') ? urlBase : $"{urlBase}/";
        return new Uri(conBarra, UriKind.Absolute);
    }

    private static void ConfigurarReintentosHitos(IRabbitMqReceiveEndpointConfigurator endpoint)
    {
        // Datos inválidos no se reintentan; los transitorios (Keycloak caído, titular aún no proyectado) sí.
        endpoint.UseMessageRetry(reintentos =>
        {
            reintentos.Ignore<NotificacionComiteInvalidaException>();
            reintentos.Ignore<ArgumentException>();
            reintentos.Exponential(
                8,
                TimeSpan.FromSeconds(2),
                TimeSpan.FromMinutes(2),
                TimeSpan.FromSeconds(5));
        });
    }
}
