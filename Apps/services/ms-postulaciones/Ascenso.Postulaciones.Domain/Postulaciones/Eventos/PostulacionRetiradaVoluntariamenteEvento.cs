using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;

namespace Ascenso.Postulaciones.Domain.Postulaciones.Eventos;

/// <summary>
/// Evento de dominio publicado cuando un postulante retira voluntariamente su postulación
/// antes del inicio de la evaluación (RF-05 / RF-29 / RF-30 / RF-35).
/// No incluye PII socioeconómica.
/// </summary>
public sealed record class PostulacionRetiradaVoluntariamenteEvento : EventoDominio
{
    public PostulacionRetiradaVoluntariamenteEvento(
        Guid postulacionId,
        string codigoPostulacion,
        Guid postulanteId,
        Guid convocatoriaId,
        EstadoPostulacion estadoAnterior,
        int versionAgregado,
        DateTimeOffset fechaRetiro)
        : base(postulacionId, fechaRetiro)
    {
        PostulacionId = postulacionId;
        CodigoPostulacion = codigoPostulacion;
        PostulanteId = postulanteId;
        ConvocatoriaId = convocatoriaId;
        EstadoAnterior = estadoAnterior;
        VersionAgregado = versionAgregado;
        FechaRetiro = fechaRetiro.ToUniversalTime();
    }

    public Guid PostulacionId { get; }

    public string CodigoPostulacion { get; }

    public Guid PostulanteId { get; }

    public Guid ConvocatoriaId { get; }

    public EstadoPostulacion EstadoAnterior { get; }

    public int VersionAgregado { get; }

    public DateTimeOffset FechaRetiro { get; }
}
