using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Excepciones;

namespace Ascenso.Plataforma.Domain.Comunicaciones.Entidades;

/// <summary>
/// Entidad operativa que rastrea un plazo vigilado hasta su cumplimiento o cierre
/// (evaluación de comité en RF-31 y entrega de reporte académico en RN-PLT-06).
/// </summary>
public sealed class PlazoVigilado : EntidadAuditable
{
    public const int LongitudMaximaCodigoExpediente = 40;
    public const int LongitudMaximaNombrePrograma = 200;

    private PlazoVigilado()
    {
    }

    private PlazoVigilado(
        Guid id,
        TipoPlazoVencimiento tipoPlazo,
        Guid referenciaId,
        Guid usuarioDestinatarioId,
        Guid programaBecaId,
        Guid? convocatoriaId,
        string? codigoExpediente,
        string? nombrePrograma,
        Guid? becaId,
        Guid? periodoAcademicoId,
        DateOnly fechaLimite,
        Guid actorId,
        DateTimeOffset ahoraUtc)
        : base(id, ahoraUtc, actorId)
    {
        TipoPlazo = tipoPlazo;
        ReferenciaId = referenciaId;
        UsuarioDestinatarioId = usuarioDestinatarioId;
        ProgramaBecaId = programaBecaId;
        ConvocatoriaId = convocatoriaId;
        CodigoExpediente = codigoExpediente;
        NombrePrograma = nombrePrograma;
        BecaId = becaId;
        PeriodoAcademicoId = periodoAcademicoId;
        FechaLimite = fechaLimite;
        Cumplido = false;
    }

    public TipoPlazoVencimiento TipoPlazo { get; private set; }

    public Guid ReferenciaId { get; private set; }

    public Guid UsuarioDestinatarioId { get; private set; }

    public Guid ProgramaBecaId { get; private set; }

    public Guid? ConvocatoriaId { get; private set; }

    public string? CodigoExpediente { get; private set; }

    public string? NombrePrograma { get; private set; }

    public Guid? BecaId { get; private set; }

    public Guid? PeriodoAcademicoId { get; private set; }

    public DateOnly FechaLimite { get; private set; }

    public bool Cumplido { get; private set; }

    public DateTimeOffset? FechaCumplimiento { get; private set; }

    public static PlazoVigilado Registrar(
        Guid id,
        TipoPlazoVencimiento tipoPlazo,
        Guid referenciaId,
        Guid usuarioDestinatarioId,
        Guid programaBecaId,
        Guid convocatoriaId,
        string codigoExpediente,
        string nombrePrograma,
        DateOnly fechaLimite,
        Guid actorId,
        DateTimeOffset ahoraUtc)
    {
        if (tipoPlazo != TipoPlazoVencimiento.EvaluacionComite)
        {
            throw new NotificacionComiteInvalidaException(
                "El método Registrar corresponde exclusivamente a plazos de evaluación de comité.");
        }

        if (referenciaId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador de asignación es obligatorio.");
        }

        if (usuarioDestinatarioId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador del evaluador es obligatorio.");
        }

        if (programaBecaId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador del programa es obligatorio.");
        }

        if (convocatoriaId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador de la convocatoria es obligatorio.");
        }

        if (fechaLimite == default)
        {
            throw new NotificacionComiteInvalidaException("La fecha límite de evaluación es obligatoria.");
        }

        var expedienteLimpio = ValidarTexto(codigoExpediente, "código de expediente", LongitudMaximaCodigoExpediente);
        var programaLimpio = ValidarTexto(nombrePrograma, "nombre del programa", LongitudMaximaNombrePrograma);

        return new PlazoVigilado(
            id,
            tipoPlazo,
            referenciaId,
            usuarioDestinatarioId,
            programaBecaId,
            convocatoriaId,
            expedienteLimpio,
            programaLimpio,
            becaId: null,
            periodoAcademicoId: null,
            fechaLimite,
            actorId,
            ahoraUtc);
    }

    public static PlazoVigilado RegistrarReporteAcademico(
        Guid id,
        Guid referenciaId,
        Guid becaId,
        Guid periodoAcademicoId,
        Guid programaBecaId,
        Guid usuarioDestinatarioId,
        DateOnly fechaLimite,
        Guid actorId,
        DateTimeOffset ahoraUtc)
    {
        if (referenciaId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador de referencia del plazo académico es obligatorio.");
        }

        if (becaId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador de la beca es obligatorio.");
        }

        if (periodoAcademicoId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador del periodo académico es obligatorio.");
        }

        if (programaBecaId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador del programa es obligatorio.");
        }

        if (usuarioDestinatarioId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador del destinatario es obligatorio.");
        }

        if (fechaLimite == default)
        {
            throw new NotificacionComiteInvalidaException("La fecha límite de entrega es obligatoria.");
        }

        return new PlazoVigilado(
            id,
            TipoPlazoVencimiento.EntregaReporteAcademico,
            referenciaId,
            usuarioDestinatarioId,
            programaBecaId,
            convocatoriaId: null,
            codigoExpediente: null,
            nombrePrograma: null,
            becaId,
            periodoAcademicoId,
            fechaLimite,
            actorId,
            ahoraUtc);
    }

    public void MarcarCumplido(DateTimeOffset ahoraUtc, Guid? actorId = null)
    {
        if (Cumplido)
        {
            return;
        }

        Cumplido = true;
        FechaCumplimiento = ahoraUtc.ToUniversalTime();
        ActualizarAuditoria(actorId ?? UsuarioSistema.Id, ahoraUtc);
    }

    private static string ValidarTexto(string? valor, string nombreCampo, int longitudMaxima)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            throw new NotificacionComiteInvalidaException($"El campo '{nombreCampo}' del plazo vigilado es obligatorio.");
        }

        var limpio = valor.Trim();
        if (limpio.Length > longitudMaxima)
        {
            throw new NotificacionComiteInvalidaException(
                $"El campo '{nombreCampo}' no puede exceder {longitudMaxima} caracteres.");
        }

        return limpio;
    }
}
