using Ascenso.Becas.Domain.Comun;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Otorgamiento.ValueObjects;
using Ascenso.Becas.Domain.Pausas.Datos;
using Ascenso.Becas.Domain.Pausas.Eventos;
using Ascenso.Becas.Domain.Transiciones;

namespace Ascenso.Becas.Domain.Pausas.Agregados;

/// <summary>Solicitud y decisión de pausa de una beca, sin modificar por sí sola la beca.</summary>
public sealed class PausaAplazamiento : AggregateRoot
{
    private PausaAplazamiento()
    {
    }

    private PausaAplazamiento(DatosSolicitudPausa datos, ContextoOperacion contexto)
        : base(Guid.CreateVersion7(), contexto.Fecha, contexto.UsuarioAutorId)
    {
        NumeroSolicitud = datos.NumeroSolicitud.Trim();
        BecaId = datos.BecaId;
        TipoPausa = datos.TipoPausa;
        Motivo = datos.Motivo.Trim();
        FechaInicio = datos.FechaInicio;
        FechaFinEstimada = datos.FechaFinEstimada;
        DuracionPeriodosSolicitada = datos.DuracionPeriodosSolicitada;
        UrlDocumentoSoporteFirebase = datos.UrlDocumentoSoporteFirebase.Trim();
        HashDocumentoSoporteSha256 = datos.HashDocumentoSoporteSha256.ToUpperInvariant();
        TamanioDocumentoSoporteBytes = datos.TamanioDocumentoSoporteBytes;
        TipoMimeDocumentoSoporte = datos.TipoMimeDocumentoSoporte;
        Estado = EstadoPausa.Solicitada;
        SolicitadoPorUsuarioId = contexto.UsuarioAutorId;
        FechaSolicitud = contexto.Fecha;
        RegistrarEventoDominio(new PausaBecaSolicitadaEvento(Id, BecaId,
            TipoPausa, DuracionPeriodosSolicitada, FechaInicio, FechaFinEstimada,
            contexto.CorrelacionId, contexto.Fecha));
    }

    public string NumeroSolicitud { get; private set; } = string.Empty;
    public Guid BecaId { get; private set; }
    public TipoPausa TipoPausa { get; private set; }
    public string Motivo { get; private set; } = string.Empty;
    public string? JustificacionDictamen { get; private set; }
    public DateOnly FechaInicio { get; private set; }
    public DateOnly FechaFinEstimada { get; private set; }
    public DateOnly? FechaFinReal { get; private set; }
    public DateOnly? FechaRevisionObligatoria { get; private set; }
    public int DuracionPeriodosSolicitada { get; private set; }
    public string UrlDocumentoSoporteFirebase { get; private set; } = string.Empty;
    public string HashDocumentoSoporteSha256 { get; private set; } = string.Empty;
    public long TamanioDocumentoSoporteBytes { get; private set; }
    public string TipoMimeDocumentoSoporte { get; private set; } = string.Empty;
    public EstadoPausa Estado { get; private set; }
    public string? RequisitosReactivacion { get; private set; }
    public Guid? ReporteAcademicoReactivacionId { get; private set; }
    public Guid? EvaluacionPermanenciaReactivacionId { get; private set; }
    public Guid SolicitadoPorUsuarioId { get; private set; }
    public Guid? AprobadoPorCoordinadorId { get; private set; }
    public DateTimeOffset FechaSolicitud { get; private set; }
    public DateTimeOffset? FechaAprobacion { get; private set; }
    public Guid? SuspensionDesembolsoId { get; private set; }

    public static PausaAplazamiento Solicitar(DatosSolicitudPausa datos,
        int? duracionMaximaPeriodosPrograma, ContextoOperacion contexto)
    {
        ArgumentNullException.ThrowIfNull(datos);
        ArgumentNullException.ThrowIfNull(contexto);
        if (duracionMaximaPeriodosPrograma is null or <= 0)
            throw new InvalidOperationException("Falta la duración máxima de pausa del programa.");
        if (datos.DuracionPeriodosSolicitada is <= 0
            || datos.DuracionPeriodosSolicitada > duracionMaximaPeriodosPrograma)
            throw new ArgumentOutOfRangeException(nameof(datos),
                "La duración solicitada supera el máximo configurado por el programa.");
        if (string.IsNullOrWhiteSpace(datos.NumeroSolicitud)
            || datos.BecaId == Guid.Empty || !Enum.IsDefined(datos.TipoPausa)
            || string.IsNullOrWhiteSpace(datos.Motivo)
            || datos.Motivo.Trim().Length < 10
            || datos.FechaInicio == default
            || datos.FechaFinEstimada < datos.FechaInicio)
            throw new ArgumentException("Los datos de la pausa son inválidos.", nameof(datos));
        if (!EsReferenciaEstable(datos.UrlDocumentoSoporteFirebase)
            || datos.HashDocumentoSoporteSha256?.Length != 64
            || !datos.HashDocumentoSoporteSha256.All(Uri.IsHexDigit)
            || datos.TamanioDocumentoSoporteBytes <= 0
            || datos.TipoMimeDocumentoSoporte != "application/pdf")
            throw new ArgumentException("El documento de soporte PDF es inválido.", nameof(datos));

        return new PausaAplazamiento(datos, contexto);
    }

