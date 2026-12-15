using Ascenso.Postulaciones.Domain.Comun;

namespace Ascenso.Postulaciones.Domain.Postulaciones.Eventos;

/// <summary>
/// Evento de dominio publicado cuando una postulación supera la compuerta de verificación
/// y transiciona automáticamente a EN_EVALUACION (RF-04 / RF-29 / RF-35).
/// </summary>
public sealed record class PostulacionElegibleParaEvaluacionEvento : EventoDominio
{
    public PostulacionElegibleParaEvaluacionEvento(
        Guid postulacionId,
        string codigoPostulacion,
        Guid postulanteId,
        Guid convocatoriaId,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        DateTimeOffset fechaTransicion)
        : base(postulacionId, fechaTransicion)
    {
        PostulacionId = postulacionId;
        CodigoPostulacion = codigoPostulacion;
        PostulanteId = postulanteId;
        ConvocatoriaId = convocatoriaId;
        ProgramaBecaId = programaBecaId;
        PeriodoAcademicoId = periodoAcademicoId;
        FechaTransicion = fechaTransicion.ToUniversalTime();
    }

    public Guid PostulacionId { get; }

    public string CodigoPostulacion { get; }

    public Guid PostulanteId { get; }

    public Guid ConvocatoriaId { get; }

    public Guid ProgramaBecaId { get; }

    public Guid PeriodoAcademicoId { get; }

    public DateTimeOffset FechaTransicion { get; }
}
