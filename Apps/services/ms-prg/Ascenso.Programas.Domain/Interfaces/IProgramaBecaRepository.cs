using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Programas.Agregados;
using Ascenso.Programas.Domain.Programas.Entidades;

namespace Ascenso.Programas.Domain.Interfaces;

/// <summary>
/// Puerto de persistencia para el agregado <see cref="ProgramaBeca"/>, sus asignaciones presupuestarias,
/// reservas atómicas concurrentes y libro mayor de movimientos.
/// </summary>
public interface IProgramaBecaRepository
{
    Task<ProgramaBeca?> ObtenerPorIdAsync(Guid programaId, CancellationToken cancellationToken = default);

    Task<bool> ExisteCodigoAsync(string codigo, CancellationToken cancellationToken = default);

    Task AgregarAsync(ProgramaBeca programa, CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<ProgramaBeca> Items, int TotalCount)> ConsultarPaginadoAsync(
        int pagina,
        int tamanoPagina,
        EstadoProgramaBeca? estado,
        string? periodoInicialId,
        ModalidadCobertura? modalidadCobertura,
        string? busqueda,
        CancellationToken cancellationToken = default);

    Task<(ProgramaBeca Programa, ReservaPresupuestaria Reserva, MovimientoPresupuestario Movimiento, bool YaExistia)> ReservarPresupuestoAtomicoAsync(
        Guid programaId,
        Guid referenciaExternaId,
        string periodoAcademicoId,
        decimal monto,
        string descripcion,
        Guid usuarioAutorId,
        CancellationToken cancellationToken = default);

    Task<(ProgramaBeca Programa, ReservaPresupuestaria Reserva, MovimientoPresupuestario Movimiento)> ReservarPresupuestoInternoAtomicoAsync(
        Guid programaId,
        TipoReservaPresupuestaria tipoReserva,
        Guid referenciaExternaId,
        string periodoAcademicoId,
        decimal monto,
        int cupos,
        string descripcion,
        Guid usuarioAutorId,
        DateTimeOffset fechaReserva,
        DateTimeOffset expiraEn,
        Guid? correlacionId = null,
        CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<MovimientoPresupuestario> Items, int TotalCount)> ConsultarMovimientosPaginadosAsync(
        Guid programaId,
        int pagina,
        int tamanoPagina,
        TipoMovimientoPresupuestario? tipoMovimiento,
        string? periodoAcademicoId,
        Guid? referenciaExternaId,
        CancellationToken cancellationToken = default);

    Task<bool> BecaEstaSuspendidaEnProgramaAsync(
        Guid programaId,
        Guid becaId,
        CancellationToken cancellationToken = default);

    Task<bool> BecaTieneCierreTerminalEnProgramaAsync(
        Guid programaId,
        Guid becaId,
        CancellationToken cancellationToken = default);

    Task<bool> ReferenciaTieneCierreTerminalEnProgramaAsync(
        Guid programaId,
        Guid referenciaExternaId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<(Guid ReservaId, Guid ProgramaBecaId)>> ObtenerReservasPendientesVencidasAsync(
        DateTimeOffset ahoraUtc,
        int limiteLote = 100,
        CancellationToken cancellationToken = default);

    Task<ResultadoExpiracionReserva?> ExpirarReservaPendienteAtomicaAsync(
        Guid programaId,
        Guid reservaId,
        DateTimeOffset ahoraUtc,
        Guid usuarioSistemaId,
        Guid correlacionId,
        Func<ResultadoExpiracionReserva, CancellationToken, Task>? alExpirarAsync = null,
        CancellationToken cancellationToken = default);
}

public sealed record ResultadoExpiracionReserva(
    Guid EventoId,
    Guid ProgramaBecaId,
    Guid ReservaId,
    Guid ReferenciaExternaId,
    string PeriodoAcademicoId,
    decimal MontoLiberado,
    string Motivo,
    decimal PresupuestoDisponibleResultante,
    int CuposDisponiblesResultantes,
    Guid CorrelacionId,
    DateTimeOffset OcurridoEn,
    int AggregateVersion = 1,
    string Moneda = "USD",
    decimal PresupuestoTotalAsignado = 0.00m,
    decimal MontoDesembolsadoEjecutado = 0.00m,
    decimal ComprometidoOfertasPendientes = 0.00m,
    decimal ComprometidoBecasActivas = 0.00m,
    decimal ComprometidoBecasSuspendidas = 0.00m,
    decimal ReservasRenovacionEnCurso = 0.00m,
    int OfertasPendientes = 0,
    int BecasActivas = 0,
    int BecasSuspendidas = 0,
    int ReservasRenovacion = 0,
    int CupoTotal = 0,
    int CuposOcupadosActivos = 0,
    int CuposSuspendidos = 0,
    int CuposRetenidosEnOfertas = 0);
