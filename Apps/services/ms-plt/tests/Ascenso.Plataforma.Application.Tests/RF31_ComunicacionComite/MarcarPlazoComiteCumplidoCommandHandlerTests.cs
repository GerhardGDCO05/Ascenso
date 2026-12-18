using Ascenso.Plataforma.Application.Comunicaciones.Comandos.MarcarPlazoComiteCumplido;
using Ascenso.Plataforma.Application.Tests.RF31_ComunicacionComite.ObjectMothers;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Plataforma.Application.Tests.RF31_ComunicacionComite;

// RF-31 (HU 31.2): Cumplimiento individual de plazos por evaluación completada o desasignación por conflicto.
public sealed class MarcarPlazoComiteCumplidoCommandHandlerTests
{
    private static MarcarPlazoComiteCumplidoCommandHandler CrearSut(
        IPlazoVigiladoRepository? plazoRepo = null,
        IUnitOfWork? unitOfWork = null) =>
        new(
            plazoRepo ?? Substitute.For<IPlazoVigiladoRepository>(),
            unitOfWork ?? Substitute.For<IUnitOfWork>(),
            new FakeTimeProvider(ComunicacionAplicacionMother.FechaBaseUtc));

    // HU 31.2 (RF-31): Al completarse o desasignarse una asignación pendiente, marca el plazo como cumplido y persiste.
    [Fact]
    public async Task MarcarPlazoCumplido_CuandoPlazoExisteYPendiente_MarcaCumplidoYGuarda()
    {
        // Arrange
        var plazo = ComunicacionAplicacionMother.CrearPlazo(
            ComunicacionAplicacionMother.Asignacion1Id,
            ComunicacionAplicacionMother.EvaluadorAId,
            "EXP-001");
        var plazoRepo = Substitute.For<IPlazoVigiladoRepository>();
        plazoRepo.ObtenerPorClaveAsync(
                TipoPlazoVencimiento.EvaluacionComite,
                ComunicacionAplicacionMother.Asignacion1Id,
                ComunicacionAplicacionMother.EvaluadorAId,
                Arg.Any<CancellationToken>())
            .Returns(plazo);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(plazoRepo, uow);

        // Act
        var actualizado = await sut.EjecutarAsync(
            new MarcarPlazoComiteCumplidoCommand(ComunicacionAplicacionMother.Asignacion1Id, ComunicacionAplicacionMother.EvaluadorAId),
            CancellationToken.None);

        // Assert
        actualizado.Should().BeTrue();
        plazo.Cumplido.Should().BeTrue();
        plazo.FechaCumplimiento.Should().Be(ComunicacionAplicacionMother.FechaBaseUtc);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 31.2 (RF-31): Si el plazo no existe (asignación desconocida u orden invertido), es no-op sin error.
    [Fact]
    public async Task MarcarPlazoCumplido_CuandoNoExiste_EsNoOpYNoGuarda()
    {
        // Arrange
        var plazoRepo = Substitute.For<IPlazoVigiladoRepository>();
        plazoRepo.ObtenerPorClaveAsync(
                TipoPlazoVencimiento.EvaluacionComite,
                ComunicacionAplicacionMother.Asignacion1Id,
                ComunicacionAplicacionMother.EvaluadorAId,
                Arg.Any<CancellationToken>())
            .Returns((PlazoVigilado?)null);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(plazoRepo, uow);

        // Act
        var actualizado = await sut.EjecutarAsync(
            new MarcarPlazoComiteCumplidoCommand(ComunicacionAplicacionMother.Asignacion1Id, ComunicacionAplicacionMother.EvaluadorAId),
            CancellationToken.None);

        // Assert
        actualizado.Should().BeFalse();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 31.2 (RF-31): Si el plazo ya estaba cumplido o los IDs son vacíos, retorna false sin persistir.
    [Fact]
    public async Task MarcarPlazoCumplido_CuandoYaCumplido_NoVuelveAGuardar()
    {
        // Arrange
        var plazo = ComunicacionAplicacionMother.CrearPlazo(
            ComunicacionAplicacionMother.Asignacion1Id,
            ComunicacionAplicacionMother.EvaluadorAId,
            "EXP-001");
        plazo.MarcarCumplido(ComunicacionAplicacionMother.FechaBaseUtc);

        var plazoRepo = Substitute.For<IPlazoVigiladoRepository>();
        plazoRepo.ObtenerPorClaveAsync(
                TipoPlazoVencimiento.EvaluacionComite,
                ComunicacionAplicacionMother.Asignacion1Id,
                ComunicacionAplicacionMother.EvaluadorAId,
                Arg.Any<CancellationToken>())
            .Returns(plazo);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(plazoRepo, uow);

        // Act
        var actualizado = await sut.EjecutarAsync(
            new MarcarPlazoComiteCumplidoCommand(ComunicacionAplicacionMother.Asignacion1Id, ComunicacionAplicacionMother.EvaluadorAId),
            CancellationToken.None);

        // Assert
        actualizado.Should().BeFalse();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }
}
