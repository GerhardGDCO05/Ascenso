using System.Text.RegularExpressions;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;
using Ascenso.Programas.Domain.Programas.Agregados;
using Ascenso.Programas.Domain.Programas.Eventos;
using Ascenso.Programas.Domain.Programas.ObjetosValor;
using FluentAssertions;

namespace Ascenso.Programas.Domain.Tests.Programas;

public sealed class MovimientosYExpiracionDomainTests
{
    private static readonly Guid _actorId = Guid.Parse("01966000-0000-7000-8000-000000000101");
    private static readonly Guid _donanteId = Guid.Parse("01966000-0000-7000-8000-000000000102");
    private static readonly Guid _becaId = Guid.Parse("01966000-0000-7000-8000-000000000103");
    private static readonly Guid _referenciaId = Guid.Parse("01966000-0000-7000-8000-000000000104");
    private static readonly Guid _periodoId = Guid.Parse("01966000-0000-7000-8000-000000000105");
    private static readonly DateTimeOffset _fechaBase = new(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Debe_TraducirNuevosTiposMovimientoACodigosMayusculasSnakeCase()
    {
        TipoMovimientoPresupuestario.SuspensionBeca.ACodigo().Should().Be("SUSPENSION_BECA");
        TipoMovimientoPresupuestario.ReanudacionBeca.ACodigo().Should().Be("REANUDACION_BECA");
        TipoMovimientoPresupuestario.RevocacionBeca.ACodigo().Should().Be("REVOCACION_BECA");
        TipoMovimientoPresupuestario.ExpiracionReserva.ACodigo().Should().Be("EXPIRACION_RESERVA");
        TipoMovimientoPresupuestario.ConclusionBeca.ACodigo().Should().Be("CONCLUSION_BECA");
    }

    [Fact]
    public void Debe_RegistrarDesembolsoConfirmadoSinAlterarDisponibleNiCupos()
    {
        var programa = CrearProgramaConBecaActiva(cupoTotal: 3, presupuestoTotal: 10000.00m, montoBeca: 2000.00m);

        var movimiento = programa.RegistrarDesembolsoConfirmado(
            _becaId,
            _referenciaId,
            _periodoId.ToString("D"),
            500.00m,
            _actorId,
            _fechaBase.AddHours(1));

        movimiento.TipoMovimiento.Should().Be(TipoMovimientoPresupuestario.ConfirmacionDesembolso);
        movimiento.BecaId.Should().Be(_becaId);
        movimiento.Monto.Should().Be(500.00m);
        programa.ComprometidoBecasActivas.Should().Be(1500.00m);
        programa.PresupuestoEjecutado.Should().Be(500.00m);
        programa.PresupuestoDisponible.Should().Be(8000.00m);
        programa.CuposOcupados.Should().Be(1);
        programa.CuposSuspendidos.Should().Be(0);
        programa.CuposDisponibles.Should().Be(2);
    }

    [Fact]
    public void Debe_RechazarDesembolsoConMontoCeroOSaldoComprometidoInsuficiente()
    {
        var programa = CrearProgramaConBecaActiva(cupoTotal: 2, presupuestoTotal: 5000.00m, montoBeca: 1000.00m);

        var accionCero = () => programa.RegistrarDesembolsoConfirmado(
            _becaId, _referenciaId, _periodoId.ToString("D"), 0.00m, _actorId, _fechaBase.AddHours(1));
        accionCero.Should().Throw<ArgumentOutOfRangeException>();

        var accionInsuficiente = () => programa.RegistrarDesembolsoConfirmado(
            _becaId, _referenciaId, _periodoId.ToString("D"), 1500.00m, _actorId, _fechaBase.AddHours(1));
        accionInsuficiente.Should().Throw<SaldoComprometidoInsuficienteException>()
            .Which.Codigo.Should().Be("SALDO_COMPROMETIDO_INSUFICIENTE");
    }

    [Fact]
    public void Debe_SuspenderYReanudarBecaSinAlterarDisponible_IncluyendoMontoCero()
    {
        var programa = CrearProgramaConBecaActiva(cupoTotal: 3, presupuestoTotal: 10000.00m, montoBeca: 2000.00m);

        var movSusp = programa.RegistrarSuspensionBeca(
            _becaId, _referenciaId, _periodoId.ToString("D"), 1500.00m, _actorId, _fechaBase.AddHours(1));
        movSusp.TipoMovimiento.Should().Be(TipoMovimientoPresupuestario.SuspensionBeca);
        movSusp.BecaId.Should().Be(_becaId);
        programa.ComprometidoBecasActivas.Should().Be(500.00m);
        programa.ComprometidoBecasSuspendidas.Should().Be(1500.00m);
        programa.CuposOcupados.Should().Be(0);
        programa.CuposSuspendidos.Should().Be(1);
        programa.PresupuestoDisponible.Should().Be(8000.00m);
        programa.CuposDisponibles.Should().Be(2);

        var movRean = programa.RegistrarReanudacionBeca(
            _becaId, Guid.NewGuid(), _periodoId.ToString("D"), 1500.00m, _actorId, _fechaBase.AddHours(2));
        movRean.TipoMovimiento.Should().Be(TipoMovimientoPresupuestario.ReanudacionBeca);
        programa.ComprometidoBecasActivas.Should().Be(2000.00m);
        programa.ComprometidoBecasSuspendidas.Should().Be(0.00m);
        programa.CuposOcupados.Should().Be(1);
        programa.CuposSuspendidos.Should().Be(0);
        programa.PresupuestoDisponible.Should().Be(8000.00m);
        programa.CuposDisponibles.Should().Be(2);

        // También admite monto cero (ej. cuando ya no queda saldo pendiente en el período)
        var movSuspCero = programa.RegistrarSuspensionBeca(
            _becaId, Guid.NewGuid(), _periodoId.ToString("D"), 0.00m, _actorId, _fechaBase.AddHours(3));
        movSuspCero.Monto.Should().Be(0.00m);
        programa.CuposSuspendidos.Should().Be(1);
        var movReanCero = programa.RegistrarReanudacionBeca(
            _becaId, Guid.NewGuid(), _periodoId.ToString("D"), 0.00m, _actorId, _fechaBase.AddHours(4));
        movReanCero.Monto.Should().Be(0.00m);
        programa.CuposOcupados.Should().Be(1);
    }

    [Fact]
    public void Debe_RevocarDesdeBolsaActivaYSuspendidaSinRevertirEjecutado()
    {
        var programa = CrearProgramaConBecaActiva(cupoTotal: 3, presupuestoTotal: 10000.00m, montoBeca: 2000.00m);
        programa.RegistrarDesembolsoConfirmado(
            _becaId, Guid.NewGuid(), _periodoId.ToString("D"), 500.00m, _actorId, _fechaBase.AddHours(1));

        var movRevActiva = programa.RegistrarRevocacionBeca(
            _becaId, _referenciaId, _periodoId.ToString("D"), 1500.00m, desdeBolsaSuspendida: false, _actorId, _fechaBase.AddHours(2));
        movRevActiva.TipoMovimiento.Should().Be(TipoMovimientoPresupuestario.RevocacionBeca);
        programa.PresupuestoEjecutado.Should().Be(500.00m);
        programa.ComprometidoBecasActivas.Should().Be(0.00m);
        programa.CuposOcupados.Should().Be(0);
        programa.PresupuestoDisponible.Should().Be(9500.00m);
        programa.CuposDisponibles.Should().Be(3);

        // Activar otra beca, suspenderla y revocar desde bolsa suspendida con monto 0 válido después de desembolsar todo
        var oferta2 = Guid.NewGuid();
        var (res2, _, _) = programa.ReservarPresupuesto(oferta2, _periodoId.ToString("D"), 1000.00m, "Reserva 2", _actorId, _fechaBase.AddHours(3));
        programa.ConfirmarReservaInterna(res2.Id, _actorId, _fechaBase.AddHours(3));
        programa.ActivarReservaInterna(res2.Id, _actorId, _fechaBase.AddHours(3));
        var beca2 = Guid.NewGuid();
        programa.RegistrarSuspensionBeca(beca2, Guid.NewGuid(), _periodoId.ToString("D"), 1000.00m, _actorId, _fechaBase.AddHours(4));
        programa.RegistrarRevocacionBeca(beca2, Guid.NewGuid(), _periodoId.ToString("D"), 1000.00m, desdeBolsaSuspendida: true, _actorId, _fechaBase.AddHours(5));

        programa.ComprometidoBecasSuspendidas.Should().Be(0.00m);
        programa.CuposSuspendidos.Should().Be(0);
        programa.PresupuestoDisponible.Should().Be(9500.00m);
        programa.CuposDisponibles.Should().Be(3);
    }

    [Fact]
    public void Debe_LanzarExcepcionesDeInsuficienciaEnCupoYSaldoPorBolsa()
    {
        var programa = CrearProgramaConfigurado(cupoTotal: 2, presupuestoTotal: 5000.00m);

        var sinCupoActivo = () => programa.RegistrarSuspensionBeca(
            _becaId, _referenciaId, _periodoId.ToString("D"), 0.00m, _actorId, _fechaBase.AddHours(1));
        sinCupoActivo.Should().Throw<CupoComprometidoInsuficienteException>()
            .Which.Codigo.Should().Be("CUPO_COMPROMETIDO_INSUFICIENTE");

        var sinCupoSuspendido = () => programa.RegistrarReanudacionBeca(
            _becaId, _referenciaId, _periodoId.ToString("D"), 0.00m, _actorId, _fechaBase.AddHours(1));
        sinCupoSuspendido.Should().Throw<CupoSuspendidoInsuficienteException>()
            .Which.Codigo.Should().Be("CUPO_SUSPENDIDO_INSUFICIENTE");

        var (res, _, _) = programa.ReservarPresupuesto(_referenciaId, _periodoId.ToString("D"), 1000.00m, "Reserva", _actorId, _fechaBase);
        programa.ConfirmarReservaInterna(res.Id, _actorId, _fechaBase);
        programa.ActivarReservaInterna(res.Id, _actorId, _fechaBase);
        programa.RegistrarSuspensionBeca(_becaId, Guid.NewGuid(), _periodoId.ToString("D"), 500.00m, _actorId, _fechaBase.AddMinutes(10));

        var sinSaldoSuspendido = () => programa.RegistrarReanudacionBeca(
            _becaId, Guid.NewGuid(), _periodoId.ToString("D"), 600.00m, _actorId, _fechaBase.AddMinutes(20));
        sinSaldoSuspendido.Should().Throw<SaldoSuspendidoInsuficienteException>()
            .Which.Codigo.Should().Be("SALDO_SUSPENDIDO_INSUFICIENTE");
    }

    [Fact]
    public void Debe_RegistrarConclusionBeca_LiberandoCupoOcupadoSinAlterarEjecutadoYRechazarDobleCierre()
    {
        var programa = CrearProgramaConBecaActiva(cupoTotal: 3, presupuestoTotal: 10000.00m, montoBeca: 2000.00m);
        programa.RegistrarDesembolsoConfirmado(
            _becaId, Guid.NewGuid(), _periodoId.ToString("D"), 2000.00m, _actorId, _fechaBase.AddHours(1));

        var movConclusion = programa.RegistrarConclusionBeca(
            _becaId,
            _periodoId.ToString("D"),
            "CONCLUSION_RENOVACION",
            yaLiquidada: false,
            _actorId,
            _fechaBase.AddHours(2));

        movConclusion.TipoMovimiento.Should().Be(TipoMovimientoPresupuestario.ConclusionBeca);
        movConclusion.BecaId.Should().Be(_becaId);
        movConclusion.Monto.Should().Be(0.00m);
        programa.PresupuestoEjecutado.Should().Be(2000.00m);
        programa.ComprometidoBecasActivas.Should().Be(0.00m);
        programa.CuposOcupados.Should().Be(0);
        programa.CuposDisponibles.Should().Be(3);

        var dobleConclusion = () => programa.RegistrarConclusionBeca(
            _becaId,
            _periodoId.ToString("D"),
            "CONCLUSION_RENOVACION",
            yaLiquidada: true,
            _actorId,
            _fechaBase.AddHours(3));
        dobleConclusion.Should().Throw<BecaYaLiquidadaException>()
            .Which.Codigo.Should().Be("BECA_YA_LIQUIDADA");

        var dobleRevocacion = () => programa.RegistrarRevocacionBeca(
            _becaId,
            Guid.NewGuid(),
            _periodoId.ToString("D"),
            0.00m,
            desdeBolsaSuspendida: false,
            _actorId,
            _fechaBase.AddHours(4),
            yaLiquidada: true);
        dobleRevocacion.Should().Throw<BecaYaLiquidadaException>()
            .Which.Codigo.Should().Be("BECA_YA_LIQUIDADA");
    }

    [Fact]
    public void Debe_ConsiderarComprometidoBecasSuspendidas_AlReajustarAsignacionFondo()
    {
        var programa = ProgramaBeca.Crear(
            "BECA-REAJ",
            "Programa Reajuste",
            "Prueba de reajuste con bolsa suspendida",
            new PoliticaCobertura(ModalidadCobertura.Total, 100.00m, 0.00m, "USD"),
            2,
            4,
            _periodoId.ToString("D"),
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 31),
            false,
            true,
            null,
            _actorId,
            _fechaBase);

        var asignacion = programa.AsignarFondoDonante(_donanteId, _periodoId.ToString("D"), 3000.00m, _actorId, _fechaBase);
        programa.ConfigurarElegibilidadYPermanencia(
            new CriteriosElegibilidadPrograma(15.00m, 17, 25, 1200.00m, [Guid.NewGuid()], [Guid.NewGuid()]),
            new CondicionesPermanencia(14.00m, 4, 1, 10, FrecuenciaReporteAcademico.Semestral, ConsecuenciaIncumplimiento.Suspension, 0.50m, 2, true),
            todasLasUniversidadesTienenConvenioVigente: true,
            todasLasCarrerasSonElegibles: true,
            _actorId,
            _fechaBase);

        var (res, _, _) = programa.ReservarPresupuesto(_referenciaId, _periodoId.ToString("D"), 2000.00m, "Reserva", _actorId, _fechaBase);
        programa.ConfirmarReservaInterna(res.Id, _actorId, _fechaBase);
        programa.ActivarReservaInterna(res.Id, _actorId, _fechaBase);
        programa.RegistrarSuspensionBeca(_becaId, Guid.NewGuid(), _periodoId.ToString("D"), 2000.00m, _actorId, _fechaBase.AddMinutes(10));

        // Intentar reducir 1500 dejaría 1500 < 2000 suspendido -> debe rechazar
        var accion = () => programa.ReajustarAsignacionFondo(asignacion.Id, 1500.00m, _actorId, _fechaBase.AddMinutes(20));
        accion.Should().Throw<PresupuestoEnEjecucionException>();
    }

