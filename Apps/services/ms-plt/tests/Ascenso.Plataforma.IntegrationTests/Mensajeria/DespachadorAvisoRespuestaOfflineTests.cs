using System.Text.RegularExpressions;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Application.Mensajeria.Interfaces;
using Ascenso.Plataforma.Domain.Mensajeria.Enums;
using Ascenso.Plataforma.Infrastructure.Adapters.Correo;
using FluentAssertions;
using Hangfire;
using Hangfire.Common;
using Hangfire.States;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Ascenso.Plataforma.IntegrationTests.Mensajeria;

public sealed class DespachadorAvisoRespuestaOfflineTests
{
    private static readonly DateTimeOffset _instanteUtc = new(2026, 12, 18, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task DespacharAsync_CuandoDestinatarioNoExisteOEstaInactivo_OmiteEnvioSinExcepcion()
    {
        // Arrange
        var solicitanteId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var resolvedor = Substitute.For<IResolvedorDestinatarioCorreo>();
        resolvedor.ResolverPorUsuarioIdAsync(solicitanteId, Arg.Any<CancellationToken>())
            .Returns(new DestinatarioCorreo(solicitanteId, "inactivo@ascenso.org", Activo: false));

        var correo = Substitute.For<IServicioCorreoElectronico>();
        var despachador = new DespachadorAvisoRespuestaOffline(
            resolvedor,
            correo,
            NullLogger<DespachadorAvisoRespuestaOffline>.Instance);

        var solicitud = new SolicitudAvisoRespuestaOffline(
            Guid.Parse("22222222-2222-2222-2222-222222222222"),
            solicitanteId,
            TipoReferenciaConsulta.Beca,
            Guid.Parse("33333333-3333-3333-3333-333333333333"),
            "https://portal.ascenso.edu/consultas/22222222-2222-2222-2222-222222222222",
            _instanteUtc);

        // Act
        await despachador.DespacharAsync(solicitud);

        // Assert
        await correo.DidNotReceiveWithAnyArgs().EnviarAsync(default!, default!, default!, default);
    }

    [Fact]
    public async Task DespacharAsync_CuandoHangfireEstaRegistrado_EncolaTrabajoSinEnviarEnLinea()
    {
        // Arrange
        var resolvedor = Substitute.For<IResolvedorDestinatarioCorreo>();
        var correo = Substitute.For<IServicioCorreoElectronico>();
        var hangfire = Substitute.For<IBackgroundJobClient>();
        var despachador = new DespachadorAvisoRespuestaOffline(
            resolvedor,
            correo,
            NullLogger<DespachadorAvisoRespuestaOffline>.Instance,
            hangfire);

        var solicitud = new SolicitudAvisoRespuestaOffline(
            Guid.Parse("44444444-4444-4444-4444-444444444444"),
            Guid.Parse("55555555-5555-5555-5555-555555555555"),
            TipoReferenciaConsulta.Postulacion,
            Guid.Parse("66666666-6666-6666-6666-666666666666"),
            "https://portal.ascenso.edu/consultas/44444444-4444-4444-4444-444444444444",
            _instanteUtc);

        // Act
        await despachador.DespacharAsync(solicitud);

        // Assert
        hangfire.Received(1).Create(Arg.Any<Job>(), Arg.Any<IState>());
        await correo.DidNotReceiveWithAnyArgs().EnviarAsync(default!, default!, default!, default);
    }

    // H-03: El aviso offline nunca expone UUIDs ni cadenas de 32 hex en asunto o cuerpo y apunta a /consultas sin ruta 404.
    [Fact]
    public async Task EnviarCorreoAsync_ConDestinatarioActivo_EnviaCuerpoConReferenciaCortaSinUuidNiEnlace404()
    {
        // Arrange
        var consultaId = Guid.Parse("22222222-2222-7222-8222-22224A91E210");
        var solicitanteId = Guid.Parse("11111111-1111-7111-8111-111111111111");
        var resolvedor = Substitute.For<IResolvedorDestinatarioCorreo>();
        resolvedor.ResolverPorUsuarioIdAsync(solicitanteId, Arg.Any<CancellationToken>())
            .Returns(new DestinatarioCorreo(solicitanteId, "becario@ascenso.org", Activo: true));

        string? asuntoEnviado = null;
        string? cuerpoEnviado = null;
        var correo = Substitute.For<IServicioCorreoElectronico>();
        correo.EnviarAsync(
                "becario@ascenso.org",
                Arg.Do<string>(a => asuntoEnviado = a),
                Arg.Do<string>(c => cuerpoEnviado = c),
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var despachador = new DespachadorAvisoRespuestaOffline(
            resolvedor,
            correo,
            NullLogger<DespachadorAvisoRespuestaOffline>.Instance);

        var solicitud = new SolicitudAvisoRespuestaOffline(
            consultaId,
            solicitanteId,
            TipoReferenciaConsulta.Beca,
            Guid.Parse("33333333-3333-7333-8333-333333333333"),
            $"https://portal.ascenso.edu/consultas/{consultaId:D}",
            _instanteUtc);

        // Act
        await despachador.EnviarCorreoAsync(solicitud);

        // Assert
        asuntoEnviado.Should().NotBeNull();
        cuerpoEnviado.Should().NotBeNull();
        cuerpoEnviado.Should().Contain("CON-4A91E210");
        cuerpoEnviado.Should().Contain("https://portal.ascenso.edu/consultas");
        cuerpoEnviado.Should().NotContain($"/consultas/{consultaId:D}");
        Regex.IsMatch(asuntoEnviado!, @"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}").Should().BeFalse();
        Regex.IsMatch(cuerpoEnviado!, @"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}").Should().BeFalse();
        Regex.IsMatch(cuerpoEnviado!, @"(?<![0-9a-fA-F])[0-9a-fA-F]{32}(?![0-9a-fA-F])").Should().BeFalse();
    }
}
