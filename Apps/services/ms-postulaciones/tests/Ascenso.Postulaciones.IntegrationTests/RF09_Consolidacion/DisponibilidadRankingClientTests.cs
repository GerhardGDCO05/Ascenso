using System.Net;
using System.Text;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Infrastructure;
using Ascenso.Postulaciones.Infrastructure.Adapters;
using Ascenso.Postulaciones.Infrastructure.Adapters.Seguridad;
using Ascenso.Postulaciones.Infrastructure.Persistence;
using Ascenso.Postulaciones.Infrastructure.Persistence.Repositorios;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Ascenso.Postulaciones.IntegrationTests.RF09_Consolidacion;

// RF-09 (HU 9.2 / DEC-08): Integración de DisponibilidadRankingClient hacia MS-PRG — contrato HTTP, política fail-closed y cableado DI de TokenServicioDelegatingHandler.
public sealed class DisponibilidadRankingClientTests
{
    // HU 9.2 (RF-09 / DEC-08): Respuestas 200 de convocatoria y balance con RankingOptions por defecto mapean disponibilidad y moneda en mayúsculas.
    [Fact]
    public async Task ObtenerDisponibilidad_ConRespuestas200YOpcionesPorDefecto_RetornaDisponibilidadMapeada()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var urisCapturadas = new List<Uri>();
        var jsonConvocatoria = CrearJsonConvocatoria(convocatoriaId, programaId, cuposAsignados: 8);
        var jsonBalance = $$"""
            {
              "programaBecaId": "{{programaId}}",
              "moneda": "usd",
              "presupuestoDisponible": 25000.50,
              "cuposDisponibles": 5
            }
            """;

        var sut = CrearSutConOpcionesPorDefecto(
            CrearEnrutadorRespuestas(urisCapturadas, jsonConvocatoria, HttpStatusCode.OK, jsonBalance));