    [Fact]
    public void Debe_ExpirarSoloReservasPendientesVencidasYExcluirConfirmadasOActivadas()
    {
        var programa = CrearProgramaConfigurado(cupoTotal: 5, presupuestoTotal: 10000.00m);
        programa.Activar(_actorId, _fechaBase);

        var (vencida, _, _) = programa.ReservarPresupuesto(Guid.NewGuid(), _periodoId.ToString("D"), 1000.00m, "Vencida", _actorId, _fechaBase);
        var (vigente, _, _) = programa.ReservarPresupuesto(Guid.NewGuid(), _periodoId.ToString("D"), 1000.00m, "Vigente", _actorId, _fechaBase.AddMinutes(2));
        var (confirmada, _, _) = programa.ReservarPresupuesto(Guid.NewGuid(), _periodoId.ToString("D"), 1000.00m, "Confirmada", _actorId, _fechaBase);
        programa.ConfirmarReservaInterna(confirmada.Id, _actorId, _fechaBase.AddMinutes(1));
        var (activada, _, _) = programa.ReservarPresupuesto(Guid.NewGuid(), _periodoId.ToString("D"), 1000.00m, "Activada", _actorId, _fechaBase);
        programa.ConfirmarReservaInterna(activada.Id, _actorId, _fechaBase.AddMinutes(1));
        programa.ActivarReservaInterna(activada.Id, _actorId, _fechaBase.AddMinutes(2));

        var ahora = _fechaBase.AddMinutes(5); // vencida.ExpiraEn == ahora; vigente.ExpiraEn == _fechaBase + 7 min
        var expVencida = programa.ExpirarReservaPendiente(vencida.Id, _actorId, ahora);
        expVencida.Should().NotBeNull();
        expVencida!.Value.Reserva.Estado.Should().Be(EstadoReservaPresupuestaria.Liberada);
        expVencida.Value.Reserva.MotivoLiberacion.Should().Be("EXPIRACION_AUTOMATICA_TTL");
        expVencida.Value.Movimiento.TipoMovimiento.Should().Be(TipoMovimientoPresupuestario.ExpiracionReserva);
        programa.EventosDominio.OfType<ReservaPresupuestoLiberadaDominioEvent>()
            .Should().Contain(e => e.ReservaId == vencida.Id && e.Motivo == "EXPIRACION_AUTOMATICA_TTL");

        programa.ExpirarReservaPendiente(vencida.Id, _actorId, ahora).Should().BeNull();
        programa.ExpirarReservaPendiente(vigente.Id, _actorId, ahora).Should().BeNull();
        programa.ExpirarReservaPendiente(confirmada.Id, _actorId, ahora).Should().BeNull();
        programa.ExpirarReservaPendiente(activada.Id, _actorId, ahora).Should().BeNull();

        programa.PresupuestoReservado.Should().Be(2000.00m); // vigente + confirmada
        programa.CuposReservados.Should().Be(2);
        programa.ComprometidoBecasActivas.Should().Be(1000.00m);
        programa.CuposOcupados.Should().Be(1);
        programa.PresupuestoDisponible.Should().Be(7000.00m);
        programa.CuposDisponibles.Should().Be(2);
    }

