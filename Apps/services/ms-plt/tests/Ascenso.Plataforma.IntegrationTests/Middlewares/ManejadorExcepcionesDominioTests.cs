using System.Text.Json;
using Ascenso.Plataforma.Api.Middlewares;
using Ascenso.Plataforma.Domain.Excepciones;
using FluentAssertions;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;

namespace Ascenso.Plataforma.IntegrationTests.Middlewares;

public sealed class ManejadorExcepcionesDominioTests
{
    [Fact]
    public async Task TryHandleAsync_ConDomainException_RespondeEstadoYCodigoDeNegocio()
    {
        // Arrange
        var manejador = new ManejadorExcepcionesDominio();
        var contexto = CrearContexto("/api/v1/roles");

        // Act
        var manejada = await manejador.TryHandleAsync(
            contexto,
            new ExcepcionConflictoConcurrencia(),
            CancellationToken.None);

        // Assert
        manejada.Should().BeTrue();
        contexto.Response.StatusCode.Should().Be(409);

        using var json = await LeerRespuestaAsync(contexto);
        json.RootElement.GetProperty("codigo").GetString().Should().Be("CONCURRENCY_CONFLICT");
    }

    [Fact]
    public async Task TryHandleAsync_ConValidationException_Responde400ConErroresPorCampo()
    {
        // Arrange
        var manejador = new ManejadorExcepcionesDominio();
        var contexto = CrearContexto("/api/v1/roles");
        var validacion = new ValidationException(
        [
            new ValidationFailure("Nombre", "El nombre es obligatorio.")
            {
                ErrorCode = "NOMBRE_REQUERIDO"
            }
        ]);

        // Act
        var manejada = await manejador.TryHandleAsync(contexto, validacion, CancellationToken.None);

        // Assert
        manejada.Should().BeTrue();
        contexto.Response.StatusCode.Should().Be(400);

        using var json = await LeerRespuestaAsync(contexto);
        json.RootElement.GetProperty("codigo").GetString().Should().Be("NOMBRE_REQUERIDO");
        json.RootElement.GetProperty("errors").TryGetProperty("Nombre", out _).Should().BeTrue();
    }

    [Fact]
    public async Task TryHandleAsync_ConExcepcionNoControlada_RetornaFalseParaDelegarEnProblemDetails500()
    {
        // Arrange
        var manejador = new ManejadorExcepcionesDominio();
        var contexto = CrearContexto("/api/v1/roles");

        // Act
        var manejada = await manejador.TryHandleAsync(
            contexto,
            new InvalidOperationException("Fallo interno"),
            CancellationToken.None);

        // Assert
        manejada.Should().BeFalse();
    }

    private static DefaultHttpContext CrearContexto(string ruta)
    {
        var contexto = new DefaultHttpContext();
        contexto.Request.Path = ruta;
        contexto.Response.Body = new MemoryStream();
        return contexto;
    }

    private static async Task<JsonDocument> LeerRespuestaAsync(HttpContext contexto)
    {
        contexto.Response.Body.Seek(0, SeekOrigin.Begin);
        using var lector = new StreamReader(contexto.Response.Body);
        return JsonDocument.Parse(await lector.ReadToEndAsync());
    }
}
