using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;
using Ascenso.Programas.Domain.Programas.Agregados;
using Ascenso.Programas.Domain.Programas.Entidades;
using Ascenso.Programas.Domain.Programas.ObjetosValor;
using FluentAssertions;

namespace Ascenso.Programas.Domain.Tests.Programas;

public sealed class CalendarioYPlanDesembolsoDomainTests
{
    private static readonly Guid _actorId = Guid.Parse("01966000-0000-7000-8000-000000000901");
    private static readonly Guid _periodoId = Guid.Parse("01966000-0000-7000-8000-000000000902");
    private static readonly DateTimeOffset _ahoraFijo = new(2026, 6, 15, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(FrecuenciaDesembolso.Mensual, "MENSUAL")]
    [InlineData(FrecuenciaDesembolso.Semestral, "SEMESTRAL")]
    public void Debe_SerializarFrecuenciaDesembolso_EnMayusculas(FrecuenciaDesembolso valor, string esperado)
    {
        valor.ACodigo().Should().Be(esperado);
        CodigoEnum.DesdeCodigo<FrecuenciaDesembolso>(esperado).Should().Be(valor);
    }

    [Theory]
    [InlineData(DestinatarioPago.Becario, "BECARIO")]
    [InlineData(DestinatarioPago.Institucion, "INSTITUCION")]
    public void Debe_SerializarDestinatarioPago_EnMayusculas(DestinatarioPago valor, string esperado)
    {
        valor.ACodigo().Should().Be(esperado);
        CodigoEnum.DesdeCodigo<DestinatarioPago>(esperado).Should().Be(valor);
    }

    [Fact]
    public void Debe_CrearYActualizarCalendarioAcademico_EnProgramaOperativo()
    {
        var programa = CrearProgramaActivo();

        var calendario = programa.ConfigurarCalendarioAcademico(
            _periodoId,
            new DateOnly(2027, 6, 15),
            new DateOnly(2027, 6, 20),
            new DateOnly(2027, 6, 30),
            true,
            _actorId,
            _ahoraFijo);

        calendario.ProgramaBecaId.Should().Be(programa.Id);
        calendario.PeriodoAcademicoId.Should().Be(_periodoId);
        calendario.FechaLimiteReporteAcademico.Should().Be(new DateOnly(2027, 6, 15));
        calendario.VentanaRenovacionInicio.Should().Be(new DateOnly(2027, 6, 20));
        calendario.VentanaRenovacionFin.Should().Be(new DateOnly(2027, 6, 30));
        calendario.Activo.Should().BeTrue();
        programa.CalendariosAcademicos.Should().ContainSingle();

        var actualizado = programa.ConfigurarCalendarioAcademico(
            _periodoId,
            new DateOnly(2027, 6, 18),
            null,
            null,
            false,
            _actorId,
            _ahoraFijo.AddHours(1));

        actualizado.Id.Should().Be(calendario.Id);
        actualizado.FechaLimiteReporteAcademico.Should().Be(new DateOnly(2027, 6, 18));
        actualizado.VentanaRenovacionInicio.Should().BeNull();
        actualizado.VentanaRenovacionFin.Should().BeNull();
        actualizado.Activo.Should().BeFalse();
        programa.CalendariosAcademicos.Should().ContainSingle();
    }

    [Fact]
    public void Debe_RechazarCalendarioAcademico_ConFechasInvalidasOProgramaCerrado()
    {
        var programa = CrearProgramaActivo();

        Action fechaVacia = () => programa.ConfigurarCalendarioAcademico(
            _periodoId,
            default,
            null,
            null,
            true,
            _actorId,
            _ahoraFijo);
        fechaVacia.Should().Throw<CalendarioAcademicoInvalidoException>();

        Action ventanaIncompleta = () => programa.ConfigurarCalendarioAcademico(
            _periodoId,
            new DateOnly(2027, 6, 15),
            new DateOnly(2027, 6, 20),
            null,
            true,
            _actorId,
            _ahoraFijo);
        ventanaIncompleta.Should().Throw<CalendarioAcademicoInvalidoException>();

        Action ventanaInvertida = () => programa.ConfigurarCalendarioAcademico(
            _periodoId,
            new DateOnly(2027, 6, 15),
            new DateOnly(2027, 6, 30),
            new DateOnly(2027, 6, 20),
            true,
            _actorId,
            _ahoraFijo);
        ventanaInvertida.Should().Throw<CalendarioAcademicoInvalidoException>();

        programa.CerrarPeriodo(_periodoId.ToString("D"), "Cierre definitivo", true, _actorId, _ahoraFijo);

        Action programaCerrado = () => programa.ConfigurarCalendarioAcademico(
            _periodoId,
            new DateOnly(2027, 6, 15),
            null,
            null,
            true,
            _actorId,
            _ahoraFijo);
        programaCerrado.Should().Throw<EstadoProgramaInvalidoParaOperacionException>();
    }