    [Fact]
    public void Debe_RevocarOfertaConfirmada_SinNecesitarBecasActivas()
    {
        var programa = CrearProgramaConfigurado(1, 1500m);
        var reserva = programa.ReservarPresupuesto(_referenciaId, _periodoId.ToString("D"),
            1500m, "Oferta pendiente", _actorId, _fechaBase, becaId: _becaId).Reserva;
        programa.ConfirmarReservaInterna(reserva.Id, _actorId, _fechaBase);

        var movimiento = programa.RegistrarRevocacionBeca(_becaId, _referenciaId, _periodoId.ToString("D"),
            1500m, false, _actorId, _fechaBase, reservaId: reserva.Id);

        movimiento.TipoMovimiento.Should().Be(TipoMovimientoPresupuestario.RevocacionBeca);
        movimiento.ReferenciaExternaId.Should().Be(_referenciaId);
        reserva.Estado.Should().Be(EstadoReservaPresupuestaria.Liberada);
        programa.PresupuestoDisponible.Should().Be(1500m);
        programa.CuposDisponibles.Should().Be(1);
        programa.CuposOcupados.Should().Be(0);
    }

    [Fact]
    public void Debe_RechazarOfertaDeOtraBeca_AunqueCoincidanMontoPeriodoYReferencia()
    {
        var programa = CrearProgramaConBecaActiva(2, 4000m, 2000m);
        var reserva = programa.ReservarPresupuesto(_referenciaId, _periodoId.ToString("D"),
            1500m, "Oferta ajena", _actorId, _fechaBase, becaId: Guid.NewGuid()).Reserva;
        programa.ConfirmarReservaInterna(reserva.Id, _actorId, _fechaBase);

        var revocar = () => programa.RegistrarRevocacionBeca(_becaId, _referenciaId,
            _periodoId.ToString("D"), 1500m, false, _actorId, _fechaBase, reservaId: reserva.Id);

        revocar.Should().Throw<ReservaConParametrosDistintosException>();
        programa.ComprometidoBecasActivas.Should().Be(2000m);
        programa.PresupuestoReservado.Should().Be(1500m);
        programa.CuposOcupados.Should().Be(1);
        reserva.Estado.Should().Be(EstadoReservaPresupuestaria.Confirmada);
    }

