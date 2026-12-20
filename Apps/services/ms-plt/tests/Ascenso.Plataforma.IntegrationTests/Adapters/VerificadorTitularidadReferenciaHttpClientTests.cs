using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Mensajeria.Enums;
using Ascenso.Plataforma.Infrastructure.Adapters.Referencias;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Ascenso.Plataforma.IntegrationTests.Adapters;

public sealed class VerificadorTitularidadReferenciaHttpClientTests : IDisposable
{
    private static readonly Guid _referenciaId = Guid.Parse("01950000-0000-7000-8000-00000000A001");
    private static readonly Guid _usuarioId = Guid.Parse("01950000-0000-7000-8000-00000000A002");
    private static readonly Guid _postulanteId = Guid.Parse("01950000-0000-7000-8000-00000000A003");
    private static readonly Guid _programaId = Guid.Parse("01950000-0000-7000-8000-00000000A004");

    private readonly WireMockServer _servidor = WireMockServer.Start();

    public void Dispose()
    {
        _servidor.Stop();
        _servidor.Dispose();
    }

    [Fact]
    public async Task VerificarTitularidadAsync_PostulacionTitular200_RetornaExisteEsTitularYPrograma()
    {
        // Arrange
        _servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/postulaciones/{_referenciaId}/titularidad")
                .WithParam("usuarioId", _usuarioId.ToString("D"))
                .WithParam("postulanteId", _postulanteId.ToString("D"))
                .UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new
            {
                existe = true,
                esTitular = true,
                programaId = _programaId
            }));

        var cliente = CrearCliente(postulacionesHabilitado: true, becasHabilitado: true);

        // Act
        var resultado = await cliente.VerificarTitularidadAsync(
            TipoReferenciaConsulta.Postulacion,
            _referenciaId,
            _usuarioId,
            _postulanteId);

        // Assert
        resultado.Existe.Should().BeTrue();
        resultado.EsTitular.Should().BeTrue();
        resultado.ProgramaId.Should().Be(_programaId);
    }

    [Fact]
    public async Task VerificarTitularidadAsync_BecaNoTitular403_RetornaExisteTrueYEsTitularFalse()
    {
        // Arrange
        _servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/becas/{_referenciaId}/titularidad")
                .UsingGet())
            .RespondWith(Response.Create().WithStatusCode(403));

        var cliente = CrearCliente(postulacionesHabilitado: true, becasHabilitado: true);

        // Act
        var resultado = await cliente.VerificarTitularidadAsync(
            TipoReferenciaConsulta.Beca,
            _referenciaId,
            _usuarioId,
            postulanteId: null);

        // Assert
        resultado.Existe.Should().BeTrue();
        resultado.EsTitular.Should().BeFalse();
    }

    [Fact]
    public async Task VerificarTitularidadAsync_NoExiste404_RetornaExisteFalse()
    {
        // Arrange
        _servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/postulaciones/{_referenciaId}/titularidad")
                .UsingGet())
            .RespondWith(Response.Create().WithStatusCode(404));

        var cliente = CrearCliente(postulacionesHabilitado: true, becasHabilitado: true);

        // Act
        var resultado = await cliente.VerificarTitularidadAsync(
            TipoReferenciaConsulta.Postulacion,
            _referenciaId,
            _usuarioId,
            postulanteId: null);

        // Assert
        resultado.Existe.Should().BeFalse();
        resultado.EsTitular.Should().BeFalse();
    }

    [Fact]
    public async Task VerificarTitularidadAsync_Error500_FallaCerrado503()
    {
        // Arrange
        _servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/becas/{_referenciaId}/titularidad")
                .UsingGet())
            .RespondWith(Response.Create().WithStatusCode(500));

        var cliente = CrearCliente(postulacionesHabilitado: true, becasHabilitado: true);

        // Act
        var accion = () => cliente.VerificarTitularidadAsync(
            TipoReferenciaConsulta.Beca,
            _referenciaId,
            _usuarioId,
            postulanteId: null);

        // Assert
        await accion.Should().ThrowAsync<ServicioReferenciasNoDisponibleException>()
            .Where(ex => ex.EstadoHttp == 503);
    }

    [Fact]
    public async Task VerificarTitularidadAsync_Timeout_FallaCerrado503()
    {
        // Arrange
        _servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/postulaciones/{_referenciaId}/titularidad")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithDelay(TimeSpan.FromSeconds(2))
                .WithBodyAsJson(new { existe = true, esTitular = true, programaId = _programaId }));

        var cliente = CrearCliente(postulacionesHabilitado: true, becasHabilitado: true, timeout: TimeSpan.FromMilliseconds(250));

        // Act
        var accion = () => cliente.VerificarTitularidadAsync(
            TipoReferenciaConsulta.Postulacion,
            _referenciaId,
            _usuarioId,
            postulanteId: null);

        // Assert
        await accion.Should().ThrowAsync<ServicioReferenciasNoDisponibleException>()
            .Where(ex => ex.EstadoHttp == 503);
    }

    [Fact]
    public async Task VerificarTitularidadAsync_CuandoServicioDeshabilitado_PermiteSinLlamarHttp()
    {
        // Arrange
        var cliente = CrearCliente(postulacionesHabilitado: false, becasHabilitado: false);

        // Act
        var resultado = await cliente.VerificarTitularidadAsync(
            TipoReferenciaConsulta.Postulacion,
            _referenciaId,
            _usuarioId,
            postulanteId: null);

        // Assert
        resultado.Existe.Should().BeTrue();
        resultado.EsTitular.Should().BeTrue();
        resultado.ProgramaId.Should().Be(Guid.Empty);
        _servidor.LogEntries.Should().BeEmpty();
    }

    [Fact]
    public async Task VerificarTitularidadAsync_Respuesta200ConContenidoNoJson_FallaCerrado503()
    {
        // Arrange
        _servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/postulaciones/{_referenciaId}/titularidad")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "text/plain")
                .WithBody("<html>Proxy error</html>"));

        var cliente = CrearCliente(postulacionesHabilitado: true, becasHabilitado: true);

        // Act
        var accion = () => cliente.VerificarTitularidadAsync(
            TipoReferenciaConsulta.Postulacion,
            _referenciaId,
            _usuarioId,
            postulanteId: null);

        // Assert
        await accion.Should().ThrowAsync<ServicioReferenciasNoDisponibleException>()
            .Where(ex => ex.EstadoHttp == 503);
    }

    private VerificadorTitularidadReferenciaHttpClient CrearCliente(
        bool postulacionesHabilitado,
        bool becasHabilitado,
        TimeSpan? timeout = null)
    {
        var baseUri = new Uri($"{_servidor.Url!.TrimEnd('/')}/", UriKind.Absolute);
        var fabrica = Substitute.For<IHttpClientFactory>();
        fabrica.CreateClient(Arg.Any<string>())
            .Returns(_ => new HttpClient
            {
                BaseAddress = baseUri,
                Timeout = timeout ?? TimeSpan.FromSeconds(10)
            });

        var opciones = new OpcionesReferenciasExternas
        {
            Postulaciones = new OpcionesServicioReferencia
            {
                Habilitado = postulacionesHabilitado,
                UrlBase = baseUri.ToString(),
                TimeoutSegundos = 3
            },
            Becas = new OpcionesServicioReferencia
            {
                Habilitado = becasHabilitado,
                UrlBase = baseUri.ToString(),
                TimeoutSegundos = 3
            }
        };

        return new VerificadorTitularidadReferenciaHttpClient(
            fabrica,
            opciones,
            NullLogger<VerificadorTitularidadReferenciaHttpClient>.Instance);
    }
}
