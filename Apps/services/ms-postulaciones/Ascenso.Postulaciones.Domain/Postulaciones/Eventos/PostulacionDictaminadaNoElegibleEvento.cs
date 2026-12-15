using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;

namespace Ascenso.Postulaciones.Domain.Postulaciones.Eventos;

/// <summary>
/// Evento de dominio publicado cuando el motor automático dictamina una postulación como NO_ELEGIBLE
/// por incumplimiento de al menos una regla excluyente (RF-04 / RF-29 / RF-35).
/// </summary>
public sealed record class PostulacionDictaminadaNoElegibleEvento : EventoDominio
{
    public PostulacionDictaminadaNoElegibleEvento(
        Guid postulacionId,
        string codigoPostulacion,
        Guid postulanteId,
        Guid convocatoriaId,
        CausaNoElegibilidad causaNoElegibilidad,
        string motivoNoElegibilidad,
        DateTimeOffset fechaDictamen)
        : base(postulacionId, fechaDictamen)
    {
        PostulacionId = postulacionId;
        CodigoPostulacion = codigoPostulacion;
        PostulanteId = postulanteId;
        ConvocatoriaId = convocatoriaId;
        CausaNoElegibilidad = causaNoElegibilidad;
        MotivoNoElegibilidad = motivoNoElegibilidad;
        FechaDictamen = fechaDictamen.ToUniversalTime();
    }

    public Guid PostulacionId { get; }

    public string CodigoPostulacion { get; }

    public Guid PostulanteId { get; }

    public Guid ConvocatoriaId { get; }

    public CausaNoElegibilidad CausaNoElegibilidad { get; }

    public string MotivoNoElegibilidad { get; }

    public DateTimeOffset FechaDictamen { get; }
}
