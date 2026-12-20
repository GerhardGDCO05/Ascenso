using Ascenso.Postulaciones.Application.Evaluaciones.Consultas.ObtenerEvaluacionesPostulacion;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Evaluaciones.Agregados;
using Ascenso.Postulaciones.Domain.Evaluaciones.ObjetosValor;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF08_Evaluaciones;

// RF-08 (HU 8.1): Caso de uso ObtenerEvaluacionesPostulacionQueryHandler — supervisión de definitivas excluyendo borradores.
public sealed class ObtenerEvaluacionesPostulacionQueryHandlerTests
{
    private static readonly DateTimeOffset _fechaBase = EvaluacionMother.FechaBase;

    private static ObtenerEvaluacionesPostulacionQueryHandler CrearSut(
        IEvaluacionRepository? evaluacionRepo = null)
        => new(
            evaluacionRepo ?? Substitute.For<IEvaluacionRepository>(),
            new ObtenerEvaluacionesPostulacionQueryValidator());

    // HU 8.1 (RF-08 / RN-POS-08): Supervisión retorna únicamente evaluaciones no borrador con identidad de evaluador y puntaje definitivo.
    [Fact]
    public async Task ObtenerEvaluacionesPostulacion_ConEnviadaYBorrador_RetornaSoloDefinitivas()
    {
        // Arrange (Stub devolviendo una evaluación definitiva y un borrador en curso)
        var programaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var eval1Id = UuidV7.Nuevo();
        var eval2Id = UuidV7.Nuevo();

        var comite = ComiteEvaluador.Crear(programaId, convocatoriaId, "Comité", UuidV7.Nuevo(), _fechaBase, coordinadorId);
        var m1 = comite.AgregarMiembro(eval1Id, TipoEvaluador.Externo, _fechaBase.AddDays(1), coordinadorId);
        var m2 = comite.AgregarMiembro(eval2Id, TipoEvaluador.Interno, _fechaBase.AddDays(1), coordinadorId);
        var a1 = Domain.Asignaciones.Agregados.AsignacionEvaluacion.Crear(comite, m1.Id, postulacionId, _fechaBase.AddDays(2), _fechaBase.AddDays(15), coordinadorId);
        var a2 = Domain.Asignaciones.Agregados.AsignacionEvaluacion.Crear(comite, m2.Id, postulacionId, _fechaBase.AddDays(2), _fechaBase.AddDays(15), coordinadorId);

        var rubrica = RubricaEvaluacion.Crear(programaId, convocatoriaId, "Rúbrica", _fechaBase, coordinadorId);
        var c1 = rubrica.AgregarCriterio("C1", "Desc", 100.00m, 0.00m, 20.00m, _fechaBase.AddMinutes(1), coordinadorId);
        rubrica.Publicar(_fechaBase.AddMinutes(2), coordinadorId);

        var enviada = Evaluacion.CrearBorrador(a1, rubrica, [new DatosCalificacionCriterio(c1.Id, 16.00m, null)], null, _fechaBase.AddDays(3), eval1Id);
        enviada.EnviarDefinitiva(rubrica, a1.FechaLimiteEvaluacion, _fechaBase.AddDays(4), eval1Id);
        var borrador = Evaluacion.CrearBorrador(a2, rubrica, [new DatosCalificacionCriterio(c1.Id, 12.00m, null)], null, _fechaBase.AddDays(3), eval2Id);

        var evaluacionRepo = Substitute.For<IEvaluacionRepository>();
        evaluacionRepo.ListarDefinitivasPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([enviada, borrador]);

        var sut = CrearSut(evaluacionRepo: evaluacionRepo);

        // Act
        var resultado = await sut.HandleAsync(
            new ObtenerEvaluacionesPostulacionQuery(postulacionId),
            CancellationToken.None);

        // Assert
        resultado.PostulacionId.Should().Be(postulacionId);
        resultado.Evaluaciones.Should().ContainSingle();
        resultado.Evaluaciones[0].Id.Should().Be(enviada.Id);
        resultado.Evaluaciones[0].Estado.Should().Be("ENVIADA_DEFINITIVA");
        resultado.Evaluaciones[0].EvaluadorId.Should().Be(eval1Id);
        resultado.Evaluaciones[0].PuntajeTotalPonderado.Should().Be(80.00m);
    }

    // HU 8.1 (RF-08): Un PostulacionId vacío falla con VALIDACION_FALLIDA sin consultar el repositorio.
    [Fact]
    public async Task ObtenerEvaluacionesPostulacion_ConPostulacionIdVacio_LanzaValidacionFallida()
    {
        // Arrange (Dummy de repositorio de evaluaciones)
        var evaluacionDummy = Substitute.For<IEvaluacionRepository>();
        var sut = CrearSut(evaluacionRepo: evaluacionDummy);

        // Act
        var accion = () => sut.HandleAsync(
            new ObtenerEvaluacionesPostulacionQuery(Guid.Empty),
            CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<ValidationException>()).Which;
        ex.Errors.Should().ContainSingle(e => e.ErrorCode == "VALIDACION_FALLIDA");
        evaluacionDummy.ReceivedCalls().Should().BeEmpty();
    }
}
