using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Postulaciones.ObjetosValor;

namespace Ascenso.Postulaciones.Domain.Postulaciones.Entidades;

/// <summary>
/// Dictamen inmutable emitido por el motor de reglas básicas de elegibilidad (RF-04).
/// </summary>
public sealed class VerificacionElegibilidad : EntidadInmutable
{
    private readonly List<DetalleReglaEvaluada> _reglasEvaluadas = [];

    private VerificacionElegibilidad()
    {
    }

    private VerificacionElegibilidad(
        Guid id,
        Guid postulacionId,
        ResultadoElegibilidad resultado,
        bool esElegible,
        string? motivoNoElegibilidad,
        IEnumerable<DetalleReglaEvaluada> reglasEvaluadas,
        Guid usuarioActorId,
        DateTimeOffset fechaVerificacionUtc)
        : base(id, fechaVerificacionUtc, usuarioActorId, postulacionId)
    {
        PostulacionId = postulacionId;
        Resultado = resultado;
        EsElegible = esElegible;
        MotivoNoElegibilidad = motivoNoElegibilidad;
        AnuladaPorCoordinador = false;
        _reglasEvaluadas.AddRange(reglasEvaluadas);
    }

    public Guid PostulacionId { get; private set; }

    public DateTimeOffset FechaVerificacion => FechaCreacion;

    public ResultadoElegibilidad Resultado { get; private set; }

    public bool EsElegible { get; private set; }

    public string? MotivoNoElegibilidad { get; private set; }

    public bool AnuladaPorCoordinador { get; private set; }

    public Guid? CoordinadorAnuladorId { get; private set; }

    public string? JustificacionAnulacion { get; private set; }

    public DateTimeOffset? FechaAnulacion { get; private set; }

    public IReadOnlyCollection<DetalleReglaEvaluada> ReglasEvaluadas => _reglasEvaluadas.AsReadOnly();

    internal static VerificacionElegibilidad Crear(
        Guid postulacionId,
        IReadOnlyCollection<DetalleReglaEvaluada> reglasEvaluadas,
        Guid usuarioActorId,
        DateTimeOffset fechaVerificacion)
    {
        if (postulacionId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de la postulación es obligatorio.", nameof(postulacionId));
        }

        ArgumentNullException.ThrowIfNull(reglasEvaluadas);

        if (reglasEvaluadas.Count == 0)
        {
            throw new ArgumentException("Debe registrarse al menos una regla evaluada.", nameof(reglasEvaluadas));
        }

        var fallosExcluyentes = reglasEvaluadas
            .Where(r => r.EsExcluyente && !r.Cumple)
            .ToArray();

        var esElegible = fallosExcluyentes.Length == 0;
        var resultado = esElegible
            ? ResultadoElegibilidad.Elegible
            : ResultadoElegibilidad.NoElegible;
        var motivo = esElegible
            ? null
            : string.Join("; ", fallosExcluyentes.Select(r => r.Mensaje));

        var fechaUtc = fechaVerificacion.ToUniversalTime();

        return new VerificacionElegibilidad(
            UuidV7.Nuevo(fechaUtc),
            postulacionId,
            resultado,
            esElegible,
            motivo,
            reglasEvaluadas,
            usuarioActorId,
            fechaUtc);
    }
}
