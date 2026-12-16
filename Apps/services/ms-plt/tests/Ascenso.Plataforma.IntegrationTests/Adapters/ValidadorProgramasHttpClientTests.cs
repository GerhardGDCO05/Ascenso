using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Infrastructure.Adapters.Programas;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Ascenso.Plataforma.IntegrationTests.Adapters;

public sealed class ValidadorProgramasHttpClientTests : IDisposable
{
    private static readonly Guid _programaExistente = Guid.Parse("01950000-0000-7000-8000-00000000E001");
    private static readonly Guid _programaInexistente = Guid.Parse("01950000-0000-7000-8000-00000000E404");

    private readonly WireMockServer _servidor = WireMockServer.Start();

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

    private ValidadorProgramasHttpClient CrearValidador()
    {
        var httpClient = new HttpClient
        {
            BaseAddress = new Uri($"{_servidor.Url!.TrimEnd('/')}/", UriKind.Absolute),
            Timeout = TimeSpan.FromSeconds(3)
        };

        return new ValidadorProgramasHttpClient(httpClient, NullLogger<ValidadorProgramasHttpClient>.Instance);
    }
}