    [Fact]
    public void Debe_MantenerCupoYTransferirRemanenteHistorico_AlRenovarConProgramaLleno()
    {
        var programa = CrearProgramaConBecaActiva(1, 3000m, 3000m);
        var anterior = programa.ReservasPresupuestarias.Single();
        programa.RegistrarDesembolsoConfirmado(_becaId, _referenciaId, _periodoId.ToString("D"), 1000m, _actorId, _fechaBase);
        var nueva = programa.ReservarPresupuesto(Guid.NewGuid(), "2027-1", 1500m, "Renovación",
            _actorId, _fechaBase, tipoReserva: TipoReservaPresupuestaria.Renovacion, cupos: 0,
            becaAnteriorId: _becaId, reservaAnteriorId: anterior.Id, saldoAnterior: 2000m).Reserva;
        programa.ConfirmarReservaInterna(nueva.Id, _actorId, _fechaBase);
        programa.ActivarReservaInterna(nueva.Id, _actorId, _fechaBase);

        anterior.Estado.Should().Be(EstadoReservaPresupuestaria.Liberada);
        programa.CuposOcupados.Should().Be(1);
        programa.ComprometidoBecasActivas.Should().Be(1500m);
        programa.PresupuestoDisponible.Should().Be(500m);
        programa.PresupuestoEjecutado.Should().Be(1000m);
        programa.ReservasRenovacionEnCurso.Should().Be(0m);
        var reusar = () => programa.RegistrarConclusionBeca(_becaId, _periodoId.ToString("D"),
            "CONCLUSION_RENOVACION", false, _actorId, _fechaBase, reservaId: anterior.Id, montoPendiente: 2000m);
        reusar.Should().Throw<ReservaConParametrosDistintosException>();
        var liberar = () => programa.LiberarReservaInterna(nueva.Id, "Cierre sin referencia", _actorId, _fechaBase);
        liberar.Should().Throw<ReservaConParametrosDistintosException>();
        programa.CuposOcupados.Should().Be(1);

        programa.RegistrarConclusionBeca(Guid.NewGuid(), "2027-1", "CONCLUSION", false, _actorId,
            _fechaBase, reservaId: nueva.Id, montoPendiente: 1500m);
        reusar.Should().Throw<ReservaConParametrosDistintosException>();
        programa.CuposOcupados.Should().Be(0);
        programa.PresupuestoDisponible.Should().Be(2000m);
    }