    [Fact]
    public void Debe_CrearYActualizarPlanDesembolsos_ReconciliandoCuotasInPlaceSinDuplicarNumeros()
    {
        var programa = CrearProgramaActivo();

        var planInicial = programa.ConfigurarPlanDesembolsos(
            _periodoId,
            FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Becario,
            new DateOnly(2027, 1, 1),
            new DateOnly(2027, 6, 30),
            [
                new DefinicionCuotaPlanDesembolso(1, new DateOnly(2027, 2, 1), 100.00m),
                new DefinicionCuotaPlanDesembolso(2, new DateOnly(2027, 3, 1), 100.00m),
                new DefinicionCuotaPlanDesembolso(3, new DateOnly(2027, 4, 1), 100.00m)
            ],
            true,
            _actorId,
            _ahoraFijo);

        planInicial.Cuotas.Should().HaveCount(3);
        var idCuota1 = planInicial.Cuotas.Single(c => c.NumeroCuota == 1).Id;
        var idCuota2 = planInicial.Cuotas.Single(c => c.NumeroCuota == 2).Id;

        // Actualizar reduciendo a 2 cuotas debe conservar IDs de cuotas 1 y 2 y eliminar la 3.
        var planReducido = programa.ConfigurarPlanDesembolsos(
            _periodoId,
            FrecuenciaDesembolso.Semestral,
            DestinatarioPago.Institucion,
            new DateOnly(2027, 1, 1),
            new DateOnly(2027, 6, 30),
            [
                new DefinicionCuotaPlanDesembolso(1, new DateOnly(2027, 2, 15), 250.50m),
                new DefinicionCuotaPlanDesembolso(2, new DateOnly(2027, 5, 15), 250.50m)
            ],
            true,
            _actorId,
            _ahoraFijo.AddHours(1));

        planReducido.Id.Should().Be(planInicial.Id);
        planReducido.Frecuencia.Should().Be(FrecuenciaDesembolso.Semestral);
        planReducido.Destinatario.Should().Be(DestinatarioPago.Institucion);
        planReducido.Cuotas.Should().HaveCount(2);
        planReducido.Cuotas.Single(c => c.NumeroCuota == 1).Id.Should().Be(idCuota1);
        planReducido.Cuotas.Single(c => c.NumeroCuota == 1).Monto.Should().Be(250.50m);
        planReducido.Cuotas.Single(c => c.NumeroCuota == 2).Id.Should().Be(idCuota2);

        // Actualizar ampliando a 3 cuotas agrega la 3 sin chocar con 1 y 2.
        var planAmpliado = programa.ConfigurarPlanDesembolsos(
            _periodoId,
            FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Becario,
            new DateOnly(2027, 1, 1),
            new DateOnly(2027, 6, 30),
            [
                new DefinicionCuotaPlanDesembolso(1, new DateOnly(2027, 1, 15), 150.00m),
                new DefinicionCuotaPlanDesembolso(2, new DateOnly(2027, 3, 15), 150.00m),
                new DefinicionCuotaPlanDesembolso(3, new DateOnly(2027, 5, 15), 150.00m)
            ],
            true,
            _actorId,
            _ahoraFijo.AddHours(2));

        planAmpliado.Cuotas.Should().HaveCount(3);
        planAmpliado.Cuotas.Single(c => c.NumeroCuota == 1).Id.Should().Be(idCuota1);
        planAmpliado.Cuotas.Single(c => c.NumeroCuota == 2).Id.Should().Be(idCuota2);
        planAmpliado.Cuotas.Single(c => c.NumeroCuota == 3).Monto.Should().Be(150.00m);
    }

