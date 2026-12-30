using Ascenso.Programas.Domain.Comun;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;

namespace Ascenso.Programas.Domain.Programas.Entidades;

/// <summary>
/// Entidad auditable que representa una reserva pendiente, confirmada, activada o liberada de cupo y saldo presupuestario.
/// </summary>
public sealed class ReservaPresupuestaria : EntidadAuditable<Guid>
{
    public const int DuracionTtlMinutos = 5;

    private ReservaPresupuestaria()
    {
    }

    private ReservaPresupuestaria(
        Guid id,
        Guid programaBecaId,
        TipoReservaPresupuestaria tipoReserva,
        Guid referenciaExternaId,
        string periodoAcademicoId,
        decimal monto,
        int cupos,
        string moneda,
        string descripcion,
        DateTimeOffset fechaReserva,
        DateTimeOffset expiraEn,
        DateTimeOffset fechaCreacion,
        Guid usuarioCreacionId)
        : base(id, fechaCreacion, usuarioCreacionId)
    {
        ProgramaBecaId = programaBecaId;
        TipoReserva = tipoReserva;
        ReferenciaExternaId = referenciaExternaId;
        PeriodoAcademicoId = periodoAcademicoId;
        Monto = monto;
        Cupos = cupos;
        Moneda = moneda;
        Descripcion = descripcion;
        Estado = EstadoReservaPresupuestaria.Reservada;
        FechaReserva = fechaReserva;
        ExpiraEn = expiraEn;
    }

    public Guid ProgramaBecaId { get; private set; }

    public TipoReservaPresupuestaria TipoReserva { get; private set; }

    public Guid ReferenciaExternaId { get; private set; }

    public string PeriodoAcademicoId { get; private set; } = string.Empty;

    public decimal Monto { get; private set; }

    public int Cupos { get; private set; }

    public Guid? BecaId { get; private set; }

    public Guid? BecaAnteriorId { get; private set; }

    public Guid? ReservaAnteriorId { get; private set; }

    public decimal? SaldoAnterior { get; private set; }

    // Mientras no se active la sucesora, el saldo anterior sigue en la bolsa activa.
    public decimal MontoAdicional => Math.Max(0m, Monto - (SaldoAnterior ?? 0m));

    internal void VincularBeca(Guid? becaId, Guid? becaAnteriorId, Guid? reservaAnteriorId, decimal? saldoAnterior)
    {
        BecaId = becaId;
        BecaAnteriorId = becaAnteriorId;
        ReservaAnteriorId = reservaAnteriorId;
        SaldoAnterior = saldoAnterior;
    }

    public string Moneda { get; private set; } = "USD";

    public string Descripcion { get; private set; } = string.Empty;

    public EstadoReservaPresupuestaria Estado { get; private set; }

    public string? MotivoLiberacion { get; private set; }

    public DateTimeOffset FechaReserva { get; private set; }

    public DateTimeOffset ExpiraEn { get; private set; }

    public DateTimeOffset? FechaResolucion { get; private set; }

    public static ReservaPresupuestaria CrearReservada(
        Guid programaBecaId,
        Guid referenciaExternaId,
        string periodoAcademicoId,
        decimal monto,
        string descripcion,
        Guid usuarioCreacionId,
        DateTimeOffset? fechaReserva = null,
        TipoReservaPresupuestaria tipoReserva = TipoReservaPresupuestaria.OfertaBeca,
        int cupos = 1,
        DateTimeOffset? expiraEn = null)
    {
        if (programaBecaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del programa es obligatorio.", nameof(programaBecaId));
        }

        if (!Enum.IsDefined(tipoReserva))
        {
            throw new ArgumentOutOfRangeException(nameof(tipoReserva), "El tipo de reserva no es válido.");
        }

        if (referenciaExternaId == Guid.Empty)
        {
            throw new ArgumentException("La referencia externa de la reserva es obligatoria.", nameof(referenciaExternaId));
        }

        if (string.IsNullOrWhiteSpace(periodoAcademicoId))
        {
            throw new ArgumentException("El período académico de la reserva es obligatorio.", nameof(periodoAcademicoId));
        }

        var montoRedondeado = decimal.Round(monto, 2, MidpointRounding.AwayFromZero);
        if (montoRedondeado <= 0.00m)
        {
            throw new ArgumentOutOfRangeException(nameof(monto), "El monto a reservar debe ser mayor que cero.");
        }

        if (cupos < 0 || (tipoReserva == TipoReservaPresupuestaria.OfertaBeca && cupos < 1))
        {
            throw new ArgumentOutOfRangeException(nameof(cupos), "La cantidad de cupos de la reserva no es válida para el tipo indicado.");
        }

        if (string.IsNullOrWhiteSpace(descripcion))
        {
            throw new ArgumentException("La descripción de la reserva es obligatoria.", nameof(descripcion));
        }

        if (usuarioCreacionId == Guid.Empty)
        {
            throw new ArgumentException("El usuario que solicita la reserva es obligatorio.", nameof(usuarioCreacionId));
        }

        var fechaUtc = (fechaReserva ?? DateTimeOffset.UtcNow).ToUniversalTime();
        var expiraUtc = (expiraEn ?? fechaUtc.AddMinutes(DuracionTtlMinutos)).ToUniversalTime();
        if (expiraUtc <= fechaUtc)
        {
            throw new ArgumentOutOfRangeException(nameof(expiraEn), "La fecha de expiración de la reserva debe ser posterior a su creación.");
        }

        return new ReservaPresupuestaria(
            UuidV7.Nuevo(fechaUtc),
            programaBecaId,
            tipoReserva,
            referenciaExternaId,
            periodoAcademicoId.Trim(),
            montoRedondeado,
            cupos,
            "USD",
            descripcion.Trim(),
            fechaUtc,
            expiraUtc,
            fechaUtc,
            usuarioCreacionId);
    }

