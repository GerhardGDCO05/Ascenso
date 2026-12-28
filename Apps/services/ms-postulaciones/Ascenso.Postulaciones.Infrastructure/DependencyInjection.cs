using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Ascenso.Postulaciones.Application.IntegracionEventos;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Postulaciones.Eventos;
using Ascenso.Postulaciones.Infrastructure.Adapters;
using Ascenso.Postulaciones.Infrastructure.Adapters.Almacenamiento;
using Ascenso.Postulaciones.Infrastructure.Adapters.Mensajeria;
using Ascenso.Postulaciones.Infrastructure.Adapters.Mensajeria.Contratos;
using Ascenso.Postulaciones.Infrastructure.Adapters.Seguridad;
using Ascenso.Postulaciones.Infrastructure.Persistence;
using Ascenso.Postulaciones.Infrastructure.Persistence.Repositorios;
using Google.Apis.Auth.OAuth2;
using Google.Cloud.Storage.V1;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using AuditoriaContratos = Ascenso.Contratos.Auditoria;

namespace Ascenso.Postulaciones.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AgregarInfraestructuraPostulaciones(
        this IServiceCollection services,
        string cadenaConexion,
        IConfiguration? configuration = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        if (string.IsNullOrWhiteSpace(cadenaConexion))
        {
            throw new ArgumentException(
                "La cadena de conexión 'Postulaciones' es obligatoria.",
                nameof(cadenaConexion));
        }

        services.TryAddSingleton(TimeProvider.System);

        services.AddDbContext<PostulacionesDbContext>(opciones =>
            opciones.UseNpgsql(
                cadenaConexion,
                npgsql => npgsql.MigrationsHistoryTable(
                    "__ef_migrations_history",
                    PostulacionesDbContext.Esquema)));

        services.AddScoped<IUnitOfWork>(proveedor =>
            proveedor.GetRequiredService<PostulacionesDbContext>());

        services.AddScoped<IPostulanteRepository, PostulanteRepository>();
        services.AddScoped<IBorradorPostulacionRepository, BorradorPostulacionRepository>();
        services.AddScoped<IPostulacionRepository, PostulacionRepository>();
        services.AddScoped<IConsultaCodigoExpedientePostulacion, ConsultaCodigoExpedientePostulacionRepository>();
        RegistrarMensajeria(services, configuration);
        services.AddScoped<IRubricaRepository, RubricaRepository>();
        services.AddScoped<IComiteEvaluadorRepository, ComiteEvaluadorRepository>();
        services.AddScoped<IAsignacionEvaluacionRepository, AsignacionEvaluacionRepository>();
        services.AddScoped<IExcepcionEvaluadorUnicoRepository, ExcepcionEvaluadorUnicoRepository>();
        services.AddScoped<IEvaluacionRepository, EvaluacionRepository>();
        services.AddScoped<IConsultaAsignacionParaEvaluacionRepository, ConsultaAsignacionParaEvaluacionRepository>();
        services.AddScoped<IConsultaRubricaParaEvaluacionRepository, ConsultaRubricaParaEvaluacionRepository>();
        services.AddScoped<IConsultaEvaluacionesCoevaluadoresRepository, ConsultaEvaluacionesCoevaluadoresRepository>();
        services.AddScoped<IResultadoConsolidadoRepository, ResultadoConsolidadoRepository>();
        services.AddScoped<IConsultaDatosConsolidacionRepository, ConsultaDatosConsolidacionRepository>();
        services.AddScoped<IProveedorParametrosConsolidacion, ProveedorParametrosConsolidacionConfigurado>();
        services.AddScoped<IRankingConvocatoriaRepository, RankingConvocatoriaRepository>();
        services.AddScoped<IConsultaEstadoEvaluacionesConvocatoriaRepository, ConsultaEstadoEvaluacionesConvocatoriaRepository>();
        services.AddScoped<IConsultaJefaturaComiteRepository, ConsultaJefaturaComiteRepository>();
        services.AddScoped<IVerificadorConflictoInteresDecisor, VerificadorConflictoInteresDecisor>();
        services.AddScoped<IEntradaListaEsperaRepository, EntradaListaEsperaRepository>();
        services.AddScoped<IGestorConcurrenciaListaEspera, GestorConcurrenciaListaEsperaPostgreSql>();
        services.AddScoped<IConflictoInteresRepository, ConflictoInteresRepository>();
        services.AddScoped<IConsultaContextoConflictoInteresRepository, ConsultaContextoConflictoInteresRepository>();
        services.AddScoped<IRegistradorFalloAuditoria, RegistradorFalloAuditoriaLogger>();

        if (configuration is not null)
        {
            services.Configure<ServiciosExternosOptions>(
                configuration.GetSection(ServiciosExternosOptions.Seccion));
            services.Configure<PeriodoActualOptions>(
                configuration.GetSection(PeriodoActualOptions.Seccion));
            services.Configure<ConsolidacionOptions>(
                configuration.GetSection(ConsolidacionOptions.Seccion));
            services.Configure<RankingOptions>(
                configuration.GetSection(RankingOptions.Seccion));
        }
        else
        {
            services.AddOptions<ServiciosExternosOptions>();
            services.AddOptions<PeriodoActualOptions>();
            services.AddOptions<ConsolidacionOptions>();
            services.AddOptions<RankingOptions>();
        }

        var opcionesToken = configuration is not null
            ? ServiceTokenOptions.Leer(configuration)
            : new ServiceTokenOptions();
        services.AddSingleton(opcionesToken);
        services.AddSingleton(proveedor =>
        {
            var opciones = proveedor.GetRequiredService<ServiceTokenOptions>();
            return new ServiceTokenProvider(
                new HttpClient { Timeout = ResolverTimeout(opciones.TimeoutSegundos) },
                opciones);
        });
        services.AddTransient<TokenServicioDelegatingHandler>();

        var periodoAcademicoBuilder = services.AddHttpClient<IPeriodoAcademicoClient, PeriodoAcademicoClient>((proveedor, cliente) =>
        {
            var opciones = proveedor.GetRequiredService<IOptions<ServiciosExternosOptions>>().Value;
            cliente.Timeout = ResolverTimeout(opciones.TimeoutSegundos);
        });

        var usaServiceTokenPlataforma = configuration?.GetValue<bool?>(
            $"{ServiciosExternosOptions.Seccion}:Plataforma:UsaServiceToken")
            ?? (!string.IsNullOrWhiteSpace(opcionesToken.TokenEndpoint)
                && !string.IsNullOrWhiteSpace(opcionesToken.ClientId)
                && !string.IsNullOrWhiteSpace(opcionesToken.ClientSecret));
        if (usaServiceTokenPlataforma)
        {
            periodoAcademicoBuilder.AddHttpMessageHandler<TokenServicioDelegatingHandler>();
        }

        services.AddHttpClient<ICatalogoAcademicoClient, CatalogoAcademicoClient>((proveedor, cliente) =>
        {
            var opciones = proveedor.GetRequiredService<IOptions<ServiciosExternosOptions>>().Value;
            cliente.Timeout = ResolverTimeout(opciones.TimeoutSegundos);
        });

        var convocatoriasBuilder = services.AddHttpClient<IConvocatoriasClient, ConvocatoriasClient>((proveedor, cliente) =>
        {
            var opciones = proveedor.GetRequiredService<IOptions<ServiciosExternosOptions>>().Value;
            cliente.Timeout = ResolverTimeout(opciones.TimeoutSegundos);
        });

        var usaServiceToken = configuration?.GetValue<bool>(
            $"{ServiciosExternosOptions.Seccion}:Programas:UsaServiceToken") == true;
        if (usaServiceToken)
        {
            convocatoriasBuilder.AddHttpMessageHandler<TokenServicioDelegatingHandler>();
        }

        var programasBuilder = services.AddHttpClient<IProgramasClient, ProgramasClient>((proveedor, cliente) =>
        {
            var opciones = proveedor.GetRequiredService<IOptions<ServiciosExternosOptions>>().Value;
            cliente.Timeout = ResolverTimeout(opciones.TimeoutSegundos);
        });

        if (usaServiceToken)
        {
            programasBuilder.AddHttpMessageHandler<TokenServicioDelegatingHandler>();
        }

        var becasBuilder = services.AddHttpClient<IBecasActivasClient, BecasActivasClient>((proveedor, cliente) =>
        {
            var opciones = proveedor.GetRequiredService<IOptions<ServiciosExternosOptions>>().Value;
            cliente.Timeout = ResolverTimeout(opciones.TimeoutSegundos);
        });

        var usaServiceTokenBecas = configuration?.GetValue<bool>(
            $"{ServiciosExternosOptions.Seccion}:Becas:UsaServiceToken") == true;
        if (usaServiceTokenBecas)
        {
            becasBuilder.AddHttpMessageHandler<TokenServicioDelegatingHandler>();
        }

        var convocatoriaEvaluacionBuilder = services.AddHttpClient<IConvocatoriaEvaluacionClient, ConvocatoriaEvaluacionClient>((proveedor, cliente) =>
        {
            var opciones = proveedor.GetRequiredService<IOptions<ServiciosExternosOptions>>().Value;
            cliente.Timeout = ResolverTimeout(opciones.TimeoutSegundos);
        });

        if (usaServiceToken)
        {
            convocatoriaEvaluacionBuilder.AddHttpMessageHandler<TokenServicioDelegatingHandler>();
        }

        var disponibilidadRankingBuilder = services.AddHttpClient<IDisponibilidadRankingClient, DisponibilidadRankingClient>((proveedor, cliente) =>
        {
            var opciones = proveedor.GetRequiredService<IOptions<ServiciosExternosOptions>>().Value;
            cliente.Timeout = ResolverTimeout(opciones.TimeoutSegundos);
        });

        if (usaServiceToken)
        {
            disponibilidadRankingBuilder.AddHttpMessageHandler<TokenServicioDelegatingHandler>();
        }

        var montoEstimadoBecaBuilder = services.AddHttpClient<IProveedorMontoEstimadoBeca, ProveedorMontoEstimadoBecaClient>((proveedor, cliente) =>
        {
            var opciones = proveedor.GetRequiredService<IOptions<ServiciosExternosOptions>>().Value;
            cliente.Timeout = ResolverTimeout(opciones.TimeoutSegundos);
        });

        if (usaServiceToken)
        {
            montoEstimadoBecaBuilder.AddHttpMessageHandler<TokenServicioDelegatingHandler>();
        }

        RegistrarAlmacenamientoBorrador(services, configuration);
        RegistrarJobVencimientoSubsanacion(services, configuration);

        return services;
    }

    private static void RegistrarJobVencimientoSubsanacion(
        IServiceCollection services,
        IConfiguration? configuration)
    {
        var opciones = configuration is not null
            ? OpcionesSubsanacionDocumentos.Leer(configuration)
            : new OpcionesSubsanacionDocumentos();

        services.AddSingleton(opciones);

        if (opciones.JobHabilitado)
        {
            services.AddHostedService<VencerSubsanacionDocumentosJob>();
        }
    }

    private static void RegistrarAlmacenamientoBorrador(
        IServiceCollection services,
        IConfiguration? configuration)
    {
        var opciones = configuration is not null
            ? OpcionesAlmacenamientoBorrador.Leer(configuration)
            : new OpcionesAlmacenamientoBorrador();

        services.AddSingleton(opciones);

        if (string.Equals(
            opciones.Proveedor,
            OpcionesAlmacenamientoBorrador.ProveedorFirebase,
            StringComparison.OrdinalIgnoreCase))
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(opciones.Firebase.Bucket);
            ValidarConfiguracionEmulador(opciones.Firebase);

            services.AddSingleton(_ => CrearClienteStorage(opciones.Firebase));

            services.AddSingleton<IAlmacenObjetosFirebaseBorrador, AlmacenObjetosGoogleCloudStorageBorrador>();
            services.AddSingleton<IAlmacenamientoArchivosBorrador, AlmacenamientoFirebaseArchivosBorrador>();
        }
        else
        {
            services.AddSingleton<IAlmacenamientoArchivosBorrador, AlmacenamientoLocalArchivosBorrador>();
        }
    }

    private static StorageClient CrearClienteStorage(
        OpcionesAlmacenamientoFirebaseBorrador opciones)
    {
        if (opciones.EmulatorHost is not null)
        {
            return new StorageClientBuilder
            {
                BaseUri = FirebaseStorageEmuladorBorrador.CrearBaseUri(opciones.EmulatorHost).AbsoluteUri,
                UnauthenticatedAccess = true
            }.Build();
        }

        if (!string.IsNullOrWhiteSpace(opciones.RutaCredenciales))
        {
            var credencial = CredentialFactory
                .FromFile<ServiceAccountCredential>(opciones.RutaCredenciales)
                .ToGoogleCredential();

            return StorageClient.Create(credencial);
        }

        return StorageClient.Create();
    }

    private static void ValidarConfiguracionEmulador(
        OpcionesAlmacenamientoFirebaseBorrador opciones)
    {
        if (opciones.EmulatorHost is null)
        {
            if (opciones.EmulatorPublicHost is not null)
            {
                throw new InvalidOperationException(
                    "El host público del emulador requiere configurar también el host del emulador.");
            }

            return;
        }

        _ = FirebaseStorageEmuladorBorrador.CrearBaseUri(opciones.EmulatorHost);

        if (opciones.EmulatorPublicHost is not null)
        {
            _ = FirebaseStorageEmuladorBorrador.CrearBaseUri(opciones.EmulatorPublicHost);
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

                    cfg.Message<EvaluadoresAsignadosAPostulacionMensaje>(m =>
                        m.SetEntityName(RutasMensajeriaComite.ExchangeEvaluadoresAsignados));
                    cfg.Message<EvaluacionCompletadaMensaje>(m =>
                        m.SetEntityName(RutasMensajeriaComite.ExchangeEvaluacionCompletada));
                    cfg.Message<AsignacionEvaluacionDesasignadaPorConflictoMensaje>(m =>
                        m.SetEntityName(RutasMensajeriaComite.ExchangeAsignacionDesasignadaPorConflicto));
                    cfg.Message<AuditoriaContratos.EventoIntegracion<AuditoriaContratos.DecisionAuditable>>(m =>
                        m.SetEntityName(RutasMensajeriaAuditoria.ExchangeDecisionAuditable));
                    cfg.Message<AuditoriaContratos.EventoIntegracion<AuditoriaContratos.HechoReportable>>(m =>
                        m.SetEntityName(RutasMensajeriaAuditoria.ExchangeHechoReportable));

                    // RF-29 / RF-30: intercambios con nombre estable que MS-PLT enlaza para notificar
                    // al postulante y vigilar sus plazos de subsanación documental.
                    cfg.Message<PostulacionRecibidaEvento>(m =>
                        m.SetEntityName("Ascenso.Postulaciones:PostulacionRecibida"));
                    cfg.Message<DocumentoPostulacionRechazadoEvento>(m =>
                        m.SetEntityName("Ascenso.Postulaciones:DocumentoPostulacionRechazado"));
                    cfg.Message<DocumentoPostulacionSubsanadoEvento>(m =>
                        m.SetEntityName("Ascenso.Postulaciones:DocumentoPostulacionSubsanado"));
                    cfg.Message<SubsanacionDocumentalReabiertaEvento>(m =>
                        m.SetEntityName("Ascenso.Postulaciones:SubsanacionDocumentalReabierta"));
                    cfg.Message<PostulacionElegibleParaEvaluacionEvento>(m =>
                        m.SetEntityName("Ascenso.Postulaciones:PostulacionElegibleParaEvaluacion"));
                    cfg.Message<EventoIntegracion<PostulacionDictaminadaNoElegiblePayload>>(m =>
                        m.SetEntityName("Ascenso.Postulaciones:PostulacionDictaminadaNoElegible"));
                });
            });

            services.AddScoped<IPublicadorEventosPostulacion, PublicadorEventosPostulacionMassTransit>();
            services.AddScoped<IPublicadorEventosComite, PublicadorEventosComiteMassTransit>();
            services.AddScoped<IPublicadorAuditoria, PublicadorAuditoriaMassTransit>();
        }
        else
        {
            services.AddScoped<IPublicadorEventosPostulacion, PublicadorEventosPostulacionSinOperacion>();
            services.AddScoped<IPublicadorEventosComite, PublicadorEventosComiteSinOperacion>();
            services.AddScoped<IPublicadorAuditoria, PublicadorAuditoriaSinOperacion>();
        }
    }

    private static TimeSpan ResolverTimeout(int timeoutSegundos)
        => TimeSpan.FromSeconds(timeoutSegundos > 0 ? timeoutSegundos : 3);
}
