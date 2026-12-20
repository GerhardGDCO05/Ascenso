using System.Net;
using System.Text;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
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

namespace Ascenso.Postulaciones.IntegrationTests.RF08_Evaluaciones;

// RF-08 (HU 8.2 / DEC-08): Integración de ConvocatoriaEvaluacionClient hacia MS-PRG — contrato HTTP, política fail-closed y cableado DI de TokenServicioDelegatingHandler.
public sealed class ConvocatoriaEvaluacionClientTests
{
    private static readonly DateTimeOffset _inicioEvaluacionUtc =
        new(2026, 11, 20, 0, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset _cierreEvaluacionUtc =
        new(2026, 11, 30, 23, 59, 59, TimeSpan.Zero);

    // HU 8.2 (RF-08 / DEC-08): Una respuesta 200 válida desde MS-PRG mapea la ventana formal de revisión y su estado.
    [Theory]
    [InlineData("PUBLICADA", EstadoConvocatoriaExterna.Publicada)]
    [InlineData("CERRADA", EstadoConvocatoriaExterna.Cerrada)]
    [InlineData("BORRADOR", EstadoConvocatoriaExterna.Borrador)]
    [InlineData("CANCELADA", EstadoConvocatoriaExterna.Cancelada)]
    public async Task ObtenerVentanaRevision_ConRespuesta200Valida_RetornaVentanaMapeada(
        string codigoEstado,
        EstadoConvocatoriaExterna estadoEsperado)
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        Uri? uriCapturada = null;
        var json = CrearJsonConvocatoria(convocatoriaId, codigoEstado, _inicioEvaluacionUtc, _cierreEvaluacionUtc);
        var sut = CrearSut(solicitud =>
        {
            uriCapturada = solicitud.RequestUri;
            return CrearRespuestaJson(HttpStatusCode.OK, json);
        });

        // Act
        var resultado = await sut.ObtenerVentanaRevisionAsync(convocatoriaId);

        // Assert
        uriCapturada.Should().NotBeNull();
        uriCapturada!.ToString().Should().Be($"http://ms-prg.local/internal/v1/convocatorias/{convocatoriaId:D}");
        resultado.Should().NotBeNull();
        resultado!.ConvocatoriaId.Should().Be(convocatoriaId);
        resultado.EstadoConvocatoria.Should().Be(estadoEsperado);
        resultado.FechaInicioEvaluacion.Should().Be(_inicioEvaluacionUtc);
        resultado.FechaCierreEvaluacion.Should().Be(_cierreEvaluacionUtc);
    }

    // HU 8.2 (RF-08): Si UrlBase en opciones está vacía, el cliente usa BaseAddress de HttpClient como respaldo.
    [Fact]
    public async Task ObtenerVentanaRevision_SinUrlBaseEnOpcionesPeroConBaseAddress_RetornaVentana()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var json = CrearJsonConvocatoria(convocatoriaId, "PUBLICADA", _inicioEvaluacionUtc, _cierreEvaluacionUtc);
        var sut = CrearSut(
            _ => CrearRespuestaJson(HttpStatusCode.OK, json),
            urlBase: string.Empty,
            baseAddress: new Uri("http://ms-prg-fallback.local/"));

        // Act
        var resultado = await sut.ObtenerVentanaRevisionAsync(convocatoriaId);

