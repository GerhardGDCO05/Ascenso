using Ascenso.Postulaciones.Domain.Comun;

namespace Ascenso.Postulaciones.Domain.Postulaciones.Eventos;

/// <summary>
/// Evento puro de dominio emitido cuando una postulación adjudicable transiciona de
/// <c>EN_EVALUACION</c> al estado terminal <c>OTORGADA</c> (RF-15 / Tabla 3.1).
/// No incluye PII socioeconómica.
/// </summary>
public sealed record class PostulacionOtorgadaEvento : EventoDominio
{
    public PostulacionOtorgadaEvento(
        Guid postulacionId,
        string codigoPostulacion,
        Guid postulanteId,
        Guid convocatoriaId,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        Guid usuarioActorId,
        Guid correlacionId,
        string claveIdempotencia,
        int versionAgregado,
        DateTimeOffset fechaOtorgamiento)
        : base(postulacionId, fechaOtorgamiento)
    {
        PostulacionId = postulacionId;
        CodigoPostulacion = codigoPostulacion;
        PostulanteId = postulanteId;
        ConvocatoriaId = convocatoriaId;
        ProgramaBecaId = programaBecaId;
        PeriodoAcademicoId = periodoAcademicoId;
        UsuarioActorId = usuarioActorId;
        CorrelacionId = correlacionId;
        ClaveIdempotencia = claveIdempotencia;
        VersionAgregado = versionAgregado;
        FechaOtorgamiento = fechaOtorgamiento.ToUniversalTime();
    }

    public Guid PostulacionId { get; }

    public string CodigoPostulacion { get; }

    public Guid PostulanteId { get; }

    public Guid ConvocatoriaId { get; }

    public Guid ProgramaBecaId { get; }

    public Guid PeriodoAcademicoId { get; }

    public Guid UsuarioActorId { get; }

    public Guid CorrelacionId { get; }

    public string ClaveIdempotencia { get; }

    public int VersionAgregado { get; }

    public DateTimeOffset FechaOtorgamiento { get; }
}
