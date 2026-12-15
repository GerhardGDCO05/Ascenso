using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;

namespace Ascenso.Postulaciones.Domain.Postulaciones.Eventos;

/// <summary>
/// Evento de dominio publicado cuando el motor automático dictamina una postulación como NO_ELEGIBLE
/// por incumplimiento de al menos una regla excluyente (RF-04 / RF-29 / RF-35).
/// No expone montos socioeconómicos ni datos del grupo familiar fuera del portal.
/// </summary>
public sealed record class PostulacionDictaminadaNoElegibleEvento : EventoDominio
{
    public PostulacionDictaminadaNoElegibleEvento(
        Guid postulacionId,
        string codigoPostulacion,
        Guid postulanteId,
        Guid convocatoriaId,
        CausaNoElegibilidad causaNoElegibilidad,
        IReadOnlyList<CodigoReglaElegibilidad> codigosReglasIncumplidas,
        string resumenSinPii,
        string urlAccion,
        bool permiteConsultaMensajeria,
        int versionAgregado,
        DateTimeOffset fechaDictamen)
        : base(postulacionId, fechaDictamen)
    {
        PostulacionId = postulacionId;
        CodigoPostulacion = codigoPostulacion;
        PostulanteId = postulanteId;
        ConvocatoriaId = convocatoriaId;
        CausaNoElegibilidad = causaNoElegibilidad;
        CodigosReglasIncumplidas = codigosReglasIncumplidas ?? [];
        ResumenSinPii = resumenSinPii;
        UrlAccion = urlAccion;
        PermiteConsultaMensajeria = permiteConsultaMensajeria;
        VersionAgregado = versionAgregado;
        FechaDictamen = fechaDictamen.ToUniversalTime();
    }

    public Guid PostulacionId { get; }

    public string CodigoPostulacion { get; }

    public Guid PostulanteId { get; }

    public Guid ConvocatoriaId { get; }

    public CausaNoElegibilidad CausaNoElegibilidad { get; }

    public IReadOnlyList<CodigoReglaElegibilidad> CodigosReglasIncumplidas { get; }

    public string ResumenSinPii { get; }

    public string UrlAccion { get; }

    public bool PermiteConsultaMensajeria { get; }

    public int VersionAgregado { get; }

    public DateTimeOffset FechaDictamen { get; }
}
