using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Excepciones;

namespace Ascenso.Plataforma.Domain.Comunicaciones.Entidades;

/// <summary>
/// Proyección local mínima (sin PII) que relaciona una postulación de <c>MS-POS</c> o una beca de
/// <c>MS-BEC</c> con su postulante titular y su programa. Permite notificar hitos cuyos eventos solo
/// traen el identificador del expediente, como los desembolsos (RF-29 / HU-29A).
/// </summary>
public sealed class ExpedienteDestinatario : EntidadAuditable
{
    public const int LongitudMaximaCodigoExpediente = 40;

    private ExpedienteDestinatario()
    {
    }

    private ExpedienteDestinatario(
        Guid id,
        TipoExpedienteDestinatario tipoExpediente,
        Guid expedienteId,
        Guid postulanteId,
        Guid? programaBecaId,
        Guid? periodoAcademicoId,
        string? codigoExpediente,
        Guid actorId,
        DateTimeOffset ahoraUtc)
        : base(id, ahoraUtc, actorId)
    {
        TipoExpediente = tipoExpediente;
        ExpedienteId = expedienteId;
        PostulanteId = postulanteId;
        ProgramaBecaId = programaBecaId;
        PeriodoAcademicoId = periodoAcademicoId;
        CodigoExpediente = codigoExpediente;
    }

    public TipoExpedienteDestinatario TipoExpediente { get; private set; }

    public Guid ExpedienteId { get; private set; }

    public Guid PostulanteId { get; private set; }

    public Guid? ProgramaBecaId { get; private set; }

    public Guid? PeriodoAcademicoId { get; private set; }

    public string? CodigoExpediente { get; private set; }

    public static ExpedienteDestinatario Registrar(
        Guid id,
        TipoExpedienteDestinatario tipoExpediente,
        Guid expedienteId,
        Guid postulanteId,
        Guid? programaBecaId,
        Guid? periodoAcademicoId,
        string? codigoExpediente,
        Guid actorId,
        DateTimeOffset ahoraUtc)
    {
        if (!Enum.IsDefined(tipoExpediente))
        {
            throw new NotificacionComiteInvalidaException("El tipo de expediente no es válido.");
        }

        if (expedienteId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador del expediente es obligatorio.");
        }

        if (postulanteId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador del postulante titular es obligatorio.");
        }

        return new ExpedienteDestinatario(
            id,
            tipoExpediente,
            expedienteId,
            postulanteId,
            Normalizar(programaBecaId),
            Normalizar(periodoAcademicoId),
            NormalizarCodigo(codigoExpediente),
            actorId,
            ahoraUtc);
    }

    /// <summary>Completa los datos de contexto conocidos sin cambiar el titular del expediente.</summary>
    public void Completar(
        Guid? programaBecaId,
        Guid? periodoAcademicoId,
        string? codigoExpediente,
        Guid actorId,
        DateTimeOffset ahoraUtc)
    {
        var programa = Normalizar(programaBecaId) ?? ProgramaBecaId;
        var periodo = Normalizar(periodoAcademicoId) ?? PeriodoAcademicoId;
        var codigo = NormalizarCodigo(codigoExpediente) ?? CodigoExpediente;

        if (programa == ProgramaBecaId && periodo == PeriodoAcademicoId && codigo == CodigoExpediente)
        {
            return;
        }

        ProgramaBecaId = programa;
        PeriodoAcademicoId = periodo;
        CodigoExpediente = codigo;
        ActualizarAuditoria(actorId, ahoraUtc);
    }

    private static Guid? Normalizar(Guid? valor) =>
        valor is { } id && id != Guid.Empty ? id : null;

    private static string? NormalizarCodigo(string? codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
        {
            return null;
        }

        var limpio = codigo.Trim();
        return limpio.Length <= LongitudMaximaCodigoExpediente
            ? limpio
            : limpio[..LongitudMaximaCodigoExpediente];
    }
}
