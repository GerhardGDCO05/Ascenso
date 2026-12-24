using Ascenso.Programas.Domain.Comun;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;
using Ascenso.Programas.Domain.Programas.Agregados;
using Ascenso.Programas.Domain.Programas.Entidades;
using Ascenso.Programas.Domain.Programas.ObjetosValor;
using FluentAssertions;

namespace Ascenso.Programas.Domain.Tests.Programas;

public sealed class ReservasInternasDomainTests
{
    private static readonly Guid _usuarioPruebaId = Guid.Parse("01966000-0000-7000-8000-000000000291");
    private static readonly DateTimeOffset _fechaFija = new(2026, 5, 10, 14, 0, 0, TimeSpan.Zero);

    private static ProgramaBeca CrearProgramaActivo(
        decimal presupuesto = 10000.00m,
        int cupoTotal = 4)
    {
        var programa = ProgramaBeca.Crear(
            "BECA-INT-01",
            "Beca Contrato Interno",
            "Programa para pruebas de reservas internas.",
            new PoliticaCobertura(ModalidadCobertura.Total, 100.00m, 0.00m, "USD"),
            cupoTotal,
            8,
            "2026-1",
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 31),
            permiteAcumulacion: false,
            requiereCompromisoFirmado: true,
            terminosCompromisoEspecial: null,
            _usuarioPruebaId,
            _fechaFija);

        programa.AsignarFondoDonante(
            Guid.Parse("01966000-0000-7000-8000-000000000292"),
            "2026-1",
            presupuesto,
            _usuarioPruebaId,
            _fechaFija);

        programa.ConfigurarElegibilidadYPermanencia(
            new CriteriosElegibilidadPrograma(
                15.00m,
                17,
                25,
                1200.00m,
                [Guid.Parse("01966000-0000-7000-8000-000000000293")],
                [Guid.Parse("01966000-0000-7000-8000-000000000294")]),
            new CondicionesPermanencia(
                14.00m,
                4,
                1,
                10,
                FrecuenciaReporteAcademico.Semestral,
                ConsecuenciaIncumplimiento.Suspension,
                0.50m,
                2,
                true),
            todasLasUniversidadesTienenConvenioVigente: true,
            todasLasCarrerasSonElegibles: true,
            _usuarioPruebaId,
            _fechaFija);