    public void IniciarRevision(ContextoOperacion contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        TransicionesPausa.Tabla.Validar(Estado, EstadoPausa.EnRevision);
        Estado = EstadoPausa.EnRevision;
        ActualizarAuditoria(contexto.UsuarioAutorId, contexto.Fecha);
    }

    public void Aprobar(string justificacionDictamen, string requisitosReactivacion,
        DateOnly fechaRevisionObligatoria, ContextoOperacion contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        TransicionesPausa.Tabla.Validar(Estado, EstadoPausa.AprobadaActiva);
        ValidarDictamen(justificacionDictamen);
        if (string.IsNullOrWhiteSpace(requisitosReactivacion)
            || fechaRevisionObligatoria < FechaInicio
            || fechaRevisionObligatoria > FechaFinEstimada)
            throw new ArgumentException("Los requisitos o la fecha de revisión son inválidos.");

        JustificacionDictamen = justificacionDictamen.Trim();
        RequisitosReactivacion = requisitosReactivacion.Trim();
        FechaRevisionObligatoria = fechaRevisionObligatoria;
        AprobadoPorCoordinadorId = contexto.UsuarioAutorId;
        FechaAprobacion = contexto.Fecha;
        Estado = EstadoPausa.AprobadaActiva;
        ActualizarAuditoria(contexto.UsuarioAutorId, contexto.Fecha);
    }

    public void Rechazar(string justificacionDictamen, ContextoOperacion contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        TransicionesPausa.Tabla.Validar(Estado, EstadoPausa.Rechazada);
        ValidarDictamen(justificacionDictamen);
        JustificacionDictamen = justificacionDictamen.Trim();
        Estado = EstadoPausa.Rechazada;
        ActualizarAuditoria(contexto.UsuarioAutorId, contexto.Fecha);
    }

    public void VincularSuspension(Guid suspensionId, ContextoOperacion contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        if (Estado != EstadoPausa.AprobadaActiva || suspensionId == Guid.Empty
            || SuspensionDesembolsoId.HasValue)
            throw new InvalidOperationException("La pausa aprobada exige una única suspensión vigente.");
        SuspensionDesembolsoId = suspensionId;
        ActualizarAuditoria(contexto.UsuarioAutorId, contexto.Fecha);
        RegistrarEventoDominio(new PausaBecaAprobadaEvento(Id, BecaId,
            suspensionId, FechaRevisionObligatoria!.Value,
            contexto.CorrelacionId, contexto.Fecha));
    }

    public void Reactivar(Guid reporteAcademicoId, Guid evaluacionPermanenciaId,
        DateTimeOffset fechaReporte, bool cumpleCondiciones,
        DateOnly fechaFinReal, ContextoOperacion contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        TransicionesPausa.Tabla.Validar(Estado, EstadoPausa.Reactivada);
        if (reporteAcademicoId == Guid.Empty || evaluacionPermanenciaId == Guid.Empty
            || SuspensionDesembolsoId is null || FechaAprobacion is null
            || fechaReporte <= FechaAprobacion
            || fechaReporte > contexto.Fecha
            || !cumpleCondiciones || fechaFinReal < FechaInicio
            || fechaFinReal > DateOnly.FromDateTime(contexto.Fecha.UtcDateTime))
            throw new InvalidOperationException(
                "La reactivación exige un reporte posterior a la aprobación y evaluación académica favorable.");

        ReporteAcademicoReactivacionId = reporteAcademicoId;
        EvaluacionPermanenciaReactivacionId = evaluacionPermanenciaId;
        FechaFinReal = fechaFinReal;
        Estado = EstadoPausa.Reactivada;
        ActualizarAuditoria(contexto.UsuarioAutorId, contexto.Fecha);
        RegistrarEventoDominio(new BecaReactivadaTrasPausaEvento(Id, BecaId,
            SuspensionDesembolsoId.Value, reporteAcademicoId,
            evaluacionPermanenciaId, contexto.CorrelacionId, contexto.Fecha));
    }

    private static void ValidarDictamen(string justificacion)
    {
        if (string.IsNullOrWhiteSpace(justificacion) || justificacion.Trim().Length < 10)
            throw new ArgumentException("El dictamen requiere una justificación de al menos 10 caracteres.", nameof(justificacion));
    }

    private static bool EsReferenciaEstable(string? valor)
        => Uri.TryCreate(valor, UriKind.Absolute, out var referencia)
            && referencia.Scheme is "gs" or "file"
            && string.IsNullOrEmpty(referencia.Query)
            && string.IsNullOrEmpty(referencia.Fragment)
            && !string.IsNullOrWhiteSpace(referencia.AbsolutePath.Trim('/'));
}