        // Act
        var resultado = await sut.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId);

        // Assert
        urisCapturadas.Select(u => u.ToString()).Should().Equal(
            $"http://ms-prg.local/internal/v1/convocatorias/{convocatoriaId:D}",
            $"http://ms-prg.local/internal/v1/programas/{programaId:D}/disponibilidad");
        resultado.Should().NotBeNull();
        resultado!.ConvocatoriaId.Should().Be(convocatoriaId);
        resultado.ProgramaBecaId.Should().Be(programaId);
        resultado.CuposAsignadosConvocatoria.Should().Be(8);
        resultado.CuposDisponiblesPrograma.Should().Be(5);
        resultado.CuposDisponiblesEfectivos.Should().Be(5);
        resultado.PresupuestoDisponibleBruto.Should().Be(25000.50m);
        resultado.PresupuestoComprometidoRenovaciones.Should().Be(0.00m);
        resultado.PresupuestoDisponibleEfectivo.Should().Be(25000.50m);
        resultado.Moneda.Should().Be("USD");
    }

    // HU 9.2 (RF-09 / RN-POS-08): Ruta interna configurable descuenta renovaciones pendientes del presupuesto disponible efectivo.
    [Fact]
    public async Task ObtenerDisponibilidad_ConRutaConfigurableYRenovaciones_DescuentaPresupuestoComprometido()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var urisCapturadas = new List<Uri>();
        var jsonConvocatoria = CrearJsonConvocatoria(convocatoriaId, programaId, cuposAsignados: 3);
        var jsonDisponibilidad = $$"""
            {
              "programaBecaId": "{{programaId}}",
              "moneda": "USD",
              "presupuestoDisponible": 10000.00,
              "comprometidoRenovacionesPendientes": 2500.00,
              "cuposDisponibles": 6
            }
            """;

        var sut = CrearSut(
            CrearEnrutadorRespuestas(urisCapturadas, jsonConvocatoria, HttpStatusCode.OK, jsonDisponibilidad),
            rutaDisponibilidad: "/internal/v2/programas/{programaId}/disponibilidad-personalizada");

        // Act
        var resultado = await sut.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId);

        // Assert
        urisCapturadas.Select(u => u.ToString()).Should().Equal(
            $"http://ms-prg.local/internal/v1/convocatorias/{convocatoriaId:D}",
            $"http://ms-prg.local/internal/v2/programas/{programaId:D}/disponibilidad-personalizada");
        resultado.Should().NotBeNull();
        resultado!.CuposDisponiblesEfectivos.Should().Be(3);
        resultado.PresupuestoDisponibleBruto.Should().Be(10000.00m);
        resultado.PresupuestoComprometidoRenovaciones.Should().Be(2500.00m);
        resultado.PresupuestoDisponibleEfectivo.Should().Be(7500.00m);
    }

    // HU 9.2 (RF-09): Si UrlBase en opciones está vacía, el cliente utiliza BaseAddress de HttpClient como respaldo.
    [Fact]
    public async Task ObtenerDisponibilidad_SinUrlBasePeroConBaseAddress_RetornaDisponibilidad()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var jsonConvocatoria = CrearJsonConvocatoria(convocatoriaId, programaId, cuposAsignados: 4);
        var jsonBalance = $$"""
            {
              "programaBecaId": "{{programaId}}",
              "moneda": "USD",
              "presupuestoDisponible": 12000.00,
              "cuposDisponibles": 4
            }
            """;

        var sut = CrearSut(
            CrearEnrutadorRespuestas([], jsonConvocatoria, HttpStatusCode.OK, jsonBalance),
            urlBase: string.Empty,
            baseAddress: new Uri("http://ms-prg-fallback.local/"));

        // Act
        var resultado = await sut.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId);

        // Assert
        resultado.Should().NotBeNull();
        resultado!.ConvocatoriaId.Should().Be(convocatoriaId);
    }

    // HU 9.2 (RF-09): Una respuesta 404 al consultar la convocatoria retorna null.
    [Fact]
    public async Task ObtenerDisponibilidad_CuandoConvocatoriaResponde404_RetornaNulo()
    {
        // Arrange
        var sut = CrearSut(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        // Act
        var resultado = await sut.ObtenerDisponibilidadPorConvocatoriaAsync(UuidV7.Nuevo());

        // Assert
        resultado.Should().BeNull();
    }

    // HU 9.2 (RF-09): Una respuesta 404 al consultar el programa lanza ProgramaBecaNoEncontradoException (404).
    [Fact]
    public async Task ObtenerDisponibilidad_CuandoProgramaResponde404_LanzaProgramaBecaNoEncontrado()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var jsonConvocatoria = CrearJsonConvocatoria(convocatoriaId, programaId, cuposAsignados: 5);
        var sut = CrearSut(CrearEnrutadorRespuestas([], jsonConvocatoria, HttpStatusCode.NotFound, null));

        // Act
        var accion = () => sut.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId);

        // Assert
        var ex = (await accion.Should().ThrowAsync<ProgramaBecaNoEncontradoException>()).Which;
        ex.Codigo.Should().Be(ProgramaBecaNoEncontradoException.CodigoError);
        ex.EstadoHttp.Should().Be(404);
    }

    // HU 9.2 (RF-09 / DEC-08): Errores HTTP 401/403/5xx al consultar convocatoria activan fail-closed (503).
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task ObtenerDisponibilidad_CuandoConvocatoriaRespondeErrorHttp_LanzaDependenciaNoDisponible(
        HttpStatusCode statusCode)
    {
        // Arrange
        var sut = CrearSut(_ => new HttpResponseMessage(statusCode));

        // Act
        var accion = () => sut.ObtenerDisponibilidadPorConvocatoriaAsync(UuidV7.Nuevo());

        // Assert
        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    // HU 9.2 (RF-09 / DEC-08): Errores HTTP 401/403/5xx al consultar balance del programa activan fail-closed (503).
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task ObtenerDisponibilidad_CuandoBalanceRespondeErrorHttp_LanzaDependenciaNoDisponible(
        HttpStatusCode statusCode)
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var jsonConvocatoria = CrearJsonConvocatoria(convocatoriaId, programaId, cuposAsignados: 5);
        var sut = CrearSut(CrearEnrutadorRespuestas([], jsonConvocatoria, statusCode, null));

        // Act
        var accion = () => sut.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId);

        // Assert
        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    // HU 9.2 (RF-09 / DEC-08): Timeout, fallo de red, JSON malformado o payload inconsistente activan fail-closed (503).
    [Fact]
    public async Task ObtenerDisponibilidad_ConTimeoutRedJsonInvalidoODatosInconsistentes_LanzaDependenciaNoDisponible()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var clienteTimeout = CrearSut(_ => throw new TaskCanceledException("Timeout simulado"));
        var clienteRed = CrearSut(_ => throw new HttpRequestException("Error de red simulado"));
        var clienteJsonInvalido = CrearSut(_ => CrearRespuestaJson(HttpStatusCode.OK, "{ json-malformado"));
        var clienteConvocatoriaInconsistente = CrearSut(_ => CrearRespuestaJson(
            HttpStatusCode.OK,
            CrearJsonConvocatoria(convocatoriaId, Guid.Empty, cuposAsignados: 5)));
        var clienteBalanceInconsistente = CrearSut(CrearEnrutadorRespuestas(
            [],
            CrearJsonConvocatoria(convocatoriaId, programaId, cuposAsignados: 5),
            HttpStatusCode.OK,
            $$"""{"programaBecaId":"{{programaId}}","moneda":"","presupuestoDisponible":-10,"cuposDisponibles":2}"""));

        // Act & Assert
        await FluentActions.Awaiting(() => clienteTimeout.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId))
            .Should().ThrowAsync<DependenciaNoDisponibleException>();
        await FluentActions.Awaiting(() => clienteRed.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId))
            .Should().ThrowAsync<DependenciaNoDisponibleException>();
        await FluentActions.Awaiting(() => clienteJsonInvalido.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId))
            .Should().ThrowAsync<DependenciaNoDisponibleException>();
        await FluentActions.Awaiting(() => clienteConvocatoriaInconsistente.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId))
            .Should().ThrowAsync<DependenciaNoDisponibleException>();
        await FluentActions.Awaiting(() => clienteBalanceInconsistente.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId))
            .Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    // HU 9.2 (RF-09): Si el caller cancela su CancellationToken, se propaga OperationCanceledException.
    [Fact]
    public async Task ObtenerDisponibilidad_CuandoCallerCancelaToken_PropagaOperationCanceledException()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var sut = CrearSut(_ => throw new OperationCanceledException(cts.Token));

        // Act
        var accion = () => sut.ObtenerDisponibilidadPorConvocatoriaAsync(UuidV7.Nuevo(), cts.Token);

        // Assert
        await accion.Should().ThrowAsync<OperationCanceledException>();
    }

    // HU 9.2 (RF-09 / DEC-08): Si falta UrlBase/BaseAddress o la plantilla de ruta está vacía, activa fail-closed (503).
    [Fact]
    public async Task ObtenerDisponibilidad_SinUrlBaseOSinRutaConfigurada_LanzaDependenciaNoDisponible()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var clienteSinUrl = CrearSut(_ => new HttpResponseMessage(HttpStatusCode.OK), urlBase: string.Empty, baseAddress: null);
        var clienteSinRuta = CrearSut(
            _ => CrearRespuestaJson(HttpStatusCode.OK, CrearJsonConvocatoria(convocatoriaId, programaId, cuposAsignados: 4)),
            rutaDisponibilidad: "   ");

        // Act & Assert
        await FluentActions.Awaiting(() => clienteSinUrl.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId))
            .Should().ThrowAsync<DependenciaNoDisponibleException>();
        await FluentActions.Awaiting(() => clienteSinRuta.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId))
            .Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    // HU 9.2 (RF-09): Dependencias nulas en el constructor o convocatoriaId vacío se rechazan con excepciones de contrato.
    [Fact]
    public async Task DisponibilidadRankingClient_ConArgumentosInvalidos_LanzaExcepcionesDeContrato()
    {
        // Arrange
        var sut = CrearSut(_ => new HttpResponseMessage(HttpStatusCode.OK));

        // Act & Assert
        FluentActions.Invoking(() => new DisponibilidadRankingClient(null!, Options.Create(new ServiciosExternosOptions()), Options.Create(new RankingOptions()), NullLogger<DisponibilidadRankingClient>.Instance))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => new DisponibilidadRankingClient(new HttpClient(), null!, Options.Create(new RankingOptions()), NullLogger<DisponibilidadRankingClient>.Instance))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => new DisponibilidadRankingClient(new HttpClient(), Options.Create(new ServiciosExternosOptions()), null!, NullLogger<DisponibilidadRankingClient>.Instance))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => new DisponibilidadRankingClient(new HttpClient(), Options.Create(new ServiciosExternosOptions()), Options.Create(new RankingOptions()), null!))
            .Should().Throw<ArgumentNullException>();
        await FluentActions.Awaiting(() => sut.ObtenerDisponibilidadPorConvocatoriaAsync(Guid.Empty))
            .Should().ThrowAsync<ArgumentException>();
    }

    // HU 9.2 (RF-09 / DEC-08): AgregarInfraestructuraPostulaciones adjunta TokenServicioDelegatingHandler y envía Bearer hacia MS-PRG cuando UsaServiceToken=true.
    [Fact]
    public async Task RegistroInfraestructura_ConUsaServiceTokenHabilitado_AdjuntaBearerTokenHaciaMsPrg()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var solicitudesKeycloak = 0;
        var encabezadosAutorizacion = new List<string?>();
        var jsonConvocatoria = CrearJsonConvocatoria(convocatoriaId, programaId, cuposAsignados: 5);
        var jsonBalance = $$"""{"programaBecaId":"{{programaId}}","moneda":"USD","presupuestoDisponible":15000.00,"cuposDisponibles":4}""";

        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ServiciosExternos:Programas:UrlBase"] = "http://ms-prg.local",
                ["ServiciosExternos:Programas:UsaServiceToken"] = "true",
                ["ServiciosExternos:TimeoutSegundos"] = "3",
                ["Keycloak:Authority"] = "https://auth.local/realms/ascenso",
                ["Keycloak:ServiceToken:ClientId"] = "ms-pos",
                ["Keycloak:ServiceToken:ClientSecret"] = "secreto-prueba",
                ["Ranking:RutaDisponibilidadPrograma"] = "internal/v1/programas/{programaId}/disponibilidad",
                ["Ranking:RutaDetallePrograma"] = "api/v1/programas/{programaId}",
                ["Ranking:MontoEstimadoBecaReferenciaPorDefecto"] = "1800.00"
            })
            .Build();

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AgregarInfraestructuraPostulaciones(PostulacionesDbContextFactory.CadenaConexionPorDefecto, configuracion);

        servicios.RemoveAll<ServiceTokenProvider>();
        servicios.AddSingleton(proveedor =>
        {
            var opciones = proveedor.GetRequiredService<ServiceTokenOptions>();
            var httpKeycloak = new HttpClient(new HandlerHttpFalso(_ =>
            {
                solicitudesKeycloak++;
                return CrearRespuestaJson(
                    HttpStatusCode.OK,
                    """{"access_token":"jwt-servicio-ranking","expires_in":300,"token_type":"Bearer"}""");
            }));
            return new ServiceTokenProvider(httpKeycloak, opciones);
        });

        servicios.AddHttpClient(nameof(IDisponibilidadRankingClient))
            .ConfigurePrimaryHttpMessageHandler(() => new HandlerHttpFalso(solicitud =>
            {
                encabezadosAutorizacion.Add(solicitud.Headers.Authorization?.ToString());
                return CrearEnrutadorRespuestas([], jsonConvocatoria, HttpStatusCode.OK, jsonBalance)(solicitud);
            }));

        await using var proveedorServicios = servicios.BuildServiceProvider();
        await using var scope = proveedorServicios.CreateAsyncScope();
        var cliente = scope.ServiceProvider.GetRequiredService<IDisponibilidadRankingClient>();
        var opcionesRanking = scope.ServiceProvider.GetRequiredService<IOptions<RankingOptions>>().Value;

        // Act
        var disponibilidad = await cliente.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId);

        // Assert
        solicitudesKeycloak.Should().Be(1);
        encabezadosAutorizacion.Should().Equal("Bearer jwt-servicio-ranking", "Bearer jwt-servicio-ranking");
        disponibilidad.Should().NotBeNull();
        disponibilidad!.CuposDisponiblesEfectivos.Should().Be(4);
        opcionesRanking.RutaDisponibilidadPrograma.Should().Be("internal/v1/programas/{programaId}/disponibilidad");
        opcionesRanking.MontoEstimadoBecaReferenciaPorDefecto.Should().Be(1800.00m);
        servicios.Should().Contain(d => d.ServiceType == typeof(IRankingConvocatoriaRepository) && d.ImplementationType == typeof(RankingConvocatoriaRepository) && d.Lifetime == ServiceLifetime.Scoped);
        servicios.Should().Contain(d => d.ServiceType == typeof(IConsultaEstadoEvaluacionesConvocatoriaRepository) && d.ImplementationType == typeof(ConsultaEstadoEvaluacionesConvocatoriaRepository) && d.Lifetime == ServiceLifetime.Scoped);
    }

    // HU 9.2 (RF-09 / DEC-08): AgregarInfraestructuraPostulaciones omite Authorization cuando UsaServiceToken=false.
    [Fact]
    public async Task RegistroInfraestructura_ConUsaServiceTokenDeshabilitado_OmiteHeaderAuthorization()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var encabezadosAutorizacion = new List<string?>();
        var jsonConvocatoria = CrearJsonConvocatoria(convocatoriaId, programaId, cuposAsignados: 4);
        var jsonBalance = $$"""{"programaBecaId":"{{programaId}}","moneda":"USD","presupuestoDisponible":8000.00,"cuposDisponibles":4}""";

        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ServiciosExternos:Programas:UrlBase"] = "http://ms-prg.local",
                ["ServiciosExternos:Programas:UsaServiceToken"] = "false",
                ["ServiciosExternos:TimeoutSegundos"] = "3"
            })
            .Build();

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AgregarInfraestructuraPostulaciones(PostulacionesDbContextFactory.CadenaConexionPorDefecto, configuracion);
        servicios.AddHttpClient(nameof(IDisponibilidadRankingClient))
            .ConfigurePrimaryHttpMessageHandler(() => new HandlerHttpFalso(solicitud =>
            {
                encabezadosAutorizacion.Add(solicitud.Headers.Authorization?.ToString());
                return CrearEnrutadorRespuestas([], jsonConvocatoria, HttpStatusCode.OK, jsonBalance)(solicitud);
            }));

        await using var proveedorServicios = servicios.BuildServiceProvider();
        await using var scope = proveedorServicios.CreateAsyncScope();
        var cliente = scope.ServiceProvider.GetRequiredService<IDisponibilidadRankingClient>();

        // Act
        var disponibilidad = await cliente.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId);

        // Assert
        disponibilidad.Should().NotBeNull();
        encabezadosAutorizacion.Should().Equal((string?)null, (string?)null);
    }

    private static DisponibilidadRankingClient CrearSutConOpcionesPorDefecto(
        Func<HttpRequestMessage, HttpResponseMessage> handler)
    {
        var httpClient = new HttpClient(new HandlerHttpFalso(handler));
        var serviciosOptions = Options.Create(new ServiciosExternosOptions
        {
            Programas = new ServicioExternoEndpointOptions { UrlBase = "http://ms-prg.local" },
            TimeoutSegundos = 3
        });
        return new DisponibilidadRankingClient(
            httpClient,
            serviciosOptions,
            Options.Create(new RankingOptions()),
            NullLogger<DisponibilidadRankingClient>.Instance);
    }

    private static DisponibilidadRankingClient CrearSut(
        Func<HttpRequestMessage, HttpResponseMessage> handler,
        string urlBase = "http://ms-prg.local",
        Uri? baseAddress = null,
        string rutaDisponibilidad = RankingOptions.RutaDisponibilidadProgramaPorDefecto)
    {
        var httpClient = new HttpClient(new HandlerHttpFalso(handler))
        {
            BaseAddress = baseAddress
        };
        var serviciosOptions = Options.Create(new ServiciosExternosOptions
        {
            Programas = new ServicioExternoEndpointOptions { UrlBase = urlBase },
            TimeoutSegundos = 3
        });
        var rankingOptions = Options.Create(new RankingOptions
        {
            RutaDisponibilidadPrograma = rutaDisponibilidad
        });

        return new DisponibilidadRankingClient(
            httpClient,
            serviciosOptions,
            rankingOptions,
            NullLogger<DisponibilidadRankingClient>.Instance);
    }

    private static Func<HttpRequestMessage, HttpResponseMessage> CrearEnrutadorRespuestas(
        List<Uri> urisCapturadas,
        string jsonConvocatoria,
        HttpStatusCode estadoBalance,
        string? jsonBalance)
        => solicitud =>
        {
            urisCapturadas.Add(solicitud.RequestUri!);
            if (solicitud.RequestUri!.AbsolutePath.Contains("convocatorias", StringComparison.Ordinal))
            {
                return CrearRespuestaJson(HttpStatusCode.OK, jsonConvocatoria);
            }

            return jsonBalance is null
                ? new HttpResponseMessage(estadoBalance)
                : CrearRespuestaJson(estadoBalance, jsonBalance);
        };

    private static string CrearJsonConvocatoria(Guid convocatoriaId, Guid programaId, int cuposAsignados)
        => $$"""{"id":"{{convocatoriaId}}","programaBecaId":"{{programaId}}","cuposAsignados":{{cuposAsignados}}}""";

    private static HttpResponseMessage CrearRespuestaJson(HttpStatusCode statusCode, string json)
        => new(statusCode)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private sealed class HandlerHttpFalso(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
            => Task.FromResult(handler(request));
    }
}