        // Assert
        resultado.Should().NotBeNull();
        resultado!.ConvocatoriaId.Should().Be(convocatoriaId);
    }

    // HU 8.2 (RF-08): Una respuesta 404 de MS-PRG indica convocatoria inexistente y retorna null.
    [Fact]
    public async Task ObtenerVentanaRevision_CuandoMsPrgRetorna404_RetornaNulo()
    {
        // Arrange
        var sut = CrearSut(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        // Act
        var resultado = await sut.ObtenerVentanaRevisionAsync(UuidV7.Nuevo());

        // Assert
        resultado.Should().BeNull();
    }

    // HU 8.2 (RF-08 / DEC-08): Política fail-closed ante errores HTTP 401/403/5xx lanza DependenciaNoDisponibleException (503).
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task ObtenerVentanaRevision_CuandoMsPrgRetornaErrorDeAutorizacionOServidor_LanzaDependenciaNoDisponible(
        HttpStatusCode statusCode)
    {
        // Arrange
        var sut = CrearSut(_ => new HttpResponseMessage(statusCode));

        // Act
        var accion = () => sut.ObtenerVentanaRevisionAsync(UuidV7.Nuevo());

        // Assert
        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    // HU 8.2 (RF-08 / DEC-08): Un timeout interno del HttpClient activa fail-closed con DependenciaNoDisponibleException.
    [Fact]
    public async Task ObtenerVentanaRevision_CuandoOcurreTimeout_LanzaDependenciaNoDisponible()
    {
        // Arrange
        var sut = CrearSut(_ => throw new TaskCanceledException("Timeout simulado"));

        // Act
        var accion = () => sut.ObtenerVentanaRevisionAsync(UuidV7.Nuevo());

        // Assert
        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    // HU 8.2 (RF-08): Si el caller cancela explícitamente su CancellationToken, se propaga OperationCanceledException.
    [Fact]
    public async Task ObtenerVentanaRevision_CuandoCallerCancelaToken_PropagaOperationCanceledException()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var sut = CrearSut(_ => throw new OperationCanceledException(cts.Token));

        // Act
        var accion = () => sut.ObtenerVentanaRevisionAsync(UuidV7.Nuevo(), cts.Token);

        // Assert
        await accion.Should().ThrowAsync<OperationCanceledException>();
    }

    // HU 8.2 (RF-08 / DEC-08): Fallo de red (HttpRequestException) activa fail-closed con DependenciaNoDisponibleException.
    [Fact]
    public async Task ObtenerVentanaRevision_CuandoOcurreErrorDeRed_LanzaDependenciaNoDisponible()
    {
        // Arrange
        var sut = CrearSut(_ => throw new HttpRequestException("Fallo de red simulado"));

        // Act
        var accion = () => sut.ObtenerVentanaRevisionAsync(UuidV7.Nuevo());

        // Assert
        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    // HU 8.2 (RF-08 / DEC-08): Respuestas 200 corruptas o inconsistentes activan fail-closed con DependenciaNoDisponibleException.
    [Theory]
    [MemberData(nameof(PayloadsRespuestaInvalidos))]
    public async Task ObtenerVentanaRevision_ConPayloadDeRespuestaInvalido_LanzaDependenciaNoDisponible(
        Guid convocatoriaSolicitadaId,
        string payloadJson)
    {
        // Arrange
        var sut = CrearSut(_ => CrearRespuestaJson(HttpStatusCode.OK, payloadJson));

        // Act
        var accion = () => sut.ObtenerVentanaRevisionAsync(convocatoriaSolicitadaId);

        // Assert
        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    // HU 8.2 (RF-08 / DEC-08): Si no hay UrlBase ni BaseAddress configuradas, activa fail-closed con DependenciaNoDisponibleException.
    [Fact]
    public async Task ObtenerVentanaRevision_SinUrlConfigurada_LanzaDependenciaNoDisponible()
    {
        // Arrange
        var sut = CrearSut(
            _ => new HttpResponseMessage(HttpStatusCode.OK),
            urlBase: string.Empty,
            baseAddress: null);

        // Act
        var accion = () => sut.ObtenerVentanaRevisionAsync(UuidV7.Nuevo());

        // Assert
        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    // HU 8.2 (RF-08): Un identificador de convocatoria vacío se rechaza con ArgumentException.
    [Fact]
    public async Task ObtenerVentanaRevision_ConConvocatoriaIdVacio_LanzaArgumentException()
    {
        // Arrange
        var sut = CrearSut(_ => new HttpResponseMessage(HttpStatusCode.OK));

        // Act
        var accion = () => sut.ObtenerVentanaRevisionAsync(Guid.Empty);

        // Assert
        await accion.Should().ThrowAsync<ArgumentException>();
    }

    // HU 8.2 (RF-08 / DEC-08): DependencyInjection adjunta TokenServicioDelegatingHandler y envía Bearer token hacia MS-PRG cuando UsaServiceToken=true.
    [Fact]
    public async Task RegistroInfraestructura_ConUsaServiceTokenHabilitado_AdjuntaBearerTokenHaciaMsPrg()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var solicitudesKeycloak = 0;
        string? authorizationCapturado = null;
        var jsonConvocatoria = CrearJsonConvocatoria(convocatoriaId, "PUBLICADA", _inicioEvaluacionUtc, _cierreEvaluacionUtc);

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
        servicios.AgregarInfraestructuraPostulaciones(
            PostulacionesDbContextFactory.CadenaConexionPorDefecto,
            configuracion);

        servicios.RemoveAll<ServiceTokenProvider>();
        servicios.AddSingleton(proveedor =>
        {
            var opciones = proveedor.GetRequiredService<ServiceTokenOptions>();
            var httpKeycloak = new HttpClient(new HandlerHttpFalso(_ =>
            {
                solicitudesKeycloak++;
                return CrearRespuestaJson(
                    HttpStatusCode.OK,
                    """{"access_token":"jwt-servicio-ms-prg","expires_in":300,"token_type":"Bearer"}""");
            }));
            return new ServiceTokenProvider(httpKeycloak, opciones);
        });

        servicios.AddHttpClient(nameof(IConvocatoriaEvaluacionClient))
            .ConfigurePrimaryHttpMessageHandler(() => new HandlerHttpFalso(solicitud =>
            {
                authorizationCapturado = solicitud.Headers.Authorization?.ToString();
                return CrearRespuestaJson(HttpStatusCode.OK, jsonConvocatoria);
            }));

        await using var proveedorServicios = servicios.BuildServiceProvider();
        await using var scope = proveedorServicios.CreateAsyncScope();
        var cliente = scope.ServiceProvider.GetRequiredService<IConvocatoriaEvaluacionClient>();

        // Act
        var ventana = await cliente.ObtenerVentanaRevisionAsync(convocatoriaId);

        // Assert
        solicitudesKeycloak.Should().Be(1);
        authorizationCapturado.Should().Be("Bearer jwt-servicio-ms-prg");
        ventana.Should().NotBeNull();
        ventana!.ConvocatoriaId.Should().Be(convocatoriaId);
    }

    // HU 8.2 (RF-08 / DEC-08): DependencyInjection omite el Bearer token cuando UsaServiceToken=false y aplica timeout configurado o 3 s por defecto.
    [Theory]
    [InlineData("5", 5)]
    [InlineData("0", 3)]
    public async Task RegistroInfraestructura_ConUsaServiceTokenDeshabilitado_OmiteBearerYAplicaTimeoutEsperado(
        string timeoutConfigurado,
        int timeoutEsperadoSegundos)
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        string? authorizationCapturado = null;
        var jsonConvocatoria = CrearJsonConvocatoria(convocatoriaId, "PUBLICADA", _inicioEvaluacionUtc, _cierreEvaluacionUtc);

        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ServiciosExternos:Programas:UrlBase"] = "http://ms-prg.local",
                ["ServiciosExternos:Programas:UsaServiceToken"] = "false",
                ["ServiciosExternos:TimeoutSegundos"] = timeoutConfigurado
            })
            .Build();

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AgregarInfraestructuraPostulaciones(
            PostulacionesDbContextFactory.CadenaConexionPorDefecto,
            configuracion);

        servicios.AddHttpClient(nameof(IConvocatoriaEvaluacionClient))
            .ConfigurePrimaryHttpMessageHandler(() => new HandlerHttpFalso(solicitud =>
            {
                authorizationCapturado = solicitud.Headers.Authorization?.ToString();
                return CrearRespuestaJson(HttpStatusCode.OK, jsonConvocatoria);
            }));

        await using var proveedorServicios = servicios.BuildServiceProvider();
        await using var scope = proveedorServicios.CreateAsyncScope();
        var httpClientFactory = scope.ServiceProvider.GetRequiredService<IHttpClientFactory>();
        var cliente = scope.ServiceProvider.GetRequiredService<IConvocatoriaEvaluacionClient>();

        // Act
        var httpClient = httpClientFactory.CreateClient(nameof(IConvocatoriaEvaluacionClient));
        var ventana = await cliente.ObtenerVentanaRevisionAsync(convocatoriaId);

        // Assert
        httpClient.Timeout.Should().Be(TimeSpan.FromSeconds(timeoutEsperadoSegundos));
        authorizationCapturado.Should().BeNull();
        ventana.Should().NotBeNull();
        ventana!.ConvocatoriaId.Should().Be(convocatoriaId);
    }

    public static TheoryData<Guid, string> PayloadsRespuestaInvalidos()
    {
        var convocatoriaId = Guid.Parse("44444444-4444-7444-8444-444444444444");
        var otraConvocatoriaId = Guid.Parse("55555555-5555-7555-8555-555555555555");

        return new()
        {
            { convocatoriaId, "{ json-invalido" },
            { convocatoriaId, CrearJsonConvocatoria(Guid.Empty, "PUBLICADA", _inicioEvaluacionUtc, _cierreEvaluacionUtc) },
            { convocatoriaId, CrearJsonConvocatoria(otraConvocatoriaId, "PUBLICADA", _inicioEvaluacionUtc, _cierreEvaluacionUtc) },
            { convocatoriaId, CrearJsonConvocatoria(convocatoriaId, "", _inicioEvaluacionUtc, _cierreEvaluacionUtc) },
            { convocatoriaId, CrearJsonConvocatoria(convocatoriaId, "   ", _inicioEvaluacionUtc, _cierreEvaluacionUtc) },
            { convocatoriaId, CrearJsonConvocatoria(convocatoriaId, "ESTADO_DESCONOCIDO", _inicioEvaluacionUtc, _cierreEvaluacionUtc) },
            { convocatoriaId, CrearJsonConvocatoria(convocatoriaId, "PUBLICADA", _cierreEvaluacionUtc, _inicioEvaluacionUtc) }
        };
    }

    private static ConvocatoriaEvaluacionClient CrearSut(
        Func<HttpRequestMessage, HttpResponseMessage> handler,
        string urlBase = "http://ms-prg.local",
        Uri? baseAddress = null)
    {
        var httpClient = new HttpClient(new HandlerHttpFalso(handler))
        {
            BaseAddress = baseAddress
        };
        var opciones = Options.Create(new ServiciosExternosOptions
        {
            Programas = new ServicioExternoEndpointOptions { UrlBase = urlBase },
            TimeoutSegundos = 3
        });

        return new ConvocatoriaEvaluacionClient(
            httpClient,
            opciones,
            NullLogger<ConvocatoriaEvaluacionClient>.Instance);
    }

    private static string CrearJsonConvocatoria(
        Guid convocatoriaId,
        string estado,
        DateTimeOffset inicioUtc,
        DateTimeOffset cierreUtc)
        => $$"""
            {
              "id": "{{convocatoriaId}}",
              "estado": "{{estado}}",
              "fechaInicioEvaluacion": "{{inicioUtc:O}}",
              "fechaCierreEvaluacion": "{{cierreUtc:O}}"
            }
            """;

    private static HttpResponseMessage CrearRespuestaJson(HttpStatusCode statusCode, string json)
        => new(statusCode)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private sealed class HandlerHttpFalso(Func<HttpRequestMessage, HttpResponseMessage> handler)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
            => Task.FromResult(handler(request));
    }
}
