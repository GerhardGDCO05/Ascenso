using System.Net;
using System.Text;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Infrastructure.Adapters;
using Ascenso.Postulaciones.Infrastructure.Adapters.Seguridad;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Ascenso.Postulaciones.IntegrationTests.Adapters;

public sealed class ConvocatoriasClientTests
{
    [Fact]
    public async Task Debe_RetornarConvocatoriasAbiertas_Cuando_RespuestaEsValida()
    {
        var convocatoriaId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var periodoId = Guid.NewGuid();
        var universidadId = Guid.NewGuid();
        var carreraId = Guid.NewGuid();
        var docId = Guid.NewGuid();
        Uri? uriSolicitada = null;

        var json = $$"""
            [
              {
                "id": "{{convocatoriaId}}",
                "programaBecaId": "{{programaId}}",
                "codigo": "CONV-2026",
                "nombre": "Convocatoria Nacional",
                "periodoAcademicoId": "{{periodoId}}",
                "fechaApertura": "2026-12-01T04:00:00+00:00",
                "fechaCierre": "2026-12-21T03:59:59+00:00",
                "fechaLimiteSubsanacionDocumentos": "2026-12-22T03:59:59+00:00",
                "fechaInicioEvaluacion": "2026-12-22T04:00:00+00:00",
                "fechaCierreEvaluacion": "2027-01-10T03:59:59+00:00",
                "requiereRevisionDocumentalPrevia": true,
                "cuposAsignados": 15,
                "criteriosElegibilidad": {
                  "promedioMinimo": 15.0,
                  "edadMinima": 18,
                  "edadMaxima": 30,
                  "topeIngresoFamiliar": 1000.0,
                  "universidadesPermitidasIds": ["{{universidadId}}"],
                  "carrerasPermitidasIds": ["{{carreraId}}"]
                },
                "documentosRequeridos": [
                  {
                    "id": "{{docId}}",
                    "tipoDocumento": "IDENTIDAD",
                    "nombre": "Cédula",
                    "descripcion": null,
                    "obligatorio": true,
                    "tiposMimePermitidos": ["application/pdf"],
                    "tamanioMaximoMb": 5
                  }
                ]
              }
            ]
            """;

        var cliente = CrearCliente(req =>
        {
            uriSolicitada = req.RequestUri;
            return RespuestaJson(HttpStatusCode.OK, json);
        });

        var resultado = await cliente.ConsultarAbiertasAsync();

        uriSolicitada?.AbsolutePath.Should().Be("/internal/v1/convocatorias/abiertas");
        resultado.Should().ContainSingle();
        var item = resultado[0];
        item.Id.Should().Be(convocatoriaId);
        item.PeriodoAcademicoId.Should().Be(periodoId);
        item.CuposAsignados.Should().Be(15);
        item.CriteriosElegibilidad.UniversidadesPermitidasIds.Should().Equal(universidadId);
        item.CriteriosElegibilidad.CarrerasPermitidasIds.Should().Equal(carreraId);
        item.DocumentosRequeridos.Should().ContainSingle(d => d.Id == docId && d.TipoDocumento == "IDENTIDAD");
    }

    [Fact]
    public async Task Debe_RetornarListaVacia_Cuando_AbiertasEsArregloVacio()
    {
        var cliente = CrearCliente(_ => RespuestaJson(HttpStatusCode.OK, "[]"));

        var resultado = await cliente.ConsultarAbiertasAsync();

        resultado.Should().BeEmpty();
    }

    [Theory]
    [InlineData("BORRADOR", EstadoConvocatoria.Borrador)]
    [InlineData("PUBLICADA", EstadoConvocatoria.Publicada)]
    [InlineData("CERRADA", EstadoConvocatoria.Cerrada)]
    [InlineData("CANCELADA", EstadoConvocatoria.Cancelada)]
    public async Task Debe_RetornarDetalleEnCualquierEstadoValido_Cuando_MsPrgResponde200(
        string estadoTexto,
        EstadoConvocatoria estadoEsperado)
    {
        var convocatoriaId = Guid.NewGuid();
        Uri? uriSolicitada = null;

        var cliente = CrearCliente(req =>
        {
            uriSolicitada = req.RequestUri;
            return RespuestaJson(HttpStatusCode.OK, CrearJsonDetalle(convocatoriaId, estadoTexto));
        });

        var resultado = await cliente.ObtenerPorIdAsync(convocatoriaId);

        uriSolicitada?.AbsolutePath.Should().Be($"/internal/v1/convocatorias/{convocatoriaId:D}");
        resultado.Should().NotBeNull();
        resultado!.Id.Should().Be(convocatoriaId);
        resultado.Estado.Should().Be(estadoEsperado);
    }

