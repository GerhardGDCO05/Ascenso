using System.Net;
using System.Text;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Infrastructure;
using Ascenso.Postulaciones.Infrastructure.Adapters;
using Ascenso.Postulaciones.Infrastructure.Adapters.Seguridad;
using Ascenso.Postulaciones.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Ascenso.Postulaciones.IntegrationTests.RF09_Consolidacion;

// RF-09 (HU 9.2 / DEC-08): Integración de ProveedorMontoEstimadoBecaClient hacia MS-PRG — cálculo por modalidad, valores por defecto de RankingOptions, fail-closed y cableado DI de TokenServicioDelegatingHandler.
public sealed class ProveedorMontoEstimadoBecaClientTests
{
    // HU 9.2 (RF-09): Si la lista de postulaciones está vacía, retorna diccionario vacío sin invocar HTTP.
    [Fact]
    public async Task ObtenerMontosEstimados_ConListaDePostulacionesVacia_RetornaVacioSinLlamarHttp()
    {
        // Arrange
        var llamadas = 0;
        var sut = CrearSut(_ =>
        {
            llamadas++;
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        // Act
        var resultado = await sut.ObtenerMontosEstimadosPorPostulacionAsync(UuidV7.Nuevo(), UuidV7.Nuevo(), []);

        // Assert
        resultado.Should().BeEmpty();
        llamadas.Should().Be(0);
    }

    // HU 9.2 (RF-09): Política MONTO_FIJO proyecta el monto fijo redondeado a 2 decimales para todas las postulaciones.
    [Fact]
    public async Task ObtenerMontosEstimados_ConPoliticaMontoFijo_ProyectaMontoRedondeadoEnLote()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var postulacion1 = UuidV7.Nuevo();
        var postulacion2 = UuidV7.Nuevo();
        Uri? uriCapturada = null;
        var jsonPrograma = $$"""
            {
              "id": "{{programaId}}",
              "politicaCobertura": {
                "modalidad": "MONTO_FIJO",
                "porcentajeCobertura": null,
                "montoFijoPeriodo": 1750.556,
                "moneda": "USD"
              }
            }
            """;

        var sut = CrearSut(solicitud =>
        {
            uriCapturada = solicitud.RequestUri;
            return CrearRespuestaJson(HttpStatusCode.OK, jsonPrograma);
        });

        // Act
        var resultado = await sut.ObtenerMontosEstimadosPorPostulacionAsync(
            convocatoriaId,
            programaId,
            [postulacion1, postulacion2]);

        // Assert
        uriCapturada.Should().NotBeNull();
        uriCapturada!.ToString().Should().Be($"http://ms-prg.local/api/v1/programas/{programaId:D}");
        resultado.Should().HaveCount(2);
        resultado[postulacion1].Should().Be(1750.56m);
        resultado[postulacion2].Should().Be(1750.56m);
    }

    // HU 9.2 (RF-09): Política PARCIAL sin monto fijo proyecta el porcentaje configurado sobre el monto de referencia.
    [Fact]
    public async Task ObtenerMontosEstimados_ConPoliticaParcialSinMontoFijo_ProyectaPorcentajeSobreReferencia()
    {
        // Arrange
        var programaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var jsonPrograma = $$"""
            {
              "id": "{{programaId}}",
              "politicaCobertura": {
                "modalidad": "PARCIAL",
                "porcentajeCobertura": 75.00,
                "montoFijoPeriodo": null,
                "moneda": "USD"
              }
            }
            """;

        var sut = CrearSut(_ => CrearRespuestaJson(HttpStatusCode.OK, jsonPrograma), montoReferencia: 2000.00m);

        // Act
        var resultado = await sut.ObtenerMontosEstimadosPorPostulacionAsync(UuidV7.Nuevo(), programaId, [postulacionId]);

        // Assert
        resultado[postulacionId].Should().Be(1500.00m);
    }

    // HU 9.2 (RF-09): Política TOTAL sin monto fijo con RankingOptions por defecto usa 1000.00 USD y la ruta de detalle por defecto.
    [Fact]
    public async Task ObtenerMontosEstimados_ConPoliticaTotalYRankingOptionsPorDefecto_ProyectaReferenciaPorDefectoDe1000()
    {
        // Arrange
        var programaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        Uri? uriCapturada = null;
        var jsonPrograma = $$"""
            {
              "id": "{{programaId}}",
              "politicaCobertura": {
                "modalidad": "TOTAL",
                "porcentajeCobertura": 100.00,
                "montoFijoPeriodo": null,
                "moneda": "USD"
              }
            }
            """;

        var httpClient = new HttpClient(new HandlerHttpFalso(solicitud =>
        {
            uriCapturada = solicitud.RequestUri;
            return CrearRespuestaJson(HttpStatusCode.OK, jsonPrograma);
        }))
        {
            BaseAddress = new Uri("http://ms-prg-fallback.local/")
        };
        var serviciosOptions = Options.Create(new ServiciosExternosOptions
        {
            Programas = new ServicioExternoEndpointOptions { UrlBase = string.Empty },
            TimeoutSegundos = 3
        });
        var sut = new ProveedorMontoEstimadoBecaClient(
            httpClient,
            serviciosOptions,
            Options.Create(new RankingOptions()),
            NullLogger<ProveedorMontoEstimadoBecaClient>.Instance);

        // Act
        var resultado = await sut.ObtenerMontosEstimadosPorPostulacionAsync(UuidV7.Nuevo(), programaId, [postulacionId]);

        // Assert
        uriCapturada.Should().NotBeNull();
        uriCapturada!.ToString().Should().Be($"http://ms-prg-fallback.local/api/v1/programas/{programaId:D}");
        resultado[postulacionId].Should().Be(1000.00m);
    }

    // HU 9.2 (RF-09): Una respuesta 404 al consultar el programa lanza ProgramaBecaNoEncontradoException (404).
    [Fact]
    public async Task ObtenerMontosEstimados_CuandoProgramaResponde404_LanzaProgramaBecaNoEncontrado()
    {
        // Arrange
        var sut = CrearSut(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        // Act
        var accion = () => sut.ObtenerMontosEstimadosPorPostulacionAsync(UuidV7.Nuevo(), UuidV7.Nuevo(), [UuidV7.Nuevo()]);

        // Assert
        var ex = (await accion.Should().ThrowAsync<ProgramaBecaNoEncontradoException>()).Which;
        ex.Codigo.Should().Be(ProgramaBecaNoEncontradoException.CodigoError);
        ex.EstadoHttp.Should().Be(404);
    }

    // HU 9.2 (RF-09 / DEC-08): Errores HTTP 401/403/5xx desde MS-PRG activan fail-closed (503).
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task ObtenerMontosEstimados_CuandoProgramaRespondeErrorHttp_LanzaDependenciaNoDisponible(
        HttpStatusCode statusCode)
    {
        // Arrange
        var sut = CrearSut(_ => new HttpResponseMessage(statusCode));

        // Act
        var accion = () => sut.ObtenerMontosEstimadosPorPostulacionAsync(UuidV7.Nuevo(), UuidV7.Nuevo(), [UuidV7.Nuevo()]);

        // Assert
        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    // HU 9.2 (RF-09 / DEC-08): Timeout, red, JSON inválido, monto cero, ID inconsistente o configuración faltante activan fail-closed (503).
    [Fact]
    public async Task ObtenerMontosEstimados_ConFallosDeRedPayloadInvalidoOConfiguracionFaltante_LanzaDependenciaNoDisponible()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();

        var clienteTimeout = CrearSut(_ => throw new TaskCanceledException("Timeout simulado"));
        var clienteRed = CrearSut(_ => throw new HttpRequestException("Error de red simulado"));
        var clienteJsonInvalido = CrearSut(_ => CrearRespuestaJson(HttpStatusCode.OK, "{ json-invalido"));
        var clienteIdDistinto = CrearSut(_ => CrearRespuestaJson(HttpStatusCode.OK, $$"""{"id":"{{UuidV7.Nuevo()}}"}"""));
        var clienteMontoCero = CrearSut(
            _ => CrearRespuestaJson(HttpStatusCode.OK, $$"""{"id":"{{programaId}}","politicaCobertura":{"modalidad":"TOTAL","montoFijoPeriodo":0} }"""),
            montoReferencia: 0.00m);
        var clienteSinUrl = CrearSut(_ => new HttpResponseMessage(HttpStatusCode.OK), urlBase: string.Empty, baseAddress: null);
        var clienteSinRuta = CrearSut(_ => new HttpResponseMessage(HttpStatusCode.OK), rutaDetallePrograma: "   ");

        // Act & Assert
        await FluentActions.Awaiting(() => clienteTimeout.ObtenerMontosEstimadosPorPostulacionAsync(convocatoriaId, programaId, [postulacionId]))
            .Should().ThrowAsync<DependenciaNoDisponibleException>();
        await FluentActions.Awaiting(() => clienteRed.ObtenerMontosEstimadosPorPostulacionAsync(convocatoriaId, programaId, [postulacionId]))
            .Should().ThrowAsync<DependenciaNoDisponibleException>();
        await FluentActions.Awaiting(() => clienteJsonInvalido.ObtenerMontosEstimadosPorPostulacionAsync(convocatoriaId, programaId, [postulacionId]))
            .Should().ThrowAsync<DependenciaNoDisponibleException>();
        await FluentActions.Awaiting(() => clienteIdDistinto.ObtenerMontosEstimadosPorPostulacionAsync(convocatoriaId, programaId, [postulacionId]))
            .Should().ThrowAsync<DependenciaNoDisponibleException>();
        await FluentActions.Awaiting(() => clienteMontoCero.ObtenerMontosEstimadosPorPostulacionAsync(convocatoriaId, programaId, [postulacionId]))
            .Should().ThrowAsync<DependenciaNoDisponibleException>();
        await FluentActions.Awaiting(() => clienteSinUrl.ObtenerMontosEstimadosPorPostulacionAsync(convocatoriaId, programaId, [postulacionId]))
            .Should().ThrowAsync<DependenciaNoDisponibleException>();
        await FluentActions.Awaiting(() => clienteSinRuta.ObtenerMontosEstimadosPorPostulacionAsync(convocatoriaId, programaId, [postulacionId]))
            .Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    // HU 9.2 (RF-09): Si el caller cancela su CancellationToken, se propaga OperationCanceledException.
    [Fact]
    public async Task ObtenerMontosEstimados_CuandoCallerCancelaToken_PropagaOperationCanceledException()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var sut = CrearSut(_ => throw new OperationCanceledException(cts.Token));

        // Act
        var accion = () => sut.ObtenerMontosEstimadosPorPostulacionAsync(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            [UuidV7.Nuevo()],
            cts.Token);

        // Assert
        await accion.Should().ThrowAsync<OperationCanceledException>();
    }

    // HU 9.2 (RF-09): Dependencias nulas o identificadores vacíos lanzan excepciones de contrato.
    [Fact]
    public async Task ProveedorMontoEstimadoBecaClient_ConArgumentosInvalidos_LanzaExcepcionesDeContrato()
    {
        // Arrange
        var sut = CrearSut(_ => new HttpResponseMessage(HttpStatusCode.OK));

        // Act & Assert
        FluentActions.Invoking(() => new ProveedorMontoEstimadoBecaClient(null!, Options.Create(new ServiciosExternosOptions()), Options.Create(new RankingOptions()), NullLogger<ProveedorMontoEstimadoBecaClient>.Instance))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => new ProveedorMontoEstimadoBecaClient(new HttpClient(), null!, Options.Create(new RankingOptions()), NullLogger<ProveedorMontoEstimadoBecaClient>.Instance))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => new ProveedorMontoEstimadoBecaClient(new HttpClient(), Options.Create(new ServiciosExternosOptions()), null!, NullLogger<ProveedorMontoEstimadoBecaClient>.Instance))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => new ProveedorMontoEstimadoBecaClient(new HttpClient(), Options.Create(new ServiciosExternosOptions()), Options.Create(new RankingOptions()), null!))
            .Should().Throw<ArgumentNullException>();

