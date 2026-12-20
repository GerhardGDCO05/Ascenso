using Ascenso.Postulaciones.Application.Consolidacion.Comandos.ConsolidarPostulacion;
using Ascenso.Postulaciones.Application.Consolidacion.Servicios;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Tests.Dobles;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Asignaciones.Entidades;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Consolidacion.ObjetosValor;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF09_Consolidacion;

// RF-09 (HU 9.1): ConsolidadorPostulacionEvaluacionAdapter — puente desde RF-08 hacia consolidación automática post-commit.
public sealed class ConsolidadorPostulacionEvaluacionAdapterTests
{
    private static readonly DateTimeOffset _ahora =
        new(2026, 11, 26, 16, 0, 0, TimeSpan.Zero);

    private static ConsolidadorPostulacionEvaluacionAdapter CrearSut(
        IResultadoConsolidadoRepository resultadoRepo,
        IConsultaDatosConsolidacionRepository consultaDatosRepo,
        IProveedorParametrosConsolidacion proveedorParametros,
        IUnitOfWork uow)
    {
        var handler = new ConsolidarPostulacionCommandHandler(
            Substitute.For<IUsuarioActual>(),
            resultadoRepo,
            consultaDatosRepo,
            proveedorParametros,
            uow,
            new ConsolidarPostulacionCommandValidator(),
            new FakeTimeProvider(_ahora));

        return new ConsolidadorPostulacionEvaluacionAdapter(handler);
    }

    // HU 9.1 (RF-09 / RF-08): El adaptador delega la consolidación automática con UsuarioSistema y propaga CancellationToken.
    [Fact]
    public async Task IntentarConsolidarAutomaticamente_AlDelegarDesdeEvaluacion_PersisteConUsuarioSistema()
    {
        // Arrange (Stubs de lectura + Mocks de escritura)
        using var cts = new CancellationTokenSource();
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var (a1, e1) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 80.00m);
        var (a2, e2) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 90.00m);

        var datosRepo = Substitute.For<IConsultaDatosConsolidacionRepository>();
        datosRepo.ListarAsignacionesVigentesPorPostulacionAsync(postulacionId, cts.Token).Returns([a1, a2]);
        datosRepo.ListarEvaluacionesDefinitivasPorPostulacionAsync(postulacionId, cts.Token).Returns([e1, e2]);
        datosRepo.ObtenerExcepcionEvaluadorUnicoPorPostulacionAsync(postulacionId, cts.Token)
            .Returns((AutorizacionExcepcionEvaluadorUnico?)null);

        var proveedorParametros = Substitute.For<IProveedorParametrosConsolidacion>();
        proveedorParametros.ObtenerParametrosAsync(convocatoriaId, e1.RubricaEvaluacionId, cts.Token)
            .Returns(ParametrosConsolidacion.PorDefecto);

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerParaActualizarPorPostulacionAsync(postulacionId, cts.Token)
            .Returns((ResultadoConsolidadoRanking?)null);

        ResultadoConsolidadoRanking? persistido = null;
        resultadoRepo.AgregarAsync(Arg.Do<ResultadoConsolidadoRanking>(r => persistido = r), cts.Token)
            .Returns(Task.CompletedTask);

        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(cts.Token).Returns(1);

        var sut = CrearSut(resultadoRepo, datosRepo, proveedorParametros, uow);

        // Act
        await sut.IntentarConsolidarAutomaticamenteAsync(postulacionId, cts.Token);

        // Assert
        persistido.Should().NotBeNull();
        persistido!.UsuarioCreacionId.Should().Be(UsuarioSistema.Id);
        persistido.PuntajeConsolidado.Should().Be(85.00m);
        await resultadoRepo.Received(1).AgregarAsync(persistido, cts.Token);
        await uow.Received(1).GuardarCambiosAsync(cts.Token);
    }

    // HU 9.1 (RF-09): Construir el adaptador con handler nulo lanza ArgumentNullException.
    [Fact]
    public void CrearAdaptador_ConHandlerNulo_LanzaArgumentNullException()
    {
        // Arrange & Act
        var accion = () => new ConsolidadorPostulacionEvaluacionAdapter(null!);

        // Assert
        accion.Should().Throw<ArgumentNullException>();
    }
}