    [Fact]
    public async Task Debe_RetornarNull_Cuando_DetalleResponde404()
    {
        var cliente = CrearCliente(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        var resultado = await cliente.ObtenerPorIdAsync(Guid.NewGuid());

        resultado.Should().BeNull();
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task Debe_LanzarDependenciaNoDisponible_Cuando_MsPrgRespondeErrorHttp(HttpStatusCode statusCode)
    {
        var cliente = CrearCliente(_ => new HttpResponseMessage(statusCode));

        var accionAbiertas = () => cliente.ConsultarAbiertasAsync();
        var accionDetalle = () => cliente.ObtenerPorIdAsync(Guid.NewGuid());

        await accionAbiertas.Should().ThrowAsync<DependenciaNoDisponibleException>();
        await accionDetalle.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Fact]
    public async Task Debe_LanzarDependenciaNoDisponible_Cuando_OcurreTimeout()
    {
        var cliente = CrearCliente(_ => throw new TaskCanceledException("Timeout simulado"));

        var accion = () => cliente.ConsultarAbiertasAsync();

        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Fact]
    public async Task Debe_LanzarDependenciaNoDisponible_Cuando_TokenServicioHandlerLanzaHttpRequestException()
    {
        using var tokenClient = new HttpClient(new DelegatingHandlerFalso(_ =>
            new HttpResponseMessage(HttpStatusCode.BadRequest)));
        using var proveedor = new ServiceTokenProvider(tokenClient, new ServiceTokenOptions
        {
            TokenEndpoint = "https://auth.local/realms/ascenso/protocol/openid-connect/token",
            ClientId = "ms-pos",
            ClientSecret = "secreto"
        });
        using var handler = new TokenServicioDelegatingHandler(proveedor)
        {
            InnerHandler = new DelegatingHandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.OK))
        };
        using var httpClient = new HttpClient(handler);
        var cliente = new ConvocatoriasClient(
            httpClient,
            Options.Create(new ServiciosExternosOptions
            {
                Programas = new ServicioExternoEndpointOptions { UrlBase = "http://ms-prg.local" }
            }),
            NullLogger<ConvocatoriasClient>.Instance);

        var accion = () => cliente.ConsultarAbiertasAsync();

        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Fact]
    public async Task Debe_LanzarDependenciaNoDisponible_Cuando_JsonEsInvalido()
    {
        var cliente = CrearCliente(_ => RespuestaJson(HttpStatusCode.OK, "{no-json"));

        var accion = () => cliente.ObtenerPorIdAsync(Guid.NewGuid());

        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Fact]
    public async Task Debe_LanzarDependenciaNoDisponible_Cuando_EstadoEsDesconocido()
    {
        var id = Guid.NewGuid();
        var cliente = CrearCliente(_ => RespuestaJson(HttpStatusCode.OK, CrearJsonDetalle(id, "INEXISTENTE")));

        var accion = () => cliente.ObtenerPorIdAsync(id);

        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Fact]
    public async Task Debe_LanzarDependenciaNoDisponible_Cuando_PeriodoAcademicoIdNoEsUuid()
    {
        var id = Guid.NewGuid();
        var cliente = CrearCliente(_ => RespuestaJson(
            HttpStatusCode.OK,
            CrearJsonDetalle(id, "PUBLICADA", periodoAcademicoId: "2026-1")));

        var accion = () => cliente.ObtenerPorIdAsync(id);

        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Fact]
    public async Task Debe_LanzarDependenciaNoDisponible_Cuando_UrlBaseEstaVacia()
    {
        var cliente = CrearCliente(_ => RespuestaJson(HttpStatusCode.OK, "[]"), urlBase: string.Empty);

        var accion = () => cliente.ConsultarAbiertasAsync();

        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    private static string CrearJsonDetalle(
        Guid convocatoriaId,
        string estado,
        string? periodoAcademicoId = null)
        => $$"""
            {
              "id": "{{convocatoriaId}}",
              "programaBecaId": "{{Guid.NewGuid()}}",
              "codigo": "CONV-2026",
              "nombre": "Convocatoria Nacional",
              "periodoAcademicoId": "{{periodoAcademicoId ?? Guid.NewGuid().ToString("D")}}",
              "estado": "{{estado}}",
              "fechaApertura": "2026-12-01T04:00:00+00:00",
              "fechaCierre": "2026-12-21T03:59:59+00:00",
              "fechaLimiteSubsanacionDocumentos": "2026-12-22T03:59:59+00:00",
              "fechaInicioEvaluacion": "2026-12-22T04:00:00+00:00",
              "fechaCierreEvaluacion": "2027-01-10T03:59:59+00:00",
              "requiereRevisionDocumentalPrevia": true,
              "cuposAsignados": 10,
              "criteriosElegibilidad": {
                "promedioMinimo": 15.0,
                "edadMinima": 18,
                "edadMaxima": 30,
                "topeIngresoFamiliar": 1000.0,
                "universidadesPermitidasIds": ["{{Guid.NewGuid()}}"],
                "carrerasPermitidasIds": ["{{Guid.NewGuid()}}"]
              },
              "documentosRequeridos": [],
              "fechaPublicacion": "2026-11-30T16:00:00+00:00",
              "fechaCreacion": "2026-11-30T16:00:00+00:00",
              "fechaUltimaModificacion": "2026-11-30T16:00:00+00:00"
            }
            """;

    private static HttpResponseMessage RespuestaJson(HttpStatusCode statusCode, string json)
        => new(statusCode)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private static ConvocatoriasClient CrearCliente(
        Func<HttpRequestMessage, HttpResponseMessage> handler,
        string urlBase = "http://ms-prg.local")
    {
        var httpClient = new HttpClient(new DelegatingHandlerFalso(handler));
        var opciones = Options.Create(new ServiciosExternosOptions
        {
            Programas = new ServicioExternoEndpointOptions { UrlBase = urlBase },
            TimeoutSegundos = 3
        });

        return new ConvocatoriasClient(
            httpClient,
            opciones,
            NullLogger<ConvocatoriasClient>.Instance);
    }

    private sealed class DelegatingHandlerFalso(Func<HttpRequestMessage, HttpResponseMessage> handler)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
            => Task.FromResult(handler(request));
    }
}
