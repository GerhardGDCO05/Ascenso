using System.Net;
using System.Text.Json;
using Ascenso.Plataforma.IntegrationTests.Compartido;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;

namespace Ascenso.Plataforma.IntegrationTests.Controllers;

public sealed class SwaggerApiTests : IClassFixture<PlataformaWebApplicationFactory>
{
    private readonly PlataformaWebApplicationFactory _fabricaBase;

    public SwaggerApiTests(PlataformaWebApplicationFactory fabricaBase)
    {
        _fabricaBase = fabricaBase;
    }

    [Fact]
    public async Task GetSwaggerJson_EnDevelopment_Retorna200OkConRutasYEsquemasRbacEUsuariosV1()
    {
        // Arrange
        using var fabrica = _fabricaBase.WithWebHostBuilder(constructor =>
        {
            constructor.UseEnvironment("Development");
        });
        using var cliente = fabrica.CreateClient();

        // Act
        var respuesta = await cliente.GetAsync("/swagger/v1/swagger.json");

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("info").GetProperty("title").GetString()
            .Should().Be("Ascenso Plataforma API");

        var paths = documento.RootElement.GetProperty("paths");
        paths.TryGetProperty("/api/v1/permisos", out _).Should().BeTrue();
        paths.TryGetProperty("/api/v1/roles", out _).Should().BeTrue();
        paths.TryGetProperty("/api/v1/roles/{rolId}", out _).Should().BeTrue();
        paths.TryGetProperty("/api/v1/usuarios-internos", out _).Should().BeTrue();
        paths.TryGetProperty("/api/v1/usuarios-internos/{usuarioId}", out _).Should().BeTrue();
        paths.TryGetProperty("/api/v1/usuarios-internos/{usuarioId}/asignaciones", out _).Should().BeTrue();
        paths.TryGetProperty("/api/v1/usuarios-internos/{usuarioId}/desactivar", out _).Should().BeTrue();
        paths.TryGetProperty("/api/v1/usuarios-internos/{usuarioId}/activar", out _).Should().BeTrue();
        paths.TryGetProperty("/api/v1/consultas", out _).Should().BeTrue();
        paths.TryGetProperty("/api/v1/consultas/mias", out _).Should().BeTrue();
        paths.TryGetProperty("/api/v1/consultas/{consultaId}", out _).Should().BeTrue();
        paths.TryGetProperty("/api/v1/consultas/{consultaId}/mensajes", out _).Should().BeTrue();
        paths.TryGetProperty("/api/v1/equipo/consultas", out _).Should().BeTrue();
        paths.TryGetProperty("/api/v1/equipo/consultas/{consultaId}", out _).Should().BeTrue();
        paths.TryGetProperty("/api/v1/equipo/consultas/{consultaId}/respuestas", out _).Should().BeTrue();
        paths.TryGetProperty("/api/v1/equipo/consultas/{consultaId}/cerrar", out _).Should().BeTrue();
        paths.TryGetProperty("/api/v1/periodos-academicos", out _).Should().BeTrue();
        paths.TryGetProperty("/api/v1/periodos-academicos/actual", out _).Should().BeTrue();
        paths.TryGetProperty("/api/v1/periodos-academicos/estado-activacion", out _).Should().BeTrue();
        paths.TryGetProperty("/api/v1/periodos-academicos/{periodoAcademicoId}", out _).Should().BeTrue();
        paths.TryGetProperty("/api/v1/periodos-academicos/{periodoAcademicoId}/activar", out _).Should().BeTrue();
        paths.TryGetProperty("/internal/v1/periodos-academicos/actual", out _).Should().BeTrue();
        paths.TryGetProperty("/internal/v1/periodos-academicos/{periodoAcademicoId}", out _).Should().BeTrue();

        var schemas = documento.RootElement.GetProperty("components").GetProperty("schemas");
        schemas.TryGetProperty("CrearRolRequest", out _).Should().BeTrue();
        schemas.TryGetProperty("ActualizarRolRequest", out _).Should().BeTrue();
        schemas.TryGetProperty("RolDto", out _).Should().BeTrue();
        schemas.TryGetProperty("PermisoDto", out _).Should().BeTrue();
        schemas.TryGetProperty("RegistrarUsuarioInternoRequest", out _).Should().BeTrue();
        schemas.TryGetProperty("ActualizarAsignacionesUsuarioRequest", out _).Should().BeTrue();
        schemas.TryGetProperty("DesactivarUsuarioInternoRequest", out _).Should().BeTrue();
        schemas.TryGetProperty("UsuarioInternoDto", out _).Should().BeTrue();
        schemas.TryGetProperty("ConsultaBandejaEquipoDto", out _).Should().BeTrue();
        schemas.TryGetProperty("ConsultaDetalleEquipoDto", out _).Should().BeTrue();
        schemas.TryGetProperty("ResponderConsultaEquipoSolicitud", out _).Should().BeTrue();
        schemas.TryGetProperty("CerrarConsultaSolicitud", out _).Should().BeTrue();
        schemas.TryGetProperty("CrearPeriodoAcademicoRequest", out _).Should().BeTrue();
        schemas.TryGetProperty("ActualizarPeriodoAcademicoRequest", out _).Should().BeTrue();
        schemas.TryGetProperty("ActivarPeriodoAcademicoRequest", out _).Should().BeTrue();
        schemas.TryGetProperty("EstadoActivacionCalendarioDto", out _).Should().BeTrue();
        schemas.TryGetProperty("ResultadoActivacionPeriodoDto", out _).Should().BeTrue();
        schemas.TryGetProperty("PeriodoAcademicoDto", out _).Should().BeTrue();
        schemas.TryGetProperty("PeriodoAcademicoInternoDto", out _).Should().BeTrue();
    }
}
