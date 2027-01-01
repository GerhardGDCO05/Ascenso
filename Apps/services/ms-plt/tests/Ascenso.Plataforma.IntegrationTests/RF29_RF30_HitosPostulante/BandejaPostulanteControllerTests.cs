using System.Net;
using System.Text.Json;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.IntegrationTests.Compartido;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Plataforma.IntegrationTests.RF29_RF30_HitosPostulante;

// RF-29 (HU-29A) y RN-PLT-01: el postulante o becario lee su bandeja sin 2FA; los roles internos lo siguen necesitando.
public sealed class BandejaPostulanteControllerTests
{
    private static readonly DateTimeOffset _ahora = new(2026, 12, 27, 15, 0, 0, TimeSpan.Zero);

    private static (PlataformaWebApplicationFactory Fabrica, INotificacionRepository Repositorio) CrearFabrica()
    {
        var repositorio = Substitute.For<INotificacionRepository>();
        var fabrica = PlataformaWebApplicationFactory.Crear(
            configurarServicios: servicios => PlataformaWebApplicationFactory.ReemplazarServicio(servicios, repositorio));
        return (fabrica, repositorio);
    }

    [Theory]
    [InlineData("POSTULANTE")]
    [InlineData("BECARIO")]
    public async Task ListarMias_RolExternoSin2Fa_Retorna200ConSusAvisos(string rol)
    {
        // Arrange
        var usuarioId = Guid.NewGuid();
        var (fabrica, repositorio) = CrearFabrica();
        await using var _ = fabrica;
        var aviso = Notificacion.CrearParaPostulante(
            Guid.NewGuid(), usuarioId, TipoHitoNotificacion.PostulacionRecibida, PrioridadNotificacion.Normal,
            "Recibimos tu postulación", "Tu postulación POS-1 fue recibida.", "Revisa el estado de tu postulación.",
            "/mis-postulaciones", Notificacion.EntidadTipoPostulacion, Guid.NewGuid(), Guid.NewGuid(), _ahora);
        repositorio.ListarPorUsuarioAsync(usuarioId, false, 1, 20, Arg.Any<CancellationToken>())
            .Returns(((IReadOnlyList<Notificacion>)[aviso], 1));
        using var cliente = PlataformaWebApplicationFactory.CrearClienteConClaims(fabrica, usuarioId, roles: [rol]);

        // Act
        var respuesta = await cliente.GetAsync("/api/v1/notificaciones/mias");

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        var raiz = json.RootElement.ToString();
        raiz.Should().Contain("POSTULACION_RECIBIDA").And.Contain("Revisa el estado de tu postulación.");
    }

    [Theory]
    [InlineData("")]
    [InlineData("COORDINADOR_PROGRAMA")]
    [InlineData("BECARIO,MIEMBRO_COMITE")]
    public async Task ListarMias_SinRolesORolInternoSin2Fa_Retorna401SegundoFactorRequerido(string rolesSeparados)
    {
        var roles = rolesSeparados.Split(',', StringSplitOptions.RemoveEmptyEntries);

        // Arrange
        var (fabrica, _) = CrearFabrica();
        await using var __ = fabrica;
        using var cliente = PlataformaWebApplicationFactory.CrearClienteConClaims(fabrica, Guid.NewGuid(), roles: roles);

        // Act
        var respuesta = await cliente.GetAsync("/api/v1/notificaciones/mias");

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await respuesta.Content.ReadAsStringAsync()).Should().Contain("SEGUNDO_FACTOR_REQUERIDO");
    }

    // RN-PLT-01: Un rol dinámico marcado con EXIGE_2FA exige TOTP en /api/v1/notificaciones/mias (401 sin amr:totp y 200 con amr:totp).
    [Fact]
    public async Task ListarMias_RolDinamicoConMarcaExige2Fa_Rechaza401SinTotpYAcepta200ConTotp()
    {
        // Arrange
        var usuarioId = Guid.NewGuid();
        var (fabrica, repositorio) = CrearFabrica();
        await using var _ = fabrica;
        repositorio.ListarPorUsuarioAsync(usuarioId, false, 1, 20, Arg.Any<CancellationToken>())
            .Returns(((IReadOnlyList<Notificacion>)[], 0));

        using var clienteSin2Fa = PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            usuarioId,
            roles: ["SUPERVISOR_BECAS", "EXIGE_2FA"]);
        using var clienteCon2Fa = PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            usuarioId,
            roles: ["SUPERVISOR_BECAS", "EXIGE_2FA"],
            claimsAdicionales: [new KeyValuePair<string, string>("amr", "totp")]);

        // Act
        var respSin2Fa = await clienteSin2Fa.GetAsync("/api/v1/notificaciones/mias");
        var respCon2Fa = await clienteCon2Fa.GetAsync("/api/v1/notificaciones/mias");

        // Assert
        respSin2Fa.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await respSin2Fa.Content.ReadAsStringAsync()).Should().Contain("SEGUNDO_FACTOR_REQUERIDO");
        respCon2Fa.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
