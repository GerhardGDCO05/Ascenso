using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Application.Tests.TestingApi;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;

namespace Ascenso.Postulaciones.Application.Tests.ConflictosInteres;

public sealed class ConsultasConflictosInteresAplicacionTests
{
    [Fact]
    public async Task Debe_MostrarSoloElConflictoPropio_Cuando_EvaluadorConsultaConflictosDeLaPostulacion()
    {
        var postulacionId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var conflictoA = ConflictoInteresMother.DeEvaluador(postulacionId: postulacionId, usuarioDeclaranteId: evaluadorA);
        var conflictoB = ConflictoInteresMother.DeEvaluador(postulacionId: postulacionId, usuarioDeclaranteId: evaluadorB);

        var escenario = new ConsultasConflictosInteresTestApi()
            .DadoEvaluadorAutenticado(evaluadorA)
            .DadoConflictosRegistrados(conflictoA, conflictoB);

        await escenario.CuandoConsultaPorPostulacionAsync(postulacionId);

        escenario.EntoncesRecibeConflictosDePostulacionEnOrden(conflictoA.Id);
    }

    [Fact]
    public async Task Debe_MostrarTodosLosConflictosOrdenadosPorFechaAsc_Cuando_CoordinadorConsultaLaPostulacion()
    {
        var postulacionId = UuidV7.Nuevo();
        var fechaBase = new DateTimeOffset(2026, 11, 25, 10, 0, 0, TimeSpan.Zero);
        var conflictoReciente = ConflictoInteresMother.DeEvaluador(
            postulacionId: postulacionId,
            fechaDeclaracion: fechaBase.AddHours(2));
        var conflictoAntiguo = ConflictoInteresMother.DeCoordinador(
            postulacionId: postulacionId,
            fechaDeclaracion: fechaBase);

        var escenario = new ConsultasConflictosInteresTestApi()
            .DadoCoordinadorAutenticado(UuidV7.Nuevo())
            .DadoConflictosRegistrados(conflictoReciente, conflictoAntiguo);

        await escenario.CuandoConsultaPorPostulacionAsync(postulacionId);

        escenario.EntoncesRecibeConflictosDePostulacionEnOrden(conflictoAntiguo.Id, conflictoReciente.Id);
    }

    [Fact]
    public async Task Debe_MostrarTodosLosConflictos_Cuando_DireccionConsultaLaPostulacion()
    {
        var postulacionId = UuidV7.Nuevo();
        var fechaBase = new DateTimeOffset(2026, 11, 25, 10, 0, 0, TimeSpan.Zero);
        var conflicto1 = ConflictoInteresMother.DeEvaluador(postulacionId: postulacionId, fechaDeclaracion: fechaBase);
        var conflicto2 = ConflictoInteresMother.DeCoordinador(postulacionId: postulacionId, fechaDeclaracion: fechaBase.AddMinutes(30));

        var escenario = new ConsultasConflictosInteresTestApi()
            .DadoDireccionAutenticada(UuidV7.Nuevo())
            .DadoConflictosRegistrados(conflicto1, conflicto2);

        await escenario.CuandoConsultaPorPostulacionAsync(postulacionId);

        escenario.EntoncesRecibeConflictosDePostulacionEnOrden(conflicto1.Id, conflicto2.Id);
    }

    [Fact]
    public async Task Debe_FiltrarPorConvocatoriaYEstadoSeguimientoEnOrdenFechaAsc_Cuando_CoordinadorConsultaAlertas()
    {
        var convocatoriaId = UuidV7.Nuevo();
        var otraConvocatoriaId = UuidV7.Nuevo();
        var fechaBase = new DateTimeOffset(2026, 11, 25, 10, 0, 0, TimeSpan.Zero);

        var pendiente = ConflictoInteresMother.ReemplazoPendiente(
            convocatoriaId: convocatoriaId,
            fechaDeclaracion: fechaBase);
        var reemplazado = ConflictoInteresMother.DeEvaluador(
            convocatoriaId: convocatoriaId,
            fechaDeclaracion: fechaBase.AddHours(1));
        var otraConv = ConflictoInteresMother.ReemplazoPendiente(
            convocatoriaId: otraConvocatoriaId,
            fechaDeclaracion: fechaBase.AddHours(2));

        var escenario = new ConsultasConflictosInteresTestApi()
            .DadoCoordinadorAutenticado(UuidV7.Nuevo())
            .DadoConflictosRegistrados(reemplazado, pendiente, otraConv);

        await escenario.CuandoListaConflictosAsync(
            convocatoriaId: convocatoriaId,
            estadoSeguimiento: EstadoSeguimientoConflictoInteres.ReemplazoPendiente);

        escenario.EntoncesRecibePaginaConTotalYOrden(
            totalEsperado: 1,
            paginaEsperada: 1,
            tamanoEsperado: 20,
            pendiente.Id);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public async Task Debe_RechazarConValidacionFallida_Cuando_PaginacionEsInvalida(int pagina, int tamano)
    {
        var escenario = new ConsultasConflictosInteresTestApi()
            .DadoCoordinadorAutenticado(UuidV7.Nuevo());

        await escenario.CuandoListaConflictosAsync(pagina: pagina, tamano: tamano);

        escenario.EntoncesFallaValidacionConCodigo("VALIDACION_FALLIDA");
    }
}
