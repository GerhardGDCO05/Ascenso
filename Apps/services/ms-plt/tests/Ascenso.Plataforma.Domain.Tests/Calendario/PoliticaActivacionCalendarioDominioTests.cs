using Ascenso.Plataforma.Domain.Calendario.Agregados;
using Ascenso.Plataforma.Domain.Calendario.Servicios;
using Ascenso.Plataforma.Domain.Excepciones;
using FluentAssertions;

namespace Ascenso.Plataforma.Domain.Tests.Calendario;

public sealed class PoliticaActivacionCalendarioDominioTests
{
    private static readonly DateTimeOffset _fechaBaseUtc = new(2026, 1, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid _actorId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid _id1 = Guid.Parse("01950000-0000-7000-8000-000000003811");
    private static readonly Guid _id2 = Guid.Parse("01950000-0000-7000-8000-000000003812");
    private static readonly Guid _id3 = Guid.Parse("01950000-0000-7000-8000-000000003813");
    private static readonly Guid _id4 = Guid.Parse("01950000-0000-7000-8000-000000003814");

    [Fact]
    public void DeterminarSiguienteProgramadoElegible_ConVigenteYDosProgramados_DevuelveSiguienteInmediato()
    {
        var p1 = CrearVigente(_id1, "2026-1", 1, new DateOnly(2026, 1, 15), new DateOnly(2026, 7, 15));
        var p2 = CrearProgramado(_id2, "2026-2", 2, new DateOnly(2026, 6, 20), new DateOnly(2026, 12, 15));
        var p3 = CrearProgramado(_id3, "2027-1", 3, new DateOnly(2027, 1, 15), new DateOnly(2027, 7, 15));

        var (vigenteActual, siguiente) = PoliticaActivacionCalendario.DeterminarSiguienteProgramadoElegible([p3, p1, p2]);

        vigenteActual.Should().BeSameAs(p1);
        siguiente.Should().BeSameAs(p2);
    }

    [Fact]
    public void DeterminarSiguienteProgramadoElegible_SinVigenteNiFinalizado_DevuelveMenorOrdenSecuencia()
    {
        var p1 = CrearProgramado(_id1, "2026-1", 1, new DateOnly(2026, 1, 15), new DateOnly(2026, 7, 15));
        var p2 = CrearProgramado(_id2, "2026-2", 2, new DateOnly(2026, 6, 20), new DateOnly(2026, 12, 15));

        var (vigenteActual, siguiente) = PoliticaActivacionCalendario.DeterminarSiguienteProgramadoElegible([p2, p1]);

        vigenteActual.Should().BeNull();
        siguiente.Should().BeSameAs(p1);
    }

    [Fact]
    public void DeterminarSiguienteProgramadoElegible_SinVigenteConFinalizado_DevuelveSiguienteAlUltimoFinalizado()
    {
        var p1 = CrearFinalizado(_id1, "2025-2", 1, new DateOnly(2025, 7, 1), new DateOnly(2025, 12, 15));
        var p2 = CrearProgramado(_id2, "2026-1", 2, new DateOnly(2026, 1, 15), new DateOnly(2026, 7, 15));
        var p3 = CrearProgramado(_id3, "2026-2", 3, new DateOnly(2026, 6, 20), new DateOnly(2026, 12, 15));

        var (vigenteActual, siguiente) = PoliticaActivacionCalendario.DeterminarSiguienteProgramadoElegible([p3, p1, p2]);

        vigenteActual.Should().BeNull();
        siguiente.Should().BeSameAs(p2);
    }

    [Fact]
    public void DeterminarSiguienteProgramadoElegible_ConSoloVigenteSinSiguiente_DevuelveSiguienteNulo()
    {
        var p1 = CrearVigente(_id1, "2026-1", 1, new DateOnly(2026, 1, 15), new DateOnly(2026, 7, 15));

        var (vigenteActual, siguiente) = PoliticaActivacionCalendario.DeterminarSiguienteProgramadoElegible([p1]);

        vigenteActual.Should().BeSameAs(p1);
        siguiente.Should().BeNull();
    }

    [Fact]
    public void ValidarActivacionSecuencial_ConSiguienteInmediato_DevuelveVigenteSaliente()
    {
        var p1 = CrearVigente(_id1, "2026-1", 1, new DateOnly(2026, 1, 15), new DateOnly(2026, 7, 15));
        var p2 = CrearProgramado(_id2, "2026-2", 2, new DateOnly(2026, 6, 20), new DateOnly(2026, 12, 15));

        var saliente = PoliticaActivacionCalendario.ValidarActivacionSecuencial(p2, [p1, p2]);

        saliente.Should().BeSameAs(p1);
    }

    [Fact]
    public void ValidarActivacionSecuencial_AlSaltarPeriodoProgramadoIntermedio_LanzaTransicionPeriodoInvalida()
    {
        var p1 = CrearFinalizado(_id1, "2025-2", 1, new DateOnly(2025, 7, 1), new DateOnly(2025, 12, 15));
        var p2 = CrearVigente(_id2, "2026-1", 2, new DateOnly(2026, 1, 15), new DateOnly(2026, 7, 15));
        var p3 = CrearProgramado(_id3, "2026-2", 3, new DateOnly(2026, 6, 20), new DateOnly(2026, 12, 15));
        var p4 = CrearProgramado(_id4, "2027-1", 4, new DateOnly(2027, 1, 15), new DateOnly(2027, 7, 15));

        var accion = () => PoliticaActivacionCalendario.ValidarActivacionSecuencial(p4, [p1, p2, p3, p4]);

        var ex = accion.Should().Throw<TransicionPeriodoInvalidaException>().Which;
        ex.Codigo.Should().Be("TRANSICION_INVALIDA");
        ex.EstadoHttp.Should().Be(409);
    }

    [Fact]
    public void DeterminarSiguienteProgramadoElegible_ConProgramadoDeOrdenMenorAlVigente_IgnoraRezagoYEligeSiguienteMayor()
    {
        var pRezago = CrearProgramado(_id1, "2025-2", 1, new DateOnly(2025, 7, 1), new DateOnly(2025, 12, 15));
        var pVigente = CrearVigente(_id2, "2026-1", 2, new DateOnly(2026, 1, 15), new DateOnly(2026, 7, 15));
        var pSiguiente = CrearProgramado(_id3, "2026-2", 3, new DateOnly(2026, 6, 20), new DateOnly(2026, 12, 15));

        var (vigenteActual, elegible) = PoliticaActivacionCalendario.DeterminarSiguienteProgramadoElegible(
            [pRezago, pVigente, pSiguiente]);

        vigenteActual.Should().BeSameAs(pVigente);
        elegible.Should().BeSameAs(pSiguiente);
    }

    [Fact]
    public void ValidarActivacionSecuencial_ConProgramadoDeOrdenMenorAlVigente_LanzaTransicionPeriodoInvalida()
    {
        var pRezago = CrearProgramado(_id1, "2025-2", 1, new DateOnly(2025, 7, 1), new DateOnly(2025, 12, 15));
        var pVigente = CrearVigente(_id2, "2026-1", 2, new DateOnly(2026, 1, 15), new DateOnly(2026, 7, 15));
        var pSiguiente = CrearProgramado(_id3, "2026-2", 3, new DateOnly(2026, 6, 20), new DateOnly(2026, 12, 15));

        var accion = () => PoliticaActivacionCalendario.ValidarActivacionSecuencial(
            pRezago,
            [pRezago, pVigente, pSiguiente]);

        var ex = accion.Should().Throw<TransicionPeriodoInvalidaException>().Which;
        ex.Codigo.Should().Be("TRANSICION_INVALIDA");
        ex.EstadoHttp.Should().Be(409);
    }

    [Fact]
    public void ValidarActivacionSecuencial_AlReactivarPeriodoFinalizado_LanzaTransicionPeriodoInvalida()
    {
        var p1 = CrearFinalizado(_id1, "2025-2", 1, new DateOnly(2025, 7, 1), new DateOnly(2025, 12, 15));
        var p2 = CrearVigente(_id2, "2026-1", 2, new DateOnly(2026, 1, 15), new DateOnly(2026, 7, 15));

        var accion = () => PoliticaActivacionCalendario.ValidarActivacionSecuencial(p1, [p1, p2]);

        var ex = accion.Should().Throw<TransicionPeriodoInvalidaException>().Which;
        ex.Codigo.Should().Be("TRANSICION_INVALIDA");
        ex.EstadoHttp.Should().Be(409);
    }

    [Fact]
    public void ValidarActivacionSecuencial_AlReactivarPeriodoVigente_LanzaTransicionPeriodoInvalida()
    {
        var p1 = CrearVigente(_id1, "2026-1", 1, new DateOnly(2026, 1, 15), new DateOnly(2026, 7, 15));

        var accion = () => PoliticaActivacionCalendario.ValidarActivacionSecuencial(p1, [p1]);

        var ex = accion.Should().Throw<TransicionPeriodoInvalidaException>().Which;
        ex.Codigo.Should().Be("TRANSICION_INVALIDA");
        ex.EstadoHttp.Should().Be(409);
    }

    [Theory]
    [InlineData("2026-06-19", false, 0)]
    [InlineData("2026-06-20", true, 0)]
    [InlineData("2026-06-25", true, 5)]
    public void CalcularAlertaPreventiva_EvaluaBordesExactos(string fechaIso, bool alertaEsperada, int diasEsperados)
    {
        var siguiente = CrearProgramado(_id2, "2026-2", 2, new DateOnly(2026, 6, 20), new DateOnly(2026, 12, 15));
        var fechaLocal = DateOnly.ParseExact(fechaIso, "yyyy-MM-dd");

        var (requiereAlerta, dias) = PoliticaActivacionCalendario.CalcularAlertaPreventiva(siguiente, fechaLocal);

        requiereAlerta.Should().Be(alertaEsperada);
        dias.Should().Be(diasEsperados);
    }

    [Fact]
    public void CalcularAlertaPreventiva_SinSiguienteElegible_DevuelveFalseYCero()
    {
        var (requiereAlerta, dias) = PoliticaActivacionCalendario.CalcularAlertaPreventiva(null, new DateOnly(2026, 6, 25));

        requiereAlerta.Should().BeFalse();
        dias.Should().Be(0);
    }

    [Fact]
    public void RelojCalendarioInstitucional_UnSegundoAntesDeMedianocheCaracas_DevuelveDiaAnterior()
    {
        var instanteUtc = new DateTimeOffset(2026, 6, 20, 3, 59, 59, TimeSpan.Zero);

        var fechaLocal = RelojCalendarioInstitucional.ObtenerFechaLocalCaracas(instanteUtc);

        fechaLocal.Should().Be(new DateOnly(2026, 6, 19));
    }

    [Fact]
    public void RelojCalendarioInstitucional_ExactamenteMedianocheCaracas_DevuelveFechaInicio()
    {
        var instanteUtc = new DateTimeOffset(2026, 6, 20, 4, 0, 0, TimeSpan.Zero);

        var fechaLocal = RelojCalendarioInstitucional.ObtenerFechaLocalCaracas(instanteUtc);

        fechaLocal.Should().Be(new DateOnly(2026, 6, 20));
    }

    private static PeriodoAcademico CrearProgramado(
        Guid id,
        string codigo,
        int orden,
        DateOnly inicio,
        DateOnly fin)
        => PeriodoAcademico.Crear(id, codigo, $"Periodo {codigo}", orden, inicio, fin, _fechaBaseUtc, _actorId);

    private static PeriodoAcademico CrearVigente(
        Guid id,
        string codigo,
        int orden,
        DateOnly inicio,
        DateOnly fin)
    {
        var periodo = CrearProgramado(id, codigo, orden, inicio, fin);
        periodo.MarcarComoVigente(_fechaBaseUtc.AddDays(1), _actorId);
        return periodo;
    }

    private static PeriodoAcademico CrearFinalizado(
        Guid id,
        string codigo,
        int orden,
        DateOnly inicio,
        DateOnly fin)
    {
        var periodo = CrearVigente(id, codigo, orden, inicio, fin);
        periodo.MarcarComoFinalizado(_fechaBaseUtc.AddDays(100), _actorId);
        return periodo;
    }
}
