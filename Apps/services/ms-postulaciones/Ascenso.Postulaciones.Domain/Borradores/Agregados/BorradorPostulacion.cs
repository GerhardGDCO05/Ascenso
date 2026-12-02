using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;

namespace Ascenso.Postulaciones.Domain.Borradores.Agregados;

/// <summary>
/// Espacio temporal de trabajo previo al envío formal de una postulación (DEC-01).
/// Conserva el UUID que promoverá a <c>Postulacion</c> al completarse la carga de documentos.
/// </summary>
public sealed class BorradorPostulacion : AggregateRoot
{
    private BorradorPostulacion()
    {
    }

    private BorradorPostulacion(
        Guid postulanteId,
        Guid convocatoriaId,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        Guid usuarioCreacionId,
        DateTimeOffset fechaCreacion)
        : base(UuidV7.Nuevo(), fechaCreacion, usuarioCreacionId)
    {
        PostulanteId = postulanteId;
        ConvocatoriaId = convocatoriaId;
        ProgramaBecaId = programaBecaId;
        PeriodoAcademicoId = periodoAcademicoId;
        Estado = EstadoBorrador.EnProgreso;
    }

    public Guid PostulanteId { get; private set; }

    public Guid ConvocatoriaId { get; private set; }

    public Guid ProgramaBecaId { get; private set; }

    public Guid PeriodoAcademicoId { get; private set; }

    public EstadoBorrador Estado { get; private set; }

    public static BorradorPostulacion Crear(
        Guid postulanteId,
        Guid convocatoriaId,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        Guid usuarioCreacionId,
        DateTimeOffset fechaCreacion)
    {
        if (postulanteId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del postulante es obligatorio.", nameof(postulanteId));
        }

        if (convocatoriaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de la convocatoria es obligatorio.", nameof(convocatoriaId));
        }

        if (programaBecaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del programa de becas es obligatorio.", nameof(programaBecaId));
        }

        if (periodoAcademicoId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del periodo académico es obligatorio.", nameof(periodoAcademicoId));
        }

        if (usuarioCreacionId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del usuario creador es obligatorio.", nameof(usuarioCreacionId));
        }

        return new BorradorPostulacion(
            postulanteId,
            convocatoriaId,
            programaBecaId,
            periodoAcademicoId,
            usuarioCreacionId,
            fechaCreacion);
    }

    public bool EstaEnProgreso() => Estado == EstadoBorrador.EnProgreso;

    public bool FueEnviado() => Estado == EstadoBorrador.Enviado;

    public void MarcarComoEnviado(Guid usuarioModificacionId, DateTimeOffset fechaModificacion)
    {
        if (Estado != EstadoBorrador.EnProgreso)
        {
            throw new InvalidOperationException(
                "Solo un borrador en progreso puede marcarse como enviado.");
        }

        Estado = EstadoBorrador.Enviado;
        ActualizarAuditoria(usuarioModificacionId, fechaModificacion);
    }
}