        await FluentActions.Awaiting(() => sut.ObtenerMontosEstimadosPorPostulacionAsync(Guid.Empty, UuidV7.Nuevo(), [UuidV7.Nuevo()]))
            .Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => sut.ObtenerMontosEstimadosPorPostulacionAsync(UuidV7.Nuevo(), Guid.Empty, [UuidV7.Nuevo()]))
            .Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => sut.ObtenerMontosEstimadosPorPostulacionAsync(UuidV7.Nuevo(), UuidV7.Nuevo(), null!))
            .Should().ThrowAsync<ArgumentNullException>();
        await FluentActions.Awaiting(() => sut.ObtenerMontosEstimadosPorPostulacionAsync(UuidV7.Nuevo(), UuidV7.Nuevo(), [Guid.Empty]))
            .Should().ThrowAsync<ArgumentException>();
    }

    // HU 9.2 (RF-09 / DEC-08): AgregarInfraestructuraPostulaciones adjunta TokenServicioDelegatingHandler y envía Bearer hacia MS-PRG cuando UsaServiceToken=true.
    [Fact]
    public async Task RegistroInfraestructura_ConUsaServiceTokenHabilitado_AdjuntaBearerTokenHaciaMsPrg()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var solicitudesKeycloak = 0;
        string? authorizationCapturado = null;
        var jsonPrograma = $$"""
            {
              "id": "{{programaId}}",
              "politicaCobertura": {
                "modalidad": "MONTO_FIJO",
                "montoFijoPeriodo": 1600.00,
                "moneda": "USD"
              }
            }
            """;

        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ServiciosExternos:Programas:UrlBase"] = "http://ms-prg.local",
                ["ServiciosExternos:Programas:UsaServiceToken"] = "true",
                ["ServiciosExternos:TimeoutSegundos"] = "3",
                ["Keycloak:Authority"] = "https://auth.local/realms/ascenso",
                ["Keycloak:ServiceToken:ClientId"] = "ms-pos",
                ["Keycloak:ServiceToken:ClientSecret"] = "secreto-prueba"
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
                    """{"access_token":"jwt-servicio-montos","expires_in":300,"token_type":"Bearer"}""");
            }));
            return new ServiceTokenProvider(httpKeycloak, opciones);
        });

        servicios.AddHttpClient(nameof(IProveedorMontoEstimadoBeca))
            .ConfigurePrimaryHttpMessageHandler(() => new HandlerHttpFalso(solicitud =>
            {
                authorizationCapturado = solicitud.Headers.Authorization?.ToString();
                return CrearRespuestaJson(HttpStatusCode.OK, jsonPrograma);
            }));

        await using var proveedorServicios = servicios.BuildServiceProvider();
        await using var scope = proveedorServicios.CreateAsyncScope();
        var cliente = scope.ServiceProvider.GetRequiredService<IProveedorMontoEstimadoBeca>();

        // Act
        var montos = await cliente.ObtenerMontosEstimadosPorPostulacionAsync(convocatoriaId, programaId, [postulacionId]);

        // Assert
        solicitudesKeycloak.Should().Be(1);
        authorizationCapturado.Should().Be("Bearer jwt-servicio-montos");
        montos.Should().ContainKey(postulacionId).WhoseValue.Should().Be(1600.00m);
    }

    private static ProveedorMontoEstimadoBecaClient CrearSut(
        Func<HttpRequestMessage, HttpResponseMessage> handler,
        string urlBase = "http://ms-prg.local",
        Uri? baseAddress = null,
        decimal? montoReferencia = null,
        string? rutaDetallePrograma = null)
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
        var rankingOptions = new RankingOptions();
        if (rutaDetallePrograma is not null)
        {
            rankingOptions.RutaDetallePrograma = rutaDetallePrograma;
        }

        if (montoReferencia.HasValue)
        {
            rankingOptions.MontoEstimadoBecaReferenciaPorDefecto = montoReferencia.Value;
        }

        return new ProveedorMontoEstimadoBecaClient(
            httpClient,
            serviciosOptions,
            Options.Create(rankingOptions),
            NullLogger<ProveedorMontoEstimadoBecaClient>.Instance);
    }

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