    [Fact]
    public void Debe_RechazarRenovacion_SiElSaldoNoConcuerdaConReservaMenosDesembolsos()
    {
        var programa = CrearProgramaConBecaActiva(1, 5000m, 3000m);
        var anterior = programa.ReservasPresupuestarias.Single();
        programa.RegistrarDesembolsoConfirmado(_becaId, _referenciaId, _periodoId.ToString("D"), 1000m, _actorId, _fechaBase);

        var renovar = () => programa.ReservarPresupuesto(Guid.NewGuid(), "2027-1", 1500m, "Renovación",
            _actorId, _fechaBase, tipoReserva: TipoReservaPresupuestaria.Renovacion, cupos: 0,
            becaAnteriorId: _becaId, reservaAnteriorId: anterior.Id, saldoAnterior: 1999.99m);

        renovar.Should().Throw<ReservaConParametrosDistintosException>();
        programa.ReservasPresupuestarias.Should().ContainSingle();
        programa.ComprometidoBecasActivas.Should().Be(2000m);
        programa.ReservasRenovacionEnCurso.Should().Be(0m);
    }

    [Fact]
    public void Debe_RestituirSoloLaDiferencia_AlCancelarUnaContinuidad()
    {
        var programa = CrearProgramaConBecaActiva(1, 2500m, 1500m);
        var anterior = programa.ReservasPresupuestarias.Single();
        programa.RegistrarDesembolsoConfirmado(_becaId, _referenciaId, _periodoId.ToString("D"), 1000m, _actorId, _fechaBase);
        var nueva = programa.ReservarPresupuesto(Guid.NewGuid(), "2027-1", 1500m, "Renovación",
            _actorId, _fechaBase, tipoReserva: TipoReservaPresupuestaria.Renovacion, cupos: 0,
            becaAnteriorId: _becaId, reservaAnteriorId: anterior.Id, saldoAnterior: 500m).Reserva;
        programa.ReservasRenovacionEnCurso.Should().Be(1000m);
        programa.PresupuestoDisponible.Should().Be(0m);

        programa.LiberarReservaInterna(nueva.Id, "Cancelada", _actorId, _fechaBase);

        programa.CuposOcupados.Should().Be(1);
        anterior.Estado.Should().Be(EstadoReservaPresupuestaria.Activada);
        programa.ComprometidoBecasActivas.Should().Be(500m);
        programa.ReservasRenovacionEnCurso.Should().Be(0m);
        programa.PresupuestoDisponible.Should().Be(1000m);
    }