    internal void Confirmar(Guid usuarioModificacionId, DateTimeOffset fechaConfirmacion)
    {
        if (Estado != EstadoReservaPresupuestaria.Reservada)
        {
            throw new TransicionEstadoReservaInvalidaException(
                ReferenciaExternaId,
                Estado,
                EstadoReservaPresupuestaria.Confirmada);
        }

        var fechaUtc = fechaConfirmacion.ToUniversalTime();
        Estado = EstadoReservaPresupuestaria.Confirmada;
        FechaResolucion = fechaUtc;
        ActualizarAuditoria(usuarioModificacionId, fechaUtc);
    }

    internal void Liberar(string motivo, Guid usuarioModificacionId, DateTimeOffset fechaLiberacion)
    {
        if (string.IsNullOrWhiteSpace(motivo))
        {
            throw new ArgumentException("El motivo de liberación de la reserva es obligatorio.", nameof(motivo));
        }

        if (Estado != EstadoReservaPresupuestaria.Reservada)
        {
            throw new TransicionEstadoReservaInvalidaException(
                ReferenciaExternaId,
                Estado,
                EstadoReservaPresupuestaria.Liberada);
        }

        var fechaUtc = fechaLiberacion.ToUniversalTime();
        Estado = EstadoReservaPresupuestaria.Liberada;
        MotivoLiberacion = motivo.Trim();
        FechaResolucion = fechaUtc;
        ActualizarAuditoria(usuarioModificacionId, fechaUtc);
    }

    internal void ConfirmarInterna(Guid usuarioModificacionId, DateTimeOffset fechaConfirmacion)
    {
        if (Estado != EstadoReservaPresupuestaria.Reservada)
        {
            throw new TransicionEstadoReservaInvalidaException(
                Id,
                Estado,
                EstadoReservaPresupuestaria.Confirmada);
        }

        var fechaUtc = fechaConfirmacion.ToUniversalTime();
        if (ExpiraEn <= fechaUtc)
        {
            throw new ReservaPresupuestariaExpiradaException(Id, ExpiraEn, fechaUtc);
        }

        Estado = EstadoReservaPresupuestaria.Confirmada;
        FechaResolucion = fechaUtc;
        ActualizarAuditoria(usuarioModificacionId, fechaUtc);
    }

    internal void Activar(Guid usuarioModificacionId, DateTimeOffset fechaActivacion)
    {
        if (Estado != EstadoReservaPresupuestaria.Confirmada)
        {
            throw new TransicionEstadoReservaInvalidaException(
                Id,
                Estado,
                EstadoReservaPresupuestaria.Activada);
        }

        var fechaUtc = fechaActivacion.ToUniversalTime();
        Estado = EstadoReservaPresupuestaria.Activada;
        FechaResolucion = fechaUtc;
        ActualizarAuditoria(usuarioModificacionId, fechaUtc);
    }

    internal void LiberarInterna(string motivo, Guid usuarioModificacionId, DateTimeOffset fechaLiberacion)
    {
        if (string.IsNullOrWhiteSpace(motivo))
        {
            throw new ArgumentException("El motivo de liberación de la reserva es obligatorio.", nameof(motivo));
        }

        if (Estado is not (EstadoReservaPresupuestaria.Reservada
            or EstadoReservaPresupuestaria.Confirmada
            or EstadoReservaPresupuestaria.Activada))
        {
            throw new TransicionEstadoReservaInvalidaException(
                Id,
                Estado,
                EstadoReservaPresupuestaria.Liberada);
        }

        var fechaUtc = fechaLiberacion.ToUniversalTime();
        Estado = EstadoReservaPresupuestaria.Liberada;
        MotivoLiberacion = motivo.Trim();
        FechaResolucion = fechaUtc;
        ActualizarAuditoria(usuarioModificacionId, fechaUtc);
    }

    internal void ExpirarPorTtl(Guid usuarioSistemaId, DateTimeOffset fechaExpiracion)
    {
        if (Estado != EstadoReservaPresupuestaria.Reservada)
        {
            throw new TransicionEstadoReservaInvalidaException(
                Id,
                Estado,
                EstadoReservaPresupuestaria.Liberada);
        }

        var fechaUtc = fechaExpiracion.ToUniversalTime();
        if (ExpiraEn > fechaUtc)
        {
            throw new InvalidOperationException(
                $"La reserva '{Id}' aún no ha vencido (expira en '{ExpiraEn:O}').");
        }

        Estado = EstadoReservaPresupuestaria.Liberada;
        MotivoLiberacion = "EXPIRACION_AUTOMATICA_TTL";
        FechaResolucion = fechaUtc;
        ActualizarAuditoria(usuarioSistemaId, fechaUtc);
    }
}