        programa.Activar(_usuarioPruebaId, _fechaFija);
        return programa;
    }

    [Fact]
    public void Debe_CrearReservaConTipoCuposYExpiracionPorDefectoDeCincoMinutos()
    {
        var programaId = UuidV7.Nuevo(_fechaFija);
        var referenciaId = UuidV7.Nuevo(_fechaFija);

        var reservaOferta = ReservaPresupuestaria.CrearReservada(
            programaId,
            referenciaId,
            "2026-1",
            2500.00m,
            "Reserva oferta",
            _usuarioPruebaId,
            _fechaFija,
            TipoReservaPresupuestaria.OfertaBeca,
            cupos: 1);

        reservaOferta.TipoReserva.Should().Be(TipoReservaPresupuestaria.OfertaBeca);
        reservaOferta.Cupos.Should().Be(1);
        reservaOferta.ExpiraEn.Should().Be(_fechaFija.AddMinutes(5));
        reservaOferta.Estado.Should().Be(EstadoReservaPresupuestaria.Reservada);

        var reservaRenovacion = ReservaPresupuestaria.CrearReservada(
            programaId,
            UuidV7.Nuevo(_fechaFija),
            "2026-1",
            1800.00m,
            "Reserva renovación",
            _usuarioPruebaId,
            _fechaFija,
            TipoReservaPresupuestaria.Renovacion,
            cupos: 0);

        reservaRenovacion.TipoReserva.Should().Be(TipoReservaPresupuestaria.Renovacion);
        reservaRenovacion.Cupos.Should().Be(0);
    }

    [Fact]
    public void Debe_ConfirmarYActivarReservaInterna_TransfiriendoAComprometidoActivasSinDobleDescuento()
    {
        var programa = CrearProgramaActivo(presupuesto: 10000.00m, cupoTotal: 4);
        var referenciaId = UuidV7.Nuevo(_fechaFija);

        var (reserva, _, _) = programa.ReservarPresupuesto(
            referenciaId,
            "2026-1",
            2500.00m,
            "Reserva oferta beca",
            _usuarioPruebaId,
            _fechaFija);

        var disponibleTrasReserva = programa.PresupuestoDisponible;
        var cuposTrasReserva = programa.CuposDisponibles;

        disponibleTrasReserva.Should().Be(7500.00m);
        cuposTrasReserva.Should().Be(3);

        var (reservaConfirmada, movConfirmacion) = programa.ConfirmarReservaInterna(
            reserva.Id,
            _usuarioPruebaId,
            _fechaFija.AddMinutes(1));

        reservaConfirmada.Estado.Should().Be(EstadoReservaPresupuestaria.Confirmada);
        movConfirmacion.TipoMovimiento.Should().Be(TipoMovimientoPresupuestario.ConfirmacionReserva);
        programa.PresupuestoReservado.Should().Be(2500.00m);
        programa.ComprometidoBecasActivas.Should().Be(0.00m);
        programa.PresupuestoDisponible.Should().Be(disponibleTrasReserva);
        programa.CuposDisponibles.Should().Be(cuposTrasReserva);

        var (reservaActivada, movActivacion) = programa.ActivarReservaInterna(
            reserva.Id,
            _usuarioPruebaId,
            _fechaFija.AddMinutes(2));

        reservaActivada.Estado.Should().Be(EstadoReservaPresupuestaria.Activada);
        movActivacion.TipoMovimiento.Should().Be(TipoMovimientoPresupuestario.ActivacionBeca);
        programa.PresupuestoReservado.Should().Be(0.00m);
        programa.ComprometidoBecasActivas.Should().Be(2500.00m);
        programa.PresupuestoEjecutado.Should().Be(0.00m);
        programa.CuposReservados.Should().Be(0);
        programa.CuposOcupados.Should().Be(1);

        // Invariante crítica: cero doble descuento al pasar de CONFIRMADA -> ACTIVADA.
        programa.PresupuestoDisponible.Should().Be(disponibleTrasReserva);
        programa.CuposDisponibles.Should().Be(cuposTrasReserva);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Debe_LiberarReservaInternaDesdeReservadaOConfirmada_RestituyendoDisponibilidad(
        bool confirmarAntesDeLiberar)
    {
        var programa = CrearProgramaActivo(presupuesto: 10000.00m, cupoTotal: 4);
        var (reserva, _, _) = programa.ReservarPresupuesto(
            UuidV7.Nuevo(_fechaFija),
            "2026-1",
            3000.00m,
            "Reserva oferta",
            _usuarioPruebaId,
            _fechaFija);

        if (confirmarAntesDeLiberar)
        {
            programa.ConfirmarReservaInterna(reserva.Id, _usuarioPruebaId, _fechaFija.AddMinutes(1));
        }

        var (reservaLiberada, movLiberacion) = programa.LiberarReservaInterna(
            reserva.Id,
            "Oferta declinada",
            _usuarioPruebaId,
            _fechaFija.AddMinutes(2));

        reservaLiberada.Estado.Should().Be(EstadoReservaPresupuestaria.Liberada);
        movLiberacion.TipoMovimiento.Should().Be(TipoMovimientoPresupuestario.LiberacionReserva);
        programa.PresupuestoReservado.Should().Be(0.00m);
        programa.ComprometidoBecasActivas.Should().Be(0.00m);
        programa.CuposReservados.Should().Be(0);
        programa.CuposOcupados.Should().Be(0);
        programa.PresupuestoDisponible.Should().Be(10000.00m);
        programa.CuposDisponibles.Should().Be(4);
    }

    [Fact]
    public void Debe_RechazarTransicionesInvalidasEnReservaInterna_ConTransicionEstadoReservaInvalida()
    {
        var programa = CrearProgramaActivo(presupuesto: 10000.00m, cupoTotal: 4);
        var (reserva, _, _) = programa.ReservarPresupuesto(
            UuidV7.Nuevo(_fechaFija),
            "2026-1",
            2000.00m,
            "Reserva oferta",
            _usuarioPruebaId,
            _fechaFija);

        // No puede activar sin confirmar primero.
        var activarDesdeReservada = () => programa.ActivarReservaInterna(reserva.Id, _usuarioPruebaId, _fechaFija);
        activarDesdeReservada.Should().Throw<TransicionEstadoReservaInvalidaException>()
            .Which.Codigo.Should().Be("TRANSICION_ESTADO_RESERVA_INVALIDA");

        programa.ConfirmarReservaInterna(reserva.Id, _usuarioPruebaId, _fechaFija.AddMinutes(1));
        programa.ActivarReservaInterna(reserva.Id, _usuarioPruebaId, _fechaFija.AddMinutes(2));

        // No puede confirmar una reserva ya activada.
        var confirmarDesdeActivada = () => programa.ConfirmarReservaInterna(reserva.Id, _usuarioPruebaId, _fechaFija.AddMinutes(3));
        confirmarDesdeActivada.Should().Throw<TransicionEstadoReservaInvalidaException>()
            .Which.Codigo.Should().Be("TRANSICION_ESTADO_RESERVA_INVALIDA");

        // Puede liberar desde activada en cierre acordado, restituyendo comprometido activo y cupo ocupado.
        var (reservaLiberada, movLiberacion) = programa.LiberarReservaInterna(
            reserva.Id,
            "Revocación definitiva acordada",
            _usuarioPruebaId,
            _fechaFija.AddMinutes(3));
        reservaLiberada.Estado.Should().Be(EstadoReservaPresupuestaria.Liberada);
        movLiberacion.TipoMovimiento.Should().Be(TipoMovimientoPresupuestario.LiberacionReserva);
        programa.ComprometidoBecasActivas.Should().Be(0.00m);
        programa.CuposOcupados.Should().Be(0);
        programa.PresupuestoDisponible.Should().Be(10000.00m);
        programa.CuposDisponibles.Should().Be(4);

        // No puede volver a liberar una reserva ya liberada.
        var liberarDesdeLiberada = () => programa.LiberarReservaInterna(reserva.Id, "Intento duplicado", _usuarioPruebaId, _fechaFija.AddMinutes(4));
        liberarDesdeLiberada.Should().Throw<TransicionEstadoReservaInvalidaException>()
            .Which.Codigo.Should().Be("TRANSICION_ESTADO_RESERVA_INVALIDA");
    }

    [Fact]
    public void Debe_RechazarLiberacionDesdeActivada_CuandoYaFueLiquidadaOAcumuladoresInsuficientes()
    {
        var programa = CrearProgramaActivo(presupuesto: 10000.00m, cupoTotal: 4);
        var (reserva, _, _) = programa.ReservarPresupuesto(
            UuidV7.Nuevo(_fechaFija),
            "2026-1",
            2000.00m,
            "Reserva oferta",
            _usuarioPruebaId,
            _fechaFija);

        programa.ConfirmarReservaInterna(reserva.Id, _usuarioPruebaId, _fechaFija.AddMinutes(1));
        programa.ActivarReservaInterna(reserva.Id, _usuarioPruebaId, _fechaFija.AddMinutes(2));

        // Si ya fue liquidada por movimiento terminal, rechaza con 409 RESERVA_YA_LIQUIDADA_POR_MOVIMIENTO sin mutar estado.
        var yaLiquidada = () => programa.LiberarReservaInterna(
            reserva.Id,
            "Intento doble cierre",
            _usuarioPruebaId,
            _fechaFija.AddMinutes(3),
            yaLiquidadaPorMovimientoTerminal: true);
        yaLiquidada.Should().Throw<ReservaYaLiquidadaPorMovimientoException>()
            .Which.Codigo.Should().Be("RESERVA_YA_LIQUIDADA_POR_MOVIMIENTO");
        reserva.Estado.Should().Be(EstadoReservaPresupuestaria.Activada);

        // Si ya hubo un desembolso parcial, ComprometidoBecasActivas < reserva.Monto -> 409 SALDO_COMPROMETIDO_INSUFICIENTE.
        programa.RegistrarDesembolsoConfirmado(
            UuidV7.Nuevo(_fechaFija),
            UuidV7.Nuevo(_fechaFija),
            "2026-1",
            500.00m,
            _usuarioPruebaId,
            _fechaFija.AddMinutes(4));

        var saldoInsuficiente = () => programa.LiberarReservaInterna(
            reserva.Id,
            "Cierre con saldo parcial",
            _usuarioPruebaId,
            _fechaFija.AddMinutes(5));
        saldoInsuficiente.Should().Throw<SaldoComprometidoInsuficienteException>()
            .Which.Codigo.Should().Be("SALDO_COMPROMETIDO_INSUFICIENTE");
        reserva.Estado.Should().Be(EstadoReservaPresupuestaria.Activada);
    }
}