    [Fact]
    public void Debe_ImpedirQueLaReanudacionTomeSaldoDeOtraBecaSuspendida()
    {
        var programa = CrearProgramaConBecaActiva(2, 4000m, 2000m);
        var segunda = programa.ReservarPresupuesto(Guid.NewGuid(), "2026-1", 2000m, "Otra beca", _actorId, _fechaBase).Reserva;
        programa.ConfirmarReservaInterna(segunda.Id, _actorId, _fechaBase);
        programa.ActivarReservaInterna(segunda.Id, _actorId, _fechaBase);
        programa.RegistrarSuspensionBeca(_becaId, _referenciaId, "2026-1", 500m, _actorId, _fechaBase);
        var concluir = () => programa.RegistrarConclusionBeca(_becaId, _periodoId.ToString("D"), "CONCLUSION", false,
            _actorId, _fechaBase, reservaId: programa.ReservasPresupuestarias.First().Id, montoPendiente: 2000m);
        concluir.Should().Throw<ReservaConParametrosDistintosException>();
        programa.CuposOcupados.Should().Be(1);
        programa.RegistrarSuspensionBeca(Guid.NewGuid(), Guid.NewGuid(), "2026-1", 2000m, _actorId, _fechaBase);

        var reanudar = () => programa.RegistrarReanudacionBeca(_becaId, _referenciaId, "2026-1", 1500m, _actorId, _fechaBase);
        var revocar = () => programa.RegistrarRevocacionBeca(_becaId, _referenciaId, "2026-1", 1500m, true, _actorId, _fechaBase);

        reanudar.Should().Throw<SaldoSuspendidoInsuficienteException>();
        revocar.Should().Throw<SaldoSuspendidoInsuficienteException>();
        programa.ComprometidoBecasSuspendidas.Should().Be(2500m);
        programa.CuposSuspendidos.Should().Be(2);
    }

