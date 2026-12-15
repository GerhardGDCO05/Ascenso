using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;

namespace Ascenso.Postulaciones.Domain.Postulaciones.Eventos;

/// <summary>
/// Evento de dominio publicado cuando un coordinador (o Dirección por delegación) anula
/// excepcionalmente un dictamen de no elegibilidad (RF-04 / RF-29 / RF-35 / DEC-09).
/// </summary>
public sealed record class ElegibilidadAnuladaPorExcepcionEvento : EventoDominio
{
    public ElegibilidadAnuladaPorExcepcionEvento(
        Guid postulacionId,
        string codigoPostulacion,
        Guid postulanteId,
        Guid convocatoriaId,
        Guid verificacionElegibilidadId,
        Guid coordinadorAnuladorId,
        string justificacionAnulacion,
        EstadoPostulacion estadoResultante,
        string urlAccion,
        int versionAgregado,
        DateTimeOffset fechaAnulacion)
        : base(postulacionId, fechaAnulacion)
    {
        PostulacionId = postulacionId;
        CodigoPostulacion = codigoPostulacion;
        PostulanteId = postulanteId;
        ConvocatoriaId = convocatoriaId;
        VerificacionElegibilidadId = verificacionElegibilidadId;
        CoordinadorAnuladorId = coordinadorAnuladorId;
        JustificacionAnulacion = justificacionAnulacion;
        EstadoResultante = estadoResultante;
        UrlAccion = urlAccion;
        VersionAgregado = versionAgregado;
        FechaAnulacion = fechaAnulacion.ToUniversalTime();
    }

    public Guid PostulacionId { get; }

    public string CodigoPostulacion { get; }

    public Guid PostulanteId { get; }

    public Guid ConvocatoriaId { get; }

    public Guid VerificacionElegibilidadId { get; }

    public Guid CoordinadorAnuladorId { get; }

    public string JustificacionAnulacion { get; }

    public EstadoPostulacion EstadoResultante { get; }

    public string UrlAccion { get; }

    public int VersionAgregado { get; }

    public DateTimeOffset FechaAnulacion { get; }
}
