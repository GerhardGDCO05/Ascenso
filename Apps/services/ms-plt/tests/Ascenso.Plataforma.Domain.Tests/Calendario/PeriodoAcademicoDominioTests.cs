using Ascenso.Plataforma.Domain.Calendario.Agregados;
using Ascenso.Plataforma.Domain.Calendario.Enums;
using Ascenso.Plataforma.Domain.Calendario.Eventos;
using Ascenso.Plataforma.Domain.Excepciones;
using FluentAssertions;

namespace Ascenso.Plataforma.Domain.Tests.Calendario;

public sealed class PeriodoAcademicoDominioTests
{
    private static readonly DateTimeOffset _instanteCreacionUtc = new(2026, 1, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _instanteModificacionUtc = new(2026, 1, 15, 14, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _instanteCierreUtc = new(2026, 7, 20, 18, 0, 0, TimeSpan.Zero);
    private static readonly Guid _periodoId = Guid.Parse("01950000-0000-7000-8000-000000003801");
    private static readonly Guid _actorId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid _otroActorId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly DateOnly _inicioBase = new(2026, 1, 15);
    private static readonly DateOnly _finBase = new(2026, 7, 15);

    [Fact]
    public void Crear_ConDatosValidos_IniciaProgramadoNormalizandoCodigoYConEvento()
    {
        var periodo = PeriodoAcademico.Crear(
            _periodoId,
            "  2026-i  ",
            "  Primer Semestre 2026  ",
            1,
            _inicioBase,
            _finBase,
            _instanteCreacionUtc,
            _actorId);

        periodo.Id.Should().Be(_periodoId);
        periodo.Codigo.Should().Be("2026-I");
        periodo.Nombre.Should().Be("Primer Semestre 2026");
        periodo.OrdenSecuencia.Should().Be(1);
        periodo.FechaInicio.Should().Be(new DateOnly(2026, 1, 15));
        periodo.FechaFin.Should().Be(new DateOnly(2026, 7, 15));
        periodo.Estado.Should().Be(EstadoPeriodo.Programado);
        periodo.EsActual.Should().BeFalse();
        periodo.MotivoUltimaExtension.Should().BeNull();
        periodo.Version.Should().Be(1);
        periodo.FechaCreacion.Should().Be(_instanteCreacionUtc);
        periodo.UsuarioCreacionId.Should().Be(_actorId);

        periodo.EventosDominio.Should().ContainSingle()
            .Which.Should().BeOfType<PeriodoAcademicoCreadoEvento>()
            .Which.Should().Match<PeriodoAcademicoCreadoEvento>(e =>
                e.PeriodoAcademicoId == _periodoId
                && e.Codigo == "2026-I"
                && e.Nombre == "Primer Semestre 2026"
                && e.OrdenSecuencia == 1
                && e.FechaInicio == _inicioBase
                && e.FechaFin == _finBase
                && e.Estado == EstadoPeriodo.Programado
                && !e.EsActual
                && e.UsuarioActorId == _actorId
                && e.FechaUtc == _instanteCreacionUtc);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(31)]
    [InlineData(32)]
    public void Crear_ConCodigoEnLimitePermitido_AceptaLongitud(int longitud)
    {
        var codigo = new string('A', longitud);

        var periodo = PeriodoAcademico.Crear(
            _periodoId,
            codigo,
            "Periodo",
            1,
            _inicioBase,
            _finBase,
            _instanteCreacionUtc,
            _actorId);

        periodo.Codigo.Length.Should().Be(longitud);
    }

    [Fact]
    public void Crear_ConCodigoDe33Caracteres_RechazaConArgumentException()
    {
        var codigo = new string('A', 33);

        var accion = () => PeriodoAcademico.Crear(
            _periodoId,
            codigo,
            "Periodo",
            1,
            _inicioBase,
            _finBase,
            _instanteCreacionUtc,
            _actorId);

        accion.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Crear_ConCodigoVacio_RechazaConArgumentException(string codigo)
    {
        var accion = () => PeriodoAcademico.Crear(
            _periodoId,
            codigo,
            "Periodo",
            1,
            _inicioBase,
            _finBase,
            _instanteCreacionUtc,
            _actorId);

        accion.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(119)]
    [InlineData(120)]
    public void Crear_ConNombreEnLimitePermitido_AceptaLongitud(int longitud)
    {
        var nombre = new string('N', longitud);

        var periodo = PeriodoAcademico.Crear(
            _periodoId,
            "2026-1",
            nombre,
            1,
            _inicioBase,
            _finBase,
            _instanteCreacionUtc,
            _actorId);

        periodo.Nombre.Length.Should().Be(longitud);
    }

    [Fact]
    public void Crear_ConNombreDe121Caracteres_RechazaConArgumentException()
    {
        var nombre = new string('N', 121);

        var accion = () => PeriodoAcademico.Crear(
            _periodoId,
            "2026-1",
            nombre,
            1,
            _inicioBase,
            _finBase,
            _instanteCreacionUtc,
            _actorId);

        accion.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void Crear_ConOrdenSecuenciaNoPositivo_RechazaConArgumentException(int ordenSecuencia)
    {
        var accion = () => PeriodoAcademico.Crear(
            _periodoId,
            "2026-1",
            "Periodo",
            ordenSecuencia,
            _inicioBase,
            _finBase,
            _instanteCreacionUtc,
            _actorId);

        accion.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Crear_ConCaracterDeControlEnCodigo_RechazaConArgumentException()
    {
        var accion = () => PeriodoAcademico.Crear(
            _periodoId,
            "2026\t1",
            "Periodo",
            1,
            _inicioBase,
            _finBase,
            _instanteCreacionUtc,
            _actorId);

        accion.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Crear_ConFechaFinUnDiaDespuesDeInicio_EsValido()
    {
        var periodo = PeriodoAcademico.Crear(
            _periodoId,
            "2026-1",
            "Periodo mínimo",
            1,
            new DateOnly(2026, 1, 15),
            new DateOnly(2026, 1, 16),
            _instanteCreacionUtc,
            _actorId);

        periodo.FechaFin.Should().Be(new DateOnly(2026, 1, 16));
    }

    [Fact]
    public void Crear_ConFechaInicioIgualAFechaFin_RechazaConRangoFechasPeriodoInvalido()
    {
        var accion = () => PeriodoAcademico.Crear(
            _periodoId,
            "2026-1",
            "Periodo inválido",
            1,
            _inicioBase,
            _inicioBase,
            _instanteCreacionUtc,
            _actorId);

        accion.Should().Throw<RangoFechasPeriodoInvalidoException>()
            .Which.Codigo.Should().Be(RangoFechasPeriodoInvalidoException.CodigoError);
    }

    [Fact]
    public void Crear_ConFechaInicioPosteriorAFechaFin_RechazaConRangoFechasPeriodoInvalido()
    {
        var accion = () => PeriodoAcademico.Crear(
            _periodoId,
            "2026-1",
            "Periodo inválido",
            1,
            _finBase,
            _inicioBase,
            _instanteCreacionUtc,
            _actorId);

        accion.Should().Throw<RangoFechasPeriodoInvalidoException>()
            .Which.EstadoHttp.Should().Be(400);
    }

    [Fact]
    public void Actualizar_EnProgramado_PermiteModificarTodosLosCamposEIncrementaVersion()
    {
        var periodo = CrearProgramado();

        periodo.Actualizar(
            " 2026-2 ",
            " Segundo Semestre 2026 ",
            2,
            new DateOnly(2026, 6, 20),
            new DateOnly(2026, 12, 15),
            null,
            _instanteModificacionUtc,
            _otroActorId);

        periodo.Codigo.Should().Be("2026-2");
        periodo.Nombre.Should().Be("Segundo Semestre 2026");
        periodo.OrdenSecuencia.Should().Be(2);
        periodo.FechaInicio.Should().Be(new DateOnly(2026, 6, 20));
        periodo.FechaFin.Should().Be(new DateOnly(2026, 12, 15));
        periodo.Version.Should().Be(2);
        periodo.UsuarioModificacionId.Should().Be(_otroActorId);
        periodo.FechaUltimaModificacion.Should().Be(_instanteModificacionUtc);

        var evento = periodo.EventosDominio.OfType<PeriodoAcademicoActualizadoEvento>().Single();
        evento.EstadoAntes.Codigo.Should().Be("2026-1");
        evento.EstadoAntes.OrdenSecuencia.Should().Be(1);
        evento.EstadoDespues.Codigo.Should().Be("2026-2");
        evento.EstadoDespues.OrdenSecuencia.Should().Be(2);
        evento.Motivo.Should().BeNull();
        evento.Version.Should().Be(2);
    }

    [Fact]
    public void Actualizar_EnVigente_ExtiendeFechaFinConMotivoYRegistraEvento()
    {
        var periodo = CrearVigente();
        var nuevaFechaFin = new DateOnly(2026, 8, 15);

        periodo.Actualizar(
            "2026-1",
            "Primer Semestre 2026 Extendido",
            1,
            _inicioBase,
            nuevaFechaFin,
            "  Extensión por retraso de cierre en universidad aliada  ",
            _instanteModificacionUtc,
            _otroActorId);

        periodo.FechaFin.Should().Be(new DateOnly(2026, 8, 15));
        periodo.Nombre.Should().Be("Primer Semestre 2026 Extendido");
        periodo.MotivoUltimaExtension.Should().Be("Extensión por retraso de cierre en universidad aliada");
        periodo.Version.Should().Be(3);

        var evento = periodo.EventosDominio.OfType<PeriodoAcademicoActualizadoEvento>().Single();
        evento.EstadoAntes.FechaFin.Should().Be(new DateOnly(2026, 7, 15));
        evento.EstadoDespues.FechaFin.Should().Be(new DateOnly(2026, 8, 15));
        evento.Motivo.Should().Be("Extensión por retraso de cierre en universidad aliada");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(499)]
    [InlineData(500)]
    public void Actualizar_EnVigenteConMotivoEnLimitePermitido_AceptaLongitud(int longitud)
    {
        var periodo = CrearVigente();
        var motivo = new string('M', longitud);

        periodo.Actualizar(
            "2026-1",
            "Primer Semestre 2026",
            1,
            _inicioBase,
            new DateOnly(2026, 8, 1),
            motivo,
            _instanteModificacionUtc,
            _otroActorId);

        periodo.MotivoUltimaExtension!.Length.Should().Be(longitud);
    }

    [Fact]
    public void Actualizar_EnVigenteConMotivoDe501Caracteres_RechazaConArgumentException()
    {
        var periodo = CrearVigente();
        var motivo = new string('M', 501);

        var accion = () => periodo.Actualizar(
            "2026-1",
            "Primer Semestre 2026",
            1,
            _inicioBase,
            new DateOnly(2026, 8, 1),
            motivo,
            _instanteModificacionUtc,
            _otroActorId);

        accion.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Actualizar_EnVigenteSinMotivo_RechazaConMotivoExtensionPeriodoRequerido(string? motivo)
    {
        var periodo = CrearVigente();

        var accion = () => periodo.Actualizar(
            "2026-1",
            "Primer Semestre 2026",
            1,
            _inicioBase,
            new DateOnly(2026, 8, 1),
            motivo,
            _instanteModificacionUtc,
            _otroActorId);

        accion.Should().Throw<MotivoExtensionPeriodoRequeridoException>()
            .Which.Codigo.Should().Be(MotivoExtensionPeriodoRequeridoException.CodigoError);
    }

    [Fact]
    public void Actualizar_EnVigenteCambiandoCodigo_RechazaConPeriodoInmutable()
    {
        var periodo = CrearVigente();

        var accion = () => periodo.Actualizar(
            "2026-X",
            "Primer Semestre 2026",
            1,
            _inicioBase,
            new DateOnly(2026, 8, 1),
            "Ajuste",
            _instanteModificacionUtc,
            _otroActorId);

        accion.Should().Throw<PeriodoInmutableException>()
            .Which.Codigo.Should().Be(PeriodoInmutableException.CodigoError);
    }

    [Fact]
    public void Actualizar_EnVigenteCambiandoOrdenSecuencia_RechazaConPeriodoInmutable()
    {
        var periodo = CrearVigente();

        var accion = () => periodo.Actualizar(
            "2026-1",
            "Primer Semestre 2026",
            9,
            _inicioBase,
            new DateOnly(2026, 8, 1),
            "Ajuste",
            _instanteModificacionUtc,
            _otroActorId);

        accion.Should().Throw<PeriodoInmutableException>();
    }

    [Fact]
    public void Actualizar_EnVigenteCambiandoFechaInicio_RechazaConPeriodoInmutable()
    {
        var periodo = CrearVigente();

        var accion = () => periodo.Actualizar(
            "2026-1",
            "Primer Semestre 2026",
            1,
            new DateOnly(2026, 2, 1),
            new DateOnly(2026, 8, 1),
            "Ajuste",
            _instanteModificacionUtc,
            _otroActorId);

        accion.Should().Throw<PeriodoInmutableException>();
    }

    [Fact]
    public void Actualizar_EnVigentePriorizaInmutabilidadSobreMotivoVacio()
    {
        var periodo = CrearVigente();

        var accion = () => periodo.Actualizar(
            "2026-X",
            "Primer Semestre 2026",
            1,
            _inicioBase,
            new DateOnly(2026, 8, 1),
            null,
            _instanteModificacionUtc,
            _otroActorId);

        accion.Should().Throw<PeriodoInmutableException>();
    }

    [Fact]
    public void Actualizar_EnVigenteConCodigoVacio_RechazaConPeriodoInmutable()
    {
        var periodo = CrearVigente();

        var accion = () => periodo.Actualizar(
            "   ",
            "Primer Semestre 2026",
            1,
            _inicioBase,
            new DateOnly(2026, 8, 1),
            "Ajuste",
            _instanteModificacionUtc,
            _otroActorId);

        accion.Should().Throw<PeriodoInmutableException>();
    }

    [Fact]
    public void Actualizar_EnProgramadoConMotivoDe501Caracteres_NoMutaAgregadoYRechaza()
    {
        var periodo = CrearProgramado();

        var accion = () => periodo.Actualizar(
            "2026-2",
            "Nombre nuevo",
            2,
            new DateOnly(2026, 2, 1),
            new DateOnly(2026, 8, 1),
            new string('M', 501),
            _instanteModificacionUtc,
            _otroActorId);

        accion.Should().Throw<ArgumentException>();
        periodo.Codigo.Should().Be("2026-1");
        periodo.Nombre.Should().Be("Primer Semestre 2026");
        periodo.OrdenSecuencia.Should().Be(1);
        periodo.Version.Should().Be(1);
    }

    [Fact]
    public void Actualizar_EnVigenteConFechaFinIgualOAntesDeInicio_RechazaConRangoFechasPeriodoInvalido()
    {
        var periodo = CrearVigente();

        var accion = () => periodo.Actualizar(
            "2026-1",
            "Primer Semestre 2026",
            1,
            _inicioBase,
            _inicioBase,
            "Ajuste de fecha",
            _instanteModificacionUtc,
            _otroActorId);

        accion.Should().Throw<RangoFechasPeriodoInvalidoException>();
    }

    [Fact]
    public void Actualizar_EnFinalizado_PriorizaInmutabilidadInclusoConDatosInvalidos()
    {
        var periodo = CrearFinalizado();

        var accion = () => periodo.Actualizar(
            "2026-X",
            "",
            0,
            _finBase,
            _inicioBase,
            null,
            _instanteModificacionUtc,
            _otroActorId);

        accion.Should().Throw<PeriodoInmutableException>()
            .Which.EstadoHttp.Should().Be(409);
    }

    [Fact]
    public void MarcarComoVigente_EnProgramadoConSaliente_ActualizaEstadoYRegistraEventoDominio()
    {
        var periodo = CrearProgramado();
        var idSaliente = Guid.Parse("01950000-0000-7000-8000-000000003800");

        periodo.MarcarComoVigente(_instanteModificacionUtc, _otroActorId, idSaliente, " 2025-2 ");

        periodo.Estado.Should().Be(EstadoPeriodo.Vigente);
        periodo.EsActual.Should().BeTrue();
        periodo.Version.Should().Be(2);

        var evento = periodo.EventosDominio.OfType<PeriodoAcademicoActivadoEvento>().Single();
        evento.PeriodoEntranteId.Should().Be(_periodoId);
        evento.CodigoEntrante.Should().Be("2026-1");
        evento.NombreEntrante.Should().Be("Primer Semestre 2026");
        evento.OrdenSecuenciaEntrante.Should().Be(1);
        evento.PeriodoSalienteId.Should().Be(idSaliente);
        evento.CodigoSaliente.Should().Be("2025-2");
        evento.UsuarioActorId.Should().Be(_otroActorId);
        evento.FechaUtc.Should().Be(new DateTimeOffset(2026, 1, 15, 14, 30, 0, TimeSpan.Zero));
        evento.VersionEntrante.Should().Be(2);
    }

    [Fact]
    public void MarcarComoVigente_ConActorVacio_NoMutaAgregadoYLanzaArgumentException()
    {
        var periodo = CrearProgramado();

        var accion = () => periodo.MarcarComoVigente(_instanteModificacionUtc, Guid.Empty);

        accion.Should().Throw<ArgumentException>();
        periodo.Estado.Should().Be(EstadoPeriodo.Programado);
        periodo.EsActual.Should().BeFalse();
        periodo.Version.Should().Be(1);
    }

    [Fact]
    public void MarcarComoVigente_ConFechaPorDefecto_NoMutaAgregadoYLanzaArgumentException()
    {
        var periodo = CrearProgramado();

        var accion = () => periodo.MarcarComoVigente(default, _otroActorId);

        accion.Should().Throw<ArgumentException>();
        periodo.Estado.Should().Be(EstadoPeriodo.Programado);
        periodo.EsActual.Should().BeFalse();
        periodo.Version.Should().Be(1);
    }

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000000", "2025-2")]
    [InlineData("01950000-0000-7000-8000-000000003800", "   ")]
    [InlineData(null, "2025-2")]
    public void MarcarComoVigente_ConDatosDeSalienteInconsistentes_NoMutaAgregadoYLanzaArgumentException(
        string? salienteIdTexto,
        string? codigoSaliente)
    {
        var periodo = CrearProgramado();
        Guid? salienteId = salienteIdTexto is null ? null : Guid.Parse(salienteIdTexto);

        var accion = () => periodo.MarcarComoVigente(_instanteModificacionUtc, _otroActorId, salienteId, codigoSaliente);

        accion.Should().Throw<ArgumentException>();
        periodo.Estado.Should().Be(EstadoPeriodo.Programado);
        periodo.EsActual.Should().BeFalse();
        periodo.Version.Should().Be(1);
    }

    [Fact]
    public void MarcarComoFinalizado_ConActorVacio_NoMutaAgregadoYLanzaArgumentException()
    {
        var periodo = CrearVigente();

        var accion = () => periodo.MarcarComoFinalizado(_instanteCierreUtc, Guid.Empty);

        accion.Should().Throw<ArgumentException>();
        periodo.Estado.Should().Be(EstadoPeriodo.Vigente);
        periodo.EsActual.Should().BeTrue();
        periodo.Version.Should().Be(2);
    }

    [Fact]
    public void MarcarComoVigente_EnVigente_LanzaTransicionPeriodoInvalida()
    {
        var periodo = CrearVigente();

        var accion = () => periodo.MarcarComoVigente(_instanteModificacionUtc, _actorId);

        var ex = accion.Should().Throw<TransicionPeriodoInvalidaException>().Which;
        ex.Codigo.Should().Be("TRANSICION_INVALIDA");
        ex.EstadoHttp.Should().Be(409);
    }

    [Fact]
    public void MarcarComoVigente_EnFinalizado_LanzaTransicionPeriodoInvalida()
    {
        var periodo = CrearFinalizado();

        var accion = () => periodo.MarcarComoVigente(_instanteModificacionUtc, _actorId);

        var ex = accion.Should().Throw<TransicionPeriodoInvalidaException>().Which;
        ex.Codigo.Should().Be("TRANSICION_INVALIDA");
        ex.EstadoHttp.Should().Be(409);
    }

    [Fact]
    public void MarcarComoFinalizado_EnProgramado_LanzaTransicionPeriodoInvalida()
    {
        var periodo = CrearProgramado();

        var accion = () => periodo.MarcarComoFinalizado(_instanteCierreUtc, _actorId);

        var ex = accion.Should().Throw<TransicionPeriodoInvalidaException>().Which;
        ex.Codigo.Should().Be("TRANSICION_INVALIDA");
        ex.EstadoHttp.Should().Be(409);
    }

    [Fact]
    public void MarcarComoFinalizado_EnFinalizado_LanzaTransicionPeriodoInvalida()
    {
        var periodo = CrearFinalizado();

        var accion = () => periodo.MarcarComoFinalizado(_instanteCierreUtc, _actorId);

        var ex = accion.Should().Throw<TransicionPeriodoInvalidaException>().Which;
        ex.Codigo.Should().Be("TRANSICION_INVALIDA");
        ex.EstadoHttp.Should().Be(409);
    }

    [Fact]
    public void AsegurarEliminable_EnProgramado_NoLanzaExcepcion()
    {
        var periodo = CrearProgramado();

        var accion = periodo.AsegurarEliminable;

        accion.Should().NotThrow();
    }

    [Fact]
    public void AsegurarEliminable_EnVigente_LanzaPeriodoEnUso()
    {
        var periodo = CrearVigente();

        var accion = periodo.AsegurarEliminable;

        accion.Should().Throw<PeriodoEnUsoException>()
            .Which.Codigo.Should().Be(PeriodoEnUsoException.CodigoError);
    }

    [Fact]
    public void AsegurarEliminable_EnFinalizado_LanzaPeriodoEnUso()
    {
        var periodo = CrearFinalizado();

        var accion = periodo.AsegurarEliminable;

        accion.Should().Throw<PeriodoEnUsoException>()
            .Which.EstadoHttp.Should().Be(409);
    }

    [Theory]
    [InlineData(EstadoPeriodo.Programado, "PROGRAMADO")]
    [InlineData(EstadoPeriodo.Vigente, "VIGENTE")]
    [InlineData(EstadoPeriodo.Finalizado, "FINALIZADO")]
    public void EstadoPeriodoExtensions_ACodigoYDesdeCodigo_SonBijectivos(EstadoPeriodo estado, string codigoEsperado)
    {
        estado.ACodigo().Should().Be(codigoEsperado);
        EstadoPeriodoExtensions.DesdeCodigo($"  {codigoEsperado.ToLowerInvariant()}  ").Should().Be(estado);
    }

    private static PeriodoAcademico CrearProgramado()
        => PeriodoAcademico.Crear(
            _periodoId,
            "2026-1",
            "Primer Semestre 2026",
            1,
            _inicioBase,
            _finBase,
            _instanteCreacionUtc,
            _actorId);

    private static PeriodoAcademico CrearVigente()
    {
        var periodo = CrearProgramado();
        periodo.MarcarComoVigente(_instanteCreacionUtc.AddDays(1), _actorId);
        return periodo;
    }

    private static PeriodoAcademico CrearFinalizado()
    {
        var periodo = CrearVigente();
        periodo.MarcarComoFinalizado(_instanteCierreUtc, _actorId);
        return periodo;
    }
}