    private static ProgramaBeca CrearProgramaConfigurado(int cupoTotal, decimal presupuestoTotal)
    {
        var programa = ProgramaBeca.Crear(
            "BECA-MOV",
            "Programa Movimientos",
            "Pruebas de dominio de movimientos presupuestarios",
            new PoliticaCobertura(ModalidadCobertura.Total, 100.00m, 0.00m, "USD"),
            cupoTotal,
            8,
            _periodoId.ToString("D"),
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 31),
            false,
            true,
            null,
            _actorId,
            _fechaBase);

        programa.AsignarFondoDonante(_donanteId, _periodoId.ToString("D"), presupuestoTotal, _actorId, _fechaBase);
        programa.ConfigurarElegibilidadYPermanencia(
            new CriteriosElegibilidadPrograma(15.00m, 17, 25, 1200.00m, [Guid.NewGuid()], [Guid.NewGuid()]),
            new CondicionesPermanencia(14.00m, 4, 1, 10, FrecuenciaReporteAcademico.Semestral, ConsecuenciaIncumplimiento.Suspension, 0.50m, 2, true),
            todasLasUniversidadesTienenConvenioVigente: true,
            todasLasCarrerasSonElegibles: true,
            _actorId,
            _fechaBase);

        return programa;
    }

    private static ProgramaBeca CrearProgramaConBecaActiva(int cupoTotal, decimal presupuestoTotal, decimal montoBeca)
    {
        var programa = CrearProgramaConfigurado(cupoTotal, presupuestoTotal);
        programa.Activar(_actorId, _fechaBase);
        var (reserva, _, _) = programa.ReservarPresupuesto(
            Guid.NewGuid(),
            _periodoId.ToString("D"),
            montoBeca,
            "Reserva para beca activa",
            _actorId,
            _fechaBase);
        programa.ConfirmarReservaInterna(reserva.Id, _actorId, _fechaBase);
        programa.ActivarReservaInterna(reserva.Id, _actorId, _fechaBase);
        return programa;
    }

    [Fact]
    public void Debe_GenerarDescripcionesDeMovimientosSinIdentificadoresUuid()
    {
        var patronUuid = new Regex(
            "[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}",
            RegexOptions.IgnoreCase);

        var programa = CrearProgramaConfigurado(cupoTotal: 5, presupuestoTotal: 10000.00m);

        var asignacion = programa.AsignarFondoDonante(
            Guid.Parse("01966000-0000-7000-8000-000000000200"),
            _periodoId.ToString("D"),
            2000.00m,
            _actorId,
            _fechaBase);
        programa.ReajustarAsignacionFondo(asignacion.Id, 1500.00m, _actorId, _fechaBase.AddMinutes(1));
        programa.Activar(_actorId, _fechaBase.AddMinutes(1));

        var (reservaActiva, _, _) = programa.ReservarPresupuesto(
            _referenciaId,
            _periodoId.ToString("D"),
            2000.00m,
            "Reserva presupuestaria para oferta de beca.",
            _actorId,
            _fechaBase.AddMinutes(2));
        programa.ConfirmarReservaInterna(reservaActiva.Id, _actorId, _fechaBase.AddMinutes(3));
        programa.ActivarReservaInterna(reservaActiva.Id, _actorId, _fechaBase.AddMinutes(4));

        var movDesembolso = programa.RegistrarDesembolsoConfirmado(
            _becaId,
            Guid.Parse("01966000-0000-7000-8000-000000000201"),
            _periodoId.ToString("D"),
            500.00m,
            _actorId,
            _fechaBase.AddMinutes(5));
        movDesembolso.Descripcion.Should().Be("Desembolso confirmado de beca.");

        programa.RegistrarSuspensionBeca(
            _becaId,
            Guid.Parse("01966000-0000-7000-8000-000000000202"),
            _periodoId.ToString("D"),
            1500.00m,
            _actorId,
            _fechaBase.AddMinutes(6));
        programa.RegistrarReanudacionBeca(
            _becaId,
            Guid.Parse("01966000-0000-7000-8000-000000000203"),
            _periodoId.ToString("D"),
            1500.00m,
            _actorId,
            _fechaBase.AddMinutes(7));
        programa.RegistrarRevocacionBeca(
            _becaId,
            Guid.Parse("01966000-0000-7000-8000-000000000204"),
            _periodoId.ToString("D"),
            1500.00m,
            false,
            _actorId,
            _fechaBase.AddMinutes(8));

        var (reservaLiberada, _, _) = programa.ReservarPresupuesto(
            Guid.Parse("01966000-0000-7000-8000-000000000205"),
            _periodoId.ToString("D"),
            1000.00m,
            "Reserva presupuestaria para oferta de beca.",
            _actorId,
            _fechaBase.AddMinutes(9));
        programa.LiberarReservaInterna(reservaLiberada.Id, "Oferta declinada", _actorId, _fechaBase.AddMinutes(10));

        var (reservaExpirada, _, _) = programa.ReservarPresupuesto(
            Guid.Parse("01966000-0000-7000-8000-000000000206"),
            _periodoId.ToString("D"),
            1000.00m,
            "Reserva presupuestaria para oferta de beca.",
            _actorId,
            _fechaBase.AddMinutes(11));
        programa.ExpirarReservaPendiente(reservaExpirada.Id, _actorId, _fechaBase.AddMinutes(20));

        programa.MovimientosPresupuestarios.Should().NotBeEmpty();
        foreach (var movimiento in programa.MovimientosPresupuestarios)
        {
            patronUuid.IsMatch(movimiento.Descripcion).Should().BeFalse(
                "la descripción '{0}' del movimiento {1} no debe incluir UUIDs crudos",
                movimiento.Descripcion,
                movimiento.TipoMovimiento);
        }
    }
}
