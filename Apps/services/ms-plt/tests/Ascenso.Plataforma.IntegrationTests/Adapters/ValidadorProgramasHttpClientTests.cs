using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Infrastructure.Adapters.Programas;
using Ascenso.Plataforma.Infrastructure.Adapters.Seguridad;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Ascenso.Plataforma.IntegrationTests.Adapters;

[Collection(ColeccionWireMock.Nombre)]
public sealed class ValidadorProgramasHttpClientTests : IDisposable
{
    private static readonly Guid _programaExistente = Guid.Parse("01950000-0000-7000-8000-00000000E001");
    private static readonly Guid _programaInexistente = Guid.Parse("01950000-0000-7000-8000-00000000E404");

    private readonly WireMockServer _servidor = ColeccionWireMock.IniciarServidorPrecalentado();

    public void Dispose()
    {
        _servidor.Stop();
        _servidor.Dispose();
    }

    [Fact]
    public async Task ValidarExistenciaProgramasAsync_CuandoProgramaExiste200_CompletaSinExcepcion()
    {
        // Arrange
        _servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/programas/{_programaExistente}/disponibilidad")
                .UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new { existe = true }));

        var validador = CrearValidador();

        // Act
        var accion = () => validador.ValidarExistenciaProgramasAsync([_programaExistente]);

        // Assert
        await accion.Should().NotThrowAsync();
    }

    [Fact]
    public async Task ValidarExistenciaProgramasAsync_CuandoMsPrgResponde404_LanzaProgramaNoEncontrado400()
    {
        // Arrange
        _servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/programas/{_programaInexistente}/disponibilidad")
                .UsingGet())
            .RespondWith(Response.Create().WithStatusCode(404));

        var validador = CrearValidador();

        // Act
        var accion = () => validador.ValidarExistenciaProgramasAsync([_programaInexistente]);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<ProgramaNoEncontradoException>()).Which;
        excepcion.EstadoHttp.Should().Be(400);
        excepcion.Codigo.Should().Be(ProgramaNoEncontradoException.CodigoError);
        excepcion.ProgramasFaltantes.Should().Equal(_programaInexistente);
    }

    [Fact]
    public async Task ValidarExistenciaProgramasAsync_CuandoMsPrgFalla503_FallaCerradoConDependenciaNoDisponible503()
    {
        // Arrange
        _servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/programas/{_programaExistente}/disponibilidad")
                .UsingGet())
            .RespondWith(Response.Create().WithStatusCode(503));

        var validador = CrearValidador();

        // Act
        var accion = () => validador.ValidarExistenciaProgramasAsync([_programaExistente]);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<DependenciaNoDisponibleException>()).Which;
        excepcion.EstadoHttp.Should().Be(503);
    }

    [Fact]
    public async Task ValidarExistenciaProgramasAsync_ConServiceToken_AdjuntaBearerYReutilizaCache()
    {
        // Arrange
        _servidor
            .Given(Request.Create()
                .WithPath("/realms/ascenso/protocol/openid-connect/token")
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithBodyAsJson(new { access_token = "tok-plt-prg-123", expires_in = 300 }));

        _servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/programas/{_programaExistente}/disponibilidad")
                .WithHeader("Authorization", "Bearer tok-plt-prg-123")
                .UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new { existe = true }));

        var reloj = new RelojFijo(new DateTimeOffset(2026, 12, 21, 14, 0, 0, TimeSpan.Zero));
        var proveedorToken = CrearProveedorToken(reloj);
        var validador = CrearValidador(usaServiceToken: true, proveedorToken: proveedorToken);

        // Act
        await validador.ValidarExistenciaProgramasAsync([_programaExistente]);
        await validador.ValidarExistenciaProgramasAsync([_programaExistente]);

        // Assert
        var llamadasToken = _servidor.LogEntries.Count(e =>
            e.RequestMessage?.Path == "/realms/ascenso/protocol/openid-connect/token");
        var llamadasPrograma = _servidor.LogEntries.Count(e =>
            e.RequestMessage?.Path == $"/internal/v1/programas/{_programaExistente}/disponibilidad");

        llamadasToken.Should().Be(1);
        llamadasPrograma.Should().Be(2);
    }

    [Fact]
    public async Task ValidarExistenciaProgramasAsync_ConServiceTokenY401_InvalidaCacheYFallaCerrado503()
    {
        // Arrange
        _servidor
            .Given(Request.Create()
                .WithPath("/realms/ascenso/protocol/openid-connect/token")
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithBodyAsJson(new { access_token = "tok-expirado", expires_in = 300 }));

        _servidor
            .Given(Request.Create()
                .WithPath($"/internal/v1/programas/{_programaExistente}/disponibilidad")
                .UsingGet())
            .RespondWith(Response.Create().WithStatusCode(401));

        var reloj = new RelojFijo(new DateTimeOffset(2026, 12, 21, 14, 0, 0, TimeSpan.Zero));
        var proveedorToken = CrearProveedorToken(reloj);
        var validador = CrearValidador(usaServiceToken: true, proveedorToken: proveedorToken);

        // Act & Assert
        await FluentActions.Awaiting(() => validador.ValidarExistenciaProgramasAsync([_programaExistente]))
            .Should().ThrowAsync<DependenciaNoDisponibleException>()
            .Where(ex => ex.EstadoHttp == 503);

        await FluentActions.Awaiting(() => validador.ValidarExistenciaProgramasAsync([_programaExistente]))
            .Should().ThrowAsync<DependenciaNoDisponibleException>()
            .Where(ex => ex.EstadoHttp == 503);

        var llamadasToken = _servidor.LogEntries.Count(e =>
            e.RequestMessage?.Path == "/realms/ascenso/protocol/openid-connect/token");
        llamadasToken.Should().Be(2);
    }

    private ProveedorServiceTokenPlataforma CrearProveedorToken(TimeProvider reloj)
    {
        var baseUrl = _servidor.Url!.TrimEnd('/');
        var opcionesToken = new OpcionesServiceTokenPlataforma
        {
            TokenEndpoint = $"{baseUrl}/realms/ascenso/protocol/openid-connect/token",
            ClientId = "ms-bec-internal",
            ClientSecret = "secret-e2e",
            MargenRenovacionSegundos = 30,
            TimeoutSegundos = 3
        };

        return new ProveedorServiceTokenPlataforma(new HttpClient(), opcionesToken, reloj);
    }

    private ValidadorProgramasHttpClient CrearValidador(
        bool usaServiceToken = false,
        ProveedorServiceTokenPlataforma? proveedorToken = null)
    {
        var baseUrl = $"{_servidor.Url!.TrimEnd('/')}/";
        var httpClient = new HttpClient
        {
            BaseAddress = new Uri(baseUrl, UriKind.Absolute),
            Timeout = TimeSpan.FromSeconds(3)
        };

        var opciones = new OpcionesProgramasExternos
        {
            Habilitado = true,
            UrlBase = baseUrl,
            UsaServiceToken = usaServiceToken,
            TimeoutSegundos = 3
        };

        return new ValidadorProgramasHttpClient(
            httpClient,
            opciones,
            proveedorToken,
            NullLogger<ValidadorProgramasHttpClient>.Instance);
    }

    private sealed class RelojFijo : TimeProvider
    {
        private readonly DateTimeOffset _ahora;

        public RelojFijo(DateTimeOffset ahora) => _ahora = ahora;

        public override DateTimeOffset GetUtcNow() => _ahora;
    }
}
