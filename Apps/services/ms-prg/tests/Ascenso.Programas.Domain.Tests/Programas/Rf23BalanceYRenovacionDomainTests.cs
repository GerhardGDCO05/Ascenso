using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;
using Ascenso.Programas.Domain.Programas.Agregados;
using Ascenso.Programas.Domain.Programas.ObjetosValor;
using FluentAssertions;

namespace Ascenso.Programas.Domain.Tests.Programas;

public sealed class Rf23BalanceYRenovacionDomainTests
{
    private static readonly Guid _usuarioId = Guid.Parse("01966000-0000-7000-8000-000000001101");
    private static readonly Guid _donanteId = Guid.Parse("01966000-0000-7000-8000-000000001102");
    private static readonly Guid _periodoId = Guid.Parse("01966000-0000-7000-8000-000000001103");
    private static readonly DateTimeOffset _fechaBase = new(2026, 10, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Debe_SepararBolsaDeRenovacionesDeOfertasPendientes_YRespetarDisponibilidadRnPrg03()
    {
        var programa = CrearProgramaActivo(10000.00m, 5);
        var ofertaRef = Guid.Parse("01966000-0000-7000-8000-000000001110");
        var renovRef = Guid.Parse("01966000-0000-7000-8000-000000001111");

        var (reservaOferta, _, _) = programa.ReservarPresupuesto(
            ofertaRef,
            _periodoId.ToString("D"),
            2000.00m,
            "Reserva oferta",
            _usuarioId,
            _fechaBase,
            tipoReserva: TipoReservaPresupuestaria.OfertaBeca,
            cupos: 1);

        var (reservaRenovacion, _, _) = programa.ReservarPresupuesto(
            renovRef,
            _periodoId.ToString("D"),
            1500.00m,
            "Reserva renovación",
            _usuarioId,
            _fechaBase.AddMinutes(1),
            tipoReserva: TipoReservaPresupuestaria.Renovacion,
            cupos: 0);

        programa.ComprometidoOfertasPendientes.Should().Be(2000.00m);
        programa.PresupuestoReservado.Should().Be(2000.00m);
        programa.ReservasRenovacionEnCurso.Should().Be(1500.00m);
        programa.PresupuestoDisponible.Should().Be(6500.00m);
        programa.CuposReservados.Should().Be(1);

        // Activar renovación descuenta de ReservasRenovacionEnCurso sin tocar PresupuestoReservado ni PresupuestoDisponible
        programa.ConfirmarReservaInterna(reservaRenovacion.Id, _usuarioId, _fechaBase.AddMinutes(2));
        programa.ActivarReservaInterna(reservaRenovacion.Id, _usuarioId, _fechaBase.AddMinutes(3));

        programa.ReservasRenovacionEnCurso.Should().Be(0.00m);
        programa.ComprometidoOfertasPendientes.Should().Be(2000.00m);
        programa.ComprometidoBecasActivas.Should().Be(1500.00m);
        programa.PresupuestoDisponible.Should().Be(6500.00m);

        // Liberar oferta descuenta de PresupuestoReservado
        programa.LiberarReservaInterna(reservaOferta.Id, "OFERTA_RECHAZADA", _usuarioId, _fechaBase.AddMinutes(4));
        programa.ComprometidoOfertasPendientes.Should().Be(0.00m);
        programa.PresupuestoDisponible.Should().Be(8500.00m);
    }

    [Fact]
    public void Debe_ExpirarYLiberarReservaDeRenovacion_DescontandoDeReservasRenovacionEnCurso()
    {
        var programa = CrearProgramaActivo(10000.00m, 5);
        var renovRef1 = Guid.Parse("01966000-0000-7000-8000-000000001120");
        var renovRef2 = Guid.Parse("01966000-0000-7000-8000-000000001121");

        var (r1, _, _) = programa.ReservarPresupuesto(
            renovRef1,
            _periodoId.ToString("D"),
            1000.00m,
            "Renovación 1",
            _usuarioId,
            _fechaBase,
            tipoReserva: TipoReservaPresupuestaria.Renovacion,
            cupos: 0);

        var (r2, _, _) = programa.ReservarPresupuesto(
            renovRef2,
            _periodoId.ToString("D"),
            1200.00m,
            "Renovación 2",
            _usuarioId,
            _fechaBase,
            tipoReserva: TipoReservaPresupuestaria.Renovacion,
            cupos: 0);

        programa.ReservasRenovacionEnCurso.Should().Be(2200.00m);

        var expirada = programa.ExpirarReservaPendiente(r1.Id, _usuarioId, _fechaBase.AddMinutes(10));
        expirada.Should().NotBeNull();
        programa.ReservasRenovacionEnCurso.Should().Be(1200.00m);
        programa.PresupuestoDisponible.Should().Be(8800.00m);

        programa.LiberarReservaInterna(r2.Id, "OFERTA_ANULADA", _usuarioId, _fechaBase.AddMinutes(11));
        programa.ReservasRenovacionEnCurso.Should().Be(0.00m);
        programa.PresupuestoDisponible.Should().Be(10000.00m);
    }

    [Fact]
    public void Debe_RechazarReajusteDeDonante_CuandoComprometeReservasRenovacionEnCurso()
    {
        var programa = ProgramaBeca.Crear(
            "BECA-RF23-02",
            "Programa RF23 Reajuste",
            "Descripción",
            new PoliticaCobertura(ModalidadCobertura.MontoFijo, 0.00m, 1000.00m, "USD"),
            3,
            4,
            _periodoId.ToString("D"),
            new DateOnly(2026, 1, 1),
            new DateOnly(2028, 12, 31),
            false,
            true,
            null,
            _usuarioId,
            _fechaBase);

        var asignacion = programa.AsignarFondoDonante(_donanteId, _periodoId.ToString("D"), 5000.00m, _usuarioId, _fechaBase);
        programa.ConfigurarElegibilidadYPermanencia(
            new CriteriosElegibilidadPrograma(15.00m, 17, 25, 1000.00m, [Guid.Parse("01966000-0000-7000-8000-000000001130")], [Guid.Parse("01966000-0000-7000-8000-000000001131")]),
            new CondicionesPermanencia(15.00m, 4, 1, 20, FrecuenciaReporteAcademico.Semestral, ConsecuenciaIncumplimiento.LlamadoAtencion, 1.00m, 1, false),
            true,
            true,
            _usuarioId,
            _fechaBase);

        programa.ReservarPresupuesto(
            Guid.Parse("01966000-0000-7000-8000-000000001132"),
            _periodoId.ToString("D"),
            3000.00m,
            "Renovación en curso",
            _usuarioId,
            _fechaBase,
            tipoReserva: TipoReservaPresupuestaria.Renovacion,
            cupos: 0);

        var accion = () => programa.ReajustarAsignacionFondo(asignacion.Id, 2500.00m, _usuarioId, _fechaBase.AddMinutes(1));
        accion.Should().Throw<PresupuestoEnEjecucionException>();
    }

    private static ProgramaBeca CrearProgramaActivo(decimal presupuesto, int cupoTotal)
    {
        var programa = ProgramaBeca.Crear(
            "BECA-RF23-01",
            "Programa RF23",
            "Descripción",
            new PoliticaCobertura(ModalidadCobertura.MontoFijo, 0.00m, 1000.00m, "USD"),
            cupoTotal,
            4,
            _periodoId.ToString("D"),
            new DateOnly(2026, 1, 1),
            new DateOnly(2028, 12, 31),
            false,
            true,
            null,
            _usuarioId,
            _fechaBase);

        programa.AsignarFondoDonante(_donanteId, _periodoId.ToString("D"), presupuesto, _usuarioId, _fechaBase);
        programa.ConfigurarElegibilidadYPermanencia(
            new CriteriosElegibilidadPrograma(15.00m, 17, 25, 1000.00m, [Guid.Parse("01966000-0000-7000-8000-000000001140")], [Guid.Parse("01966000-0000-7000-8000-000000001141")]),
            new CondicionesPermanencia(15.00m, 4, 1, 20, FrecuenciaReporteAcademico.Semestral, ConsecuenciaIncumplimiento.LlamadoAtencion, 1.00m, 1, false),
            true,
            true,
            _usuarioId,
            _fechaBase);
        programa.Activar(_usuarioId, _fechaBase);
        return programa;
    }
}
