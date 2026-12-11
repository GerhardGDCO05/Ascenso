using Ascenso.Postulaciones.Application.Evaluaciones.Servicios;
using Ascenso.Postulaciones.Application.Tests.Dobles;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF08_Evaluaciones;

// RF-08 (HU 8.1 / RN-POS-05): Adaptador BloqueadorRubricaEvaluacionAdapter — delegación atómica en IRubricaRepository.
public sealed class BloqueadorRubricaEvaluacionAdapterTests
{
    private static readonly DateTimeOffset _fechaBloqueo =
        new(2026, 11, 25, 16, 0, 0, TimeSpan.Zero);

    private static BloqueadorRubricaEvaluacionAdapter CrearSut(
        IRubricaRepository? rubricaRepo = null,
        DateTimeOffset? ahora = null)
        => new(
            rubricaRepo ?? Substitute.For<IRubricaRepository>(),
            new FakeTimeProvider(ahora ?? _fechaBloqueo));

    // HU 8.1 (RF-08 / RN-POS-05 / C5): Bloquear por primera calificación invoca el bloqueo atómico en repositorio sin SaveChanges adicional.
    [Fact]
    public async Task BloquearPorPrimeraCalificacion_ConRubricaValida_InvocaBloqueoAtomicoConMotivoYUsuarioSistema()
    {
        // Arrange (Mock de salida en IRubricaRepository)
        using var cts = new CancellationTokenSource();
        var rubricaId = UuidV7.Nuevo();
        var rubricaRepo = Substitute.For<IRubricaRepository>();
        rubricaRepo
            .BloquearSiPublicadaAsync(
                rubricaId,
                MotivoBloqueoRubrica.PrimeraCalificacion,
                _fechaBloqueo,
                UsuarioSistema.Id,
                cts.Token)
            .Returns(true);
        var sut = CrearSut(rubricaRepo: rubricaRepo);

        // Act
        await sut.BloquearPorPrimeraCalificacionAsync(rubricaId, cts.Token);

        // Assert
        await rubricaRepo.Received(1).BloquearSiPublicadaAsync(
            rubricaId,
            MotivoBloqueoRubrica.PrimeraCalificacion,
            _fechaBloqueo,
            UsuarioSistema.Id,
            cts.Token);
    }

    // HU 8.1 (RF-08): Si el token está cancelado, propaga OperationCanceledException desde el repositorio.
    [Fact]
    public async Task BloquearPorPrimeraCalificacion_CuandoTokenEstaCancelado_PropagaCancelacion()
    {
        // Arrange (Stub que simula cancelación)
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var rubricaRepo = Substitute.For<IRubricaRepository>();
        rubricaRepo
            .BloquearSiPublicadaAsync(
                Arg.Any<Guid>(),
                Arg.Any<MotivoBloqueoRubrica>(),
                Arg.Any<DateTimeOffset>(),
                Arg.Any<Guid>(),
                Arg.Is<CancellationToken>(ct => ct.IsCancellationRequested))
            .Returns<Task<bool>>(_ => throw new OperationCanceledException(cts.Token));
        var sut = CrearSut(rubricaRepo: rubricaRepo);

        // Act
        var accion = () => sut.BloquearPorPrimeraCalificacionAsync(UuidV7.Nuevo(), cts.Token);

        // Assert
        await accion.Should().ThrowAsync<OperationCanceledException>();
    }
}
