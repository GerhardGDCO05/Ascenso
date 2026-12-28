using Ascenso.Contratos.Auditoria;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerBalancePrograma;
using Ascenso.Programas.Application.Programas.EventosIntegracion;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Interfaces;
using Ascenso.Programas.Domain.Programas.Agregados;
using Ascenso.Programas.Domain.Programas.ObjetosValor;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Programas.Application.Tests.Programas;

public sealed class Rf23MovimientoFinancieroApplicationTests
{
    private static readonly Guid _usuarioId = Guid.Parse("01966000-0000-7000-8000-000000001201");
    private static readonly Guid _donanteId = Guid.Parse("01966000-0000-7000-8000-000000001202");
    private static readonly Guid _periodoId = Guid.Parse("01966000-0000-7000-8000-000000001203");
    private static readonly DateTimeOffset _fechaBase = new(2026, 10, 2, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Debe_ExponerBalanceRetrocompatibleConDesgloseDeOfertasYRenovaciones()
    {
        var programa = CrearProgramaActivo(20000.00m, 10);
        programa.ReservarPresupuesto(
            Guid.Parse("01966000-0000-7000-8000-000000001210"),
            _periodoId.ToString("D"),
            3000.00m,
            "Oferta",
            _usuarioId,
            _fechaBase,
            tipoReserva: TipoReservaPresupuestaria.OfertaBeca,
            cupos: 1);
        programa.ReservarPresupuesto(
            Guid.Parse("01966000-0000-7000-8000-000000001211"),
            _periodoId.ToString("D"),
            2000.00m,
            "Renovación",
            _usuarioId,
            _fechaBase.AddMinutes(1),
            tipoReserva: TipoReservaPresupuestaria.Renovacion,
            cupos: 0);

        var repo = Substitute.For<IProgramaBecaRepository>();
        repo.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>()).Returns(programa);
        var handler = new ObtenerBalanceProgramaQueryHandler(repo);

        var balance = await handler.HandleAsync(new ObtenerBalanceProgramaQuery(programa.Id));

        balance.PresupuestoTotalAsignado.Should().Be(20000.00m);
        balance.ComprometidoOfertasPendientes.Should().Be(3000.00m);
        balance.ReservasRenovacionEnCurso.Should().Be(2000.00m);
        balance.PresupuestoReservado.Should().Be(5000.00m);
        balance.PresupuestoDisponible.Should().Be(15000.00m);
    }

    [Theory]
    [InlineData("Oferta rechazada por el postulante", TiposCierreFinancieroPrograma.OfertaRechazada)]
    [InlineData("RECHAZO_EXPRESO", TiposCierreFinancieroPrograma.OfertaRechazada)]
    [InlineData("EXPIRACION_AUTOMATICA_TTL", TiposCierreFinancieroPrograma.OfertaExpirada)]
    [InlineData("Plazo vencido de aceptación", TiposCierreFinancieroPrograma.OfertaExpirada)]
    [InlineData("Oferta anulada por coordinación", TiposCierreFinancieroPrograma.OfertaAnulada)]
    [InlineData("Liberación de reserva solicitada por contrato interno.", TiposCierreFinancieroPrograma.OfertaAnulada)]
    [InlineData("", TiposCierreFinancieroPrograma.OfertaAnulada)]
    [InlineData(null, TiposCierreFinancieroPrograma.OfertaAnulada)]
    public void Debe_ClasificarTipoCierreConformeADec03_SinUsarRevocacionDefinitivaEnOfertas(
        string? motivo,
        string esperado)
    {
        var resultado = FabricaMovimientoFinancieroPrograma.ResolverTipoCierreLiberacion(motivo);

        resultado.Should().Be(esperado);
        resultado.Should().NotBe(TiposCierreFinancieroPrograma.RevocacionDefinitiva);
    }

    [Fact]
    public void Debe_ConstruirSobreConVersion1YSnapshotExactoDeBolsasYConteos()
    {
        var programa = CrearProgramaActivo(15000.00m, 5);
        programa.ReservarPresupuesto(
            Guid.Parse("01966000-0000-7000-8000-000000001220"),
            _periodoId.ToString("D"),
            2500.00m,
            "Oferta pendiente",
            _usuarioId,
            _fechaBase,
            tipoReserva: TipoReservaPresupuestaria.OfertaBeca,
            cupos: 1);
        programa.ReservarPresupuesto(
            Guid.Parse("01966000-0000-7000-8000-000000001221"),
            _periodoId.ToString("D"),
            1500.00m,
            "Renovación en curso",
            _usuarioId,
            _fechaBase.AddMinutes(1),
            tipoReserva: TipoReservaPresupuestaria.Renovacion,
            cupos: 0);

        var movimiento = programa.MovimientosPresupuestarios.Last();
        var sobre = FabricaMovimientoFinancieroPrograma.CrearDesdePrograma(
            programa,
            TiposOperacionFinancieraPrograma.ReservaRenovacion,
            movimiento.PeriodoAcademicoId,
            movimiento.Monto,
            movimiento.Id,
            becaId: null,
            reservaId: programa.ReservasPresupuestarias.Last().Id,
            tipoCierre: null,
            movimiento.CorrelacionId,
            movimiento.FechaMovimiento);

        sobre.Version.Should().Be(1);
        sobre.Producer.Should().Be("ms-prg");
        sobre.AggregateId.Should().Be(programa.Id);
        sobre.AggregateVersion.Should().Be(programa.Version);
        sobre.Payload.TipoOperacion.Should().Be(TiposOperacionFinancieraPrograma.ReservaRenovacion);
        sobre.Payload.Moneda.Should().Be("USD");
        sobre.Payload.ComprometidoOfertasPendientes.Should().Be(2500.00m);
        sobre.Payload.ReservasRenovacionEnCurso.Should().Be(1500.00m);
        sobre.Payload.PresupuestoDisponible.Should().Be(11000.00m);
        sobre.Payload.OfertasPendientes.Should().Be(1);
        sobre.Payload.ReservasRenovacion.Should().Be(1);
        sobre.Payload.CupoTotal.Should().Be(5);
        sobre.Payload.CuposRetenidosEnOfertas.Should().Be(1);
    }

    private static ProgramaBeca CrearProgramaActivo(decimal presupuesto, int cupoTotal)
    {
        var programa = ProgramaBeca.Crear(
            "BECA-RF23-APP",
            "Programa RF23 App",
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
            new CriteriosElegibilidadPrograma(15.00m, 17, 25, 1000.00m, [Guid.Parse("01966000-0000-7000-8000-000000001230")], [Guid.Parse("01966000-0000-7000-8000-000000001231")]),
            new CondicionesPermanencia(15.00m, 4, 1, 20, FrecuenciaReporteAcademico.Semestral, ConsecuenciaIncumplimiento.LlamadoAtencion, 1.00m, 1, false),
            true,
            true,
            _usuarioId,
            _fechaBase);
        programa.Activar(_usuarioId, _fechaBase);
        return programa;
    }
}