    [Fact]
    public void Debe_RechazarPlanDesembolsos_ConInvariantesInvalidas()
    {
        var programa = CrearProgramaActivo();

        Action rangoInvertido = () => programa.ConfigurarPlanDesembolsos(
            _periodoId,
            FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Becario,
            new DateOnly(2027, 6, 30),
            new DateOnly(2027, 1, 1),
            [new DefinicionCuotaPlanDesembolso(1, new DateOnly(2027, 2, 1), 100.00m)],
            true,
            _actorId,
            _ahoraFijo);
        rangoInvertido.Should().Throw<PlanDesembolsosInvalidoException>();

        Action cuotasVacias = () => programa.ConfigurarPlanDesembolsos(
            _periodoId,
            FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Becario,
            new DateOnly(2027, 1, 1),
            new DateOnly(2027, 6, 30),
            [],
            true,
            _actorId,
            _ahoraFijo);
        cuotasVacias.Should().Throw<PlanDesembolsosInvalidoException>();

        Action numeracionNoConsecutiva = () => programa.ConfigurarPlanDesembolsos(
            _periodoId,
            FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Becario,
            new DateOnly(2027, 1, 1),
            new DateOnly(2027, 6, 30),
            [
                new DefinicionCuotaPlanDesembolso(1, new DateOnly(2027, 2, 1), 100.00m),
                new DefinicionCuotaPlanDesembolso(3, new DateOnly(2027, 3, 1), 100.00m)
            ],
            true,
            _actorId,
            _ahoraFijo);
        numeracionNoConsecutiva.Should().Throw<PlanDesembolsosInvalidoException>();

        Action fechaFueraDeRango = () => programa.ConfigurarPlanDesembolsos(
            _periodoId,
            FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Becario,
            new DateOnly(2027, 1, 1),
            new DateOnly(2027, 6, 30),
            [new DefinicionCuotaPlanDesembolso(1, new DateOnly(2027, 7, 1), 100.00m)],
            true,
            _actorId,
            _ahoraFijo);
        fechaFueraDeRango.Should().Throw<PlanDesembolsosInvalidoException>();

        Action ordenCronologicoInvalido = () => programa.ConfigurarPlanDesembolsos(
            _periodoId,
            FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Becario,
            new DateOnly(2027, 1, 1),
            new DateOnly(2027, 6, 30),
            [
                new DefinicionCuotaPlanDesembolso(1, new DateOnly(2027, 3, 1), 100.00m),
                new DefinicionCuotaPlanDesembolso(2, new DateOnly(2027, 2, 1), 100.00m)
            ],
            true,
            _actorId,
            _ahoraFijo);
        ordenCronologicoInvalido.Should().Throw<PlanDesembolsosInvalidoException>();

        Action montoTresDecimales = () => programa.ConfigurarPlanDesembolsos(
            _periodoId,
            FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Becario,
            new DateOnly(2027, 1, 1),
            new DateOnly(2027, 6, 30),
            [new DefinicionCuotaPlanDesembolso(1, new DateOnly(2027, 2, 1), 100.123m)],
            true,
            _actorId,
            _ahoraFijo);
        montoTresDecimales.Should().Throw<PlanDesembolsosInvalidoException>();

        Action montoCero = () => programa.ConfigurarPlanDesembolsos(
            _periodoId,
            FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Becario,
            new DateOnly(2027, 1, 1),
            new DateOnly(2027, 6, 30),
            [new DefinicionCuotaPlanDesembolso(1, new DateOnly(2027, 2, 1), 0.00m)],
            true,
            _actorId,
            _ahoraFijo);
        montoCero.Should().Throw<PlanDesembolsosInvalidoException>();
    }

    [Fact]
    public void Debe_ValidarPeriodoSiguienteYMetadatosDeRenovacionEnDominio()
    {
        var programa = CrearProgramaActivo();
        var siguienteId = Guid.Parse("01966000-0000-7000-8000-000000000909");

        var cal = programa.ConfigurarCalendarioAcademico(
            _periodoId,
            new DateOnly(2027, 6, 15),
            new DateOnly(2027, 6, 20),
            new DateOnly(2027, 6, 30),
            true,
            _actorId,
            _ahoraFijo,
            siguienteId);
        cal.PeriodoSiguienteId.Should().Be(siguienteId);

        Action mismoPeriodo = () => programa.ConfigurarCalendarioAcademico(
            _periodoId,
            new DateOnly(2027, 6, 15),
            null,
            null,
            true,
            _actorId,
            _ahoraFijo,
            _periodoId);
        mismoPeriodo.Should().Throw<CalendarioAcademicoInvalidoException>();

        var costoId = Guid.Parse("01966000-0000-7000-8000-000000000910");
        var plan = programa.ConfigurarPlanDesembolsos(
            _periodoId,
            FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Becario,
            new DateOnly(2027, 1, 1),
            new DateOnly(2027, 6, 30),
            [new DefinicionCuotaPlanDesembolso(1, new DateOnly(2027, 2, 1), 500.00m)],
            true,
            _actorId,
            _ahoraFijo,
            costoId,
            true,
            "https://ascenso.edu/plantillas/compromiso-v2.pdf");
        plan.CostoMatriculaReferenciaId.Should().Be(costoId);
        plan.RequiereNuevaFirma.Should().BeTrue();
        plan.UrlPlantillaCompromiso.Should().Be("https://ascenso.edu/plantillas/compromiso-v2.pdf");

        var sinCompromiso = ProgramaBeca.Crear(
            "BECA-NOCOMP",
            "Sin Compromiso",
            "Programa sin firma",
            new PoliticaCobertura(ModalidadCobertura.MontoFijo, 0.00m, 500.00m, "USD"),
            5,
            4,
            _periodoId.ToString("D"),
            new DateOnly(2026, 1, 1),
            new DateOnly(2028, 12, 31),
            false,
            requiereCompromisoFirmado: false,
            null,
            _actorId,
            _ahoraFijo);

        Action nuevaFirmaSinCompromiso = () => sinCompromiso.ConfigurarPlanDesembolsos(
            _periodoId,
            FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Becario,
            new DateOnly(2027, 1, 1),
            new DateOnly(2027, 6, 30),
            [new DefinicionCuotaPlanDesembolso(1, new DateOnly(2027, 2, 1), 500.00m)],
            true,
            _actorId,
            _ahoraFijo,
            costoId,
            requiereNuevaFirma: true,
            null);
        nuevaFirmaSinCompromiso.Should().Throw<PlanDesembolsosInvalidoException>();
    }

    private static ProgramaBeca CrearProgramaActivo()
    {
        var programa = ProgramaBeca.Crear(
            "BECA-CAL",
            "Beca Calendario",
            "Programa de prueba",
            new PoliticaCobertura(ModalidadCobertura.MontoFijo, 0.00m, 500.00m, "USD"),
            10,
            6,
            _periodoId.ToString("D"),
            new DateOnly(2026, 1, 1),
            new DateOnly(2028, 12, 31),
            false,
            true,
            null,
            _actorId,
            _ahoraFijo);

        programa.AsignarFondoDonante(Guid.NewGuid(), _periodoId.ToString("D"), 5000.00m, _actorId, _ahoraFijo);
        programa.ConfigurarElegibilidadYPermanencia(
            new CriteriosElegibilidadPrograma(14.00m, 17, 26, 1500.00m, [Guid.NewGuid()], [Guid.NewGuid()]),
            new CondicionesPermanencia(14.00m, 4, 1, 10, FrecuenciaReporteAcademico.Semestral, ConsecuenciaIncumplimiento.Suspension, 0.50m, 2, false),
            todasLasUniversidadesTienenConvenioVigente: true,
            todasLasCarrerasSonElegibles: true,
            _actorId,
            _ahoraFijo);
        programa.Activar(_actorId, _ahoraFijo);

        return programa;
    }
}
