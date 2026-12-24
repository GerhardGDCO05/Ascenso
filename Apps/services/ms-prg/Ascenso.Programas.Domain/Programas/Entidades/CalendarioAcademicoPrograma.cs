using Ascenso.Programas.Domain.Comun;
using Ascenso.Programas.Domain.Excepciones;

namespace Ascenso.Programas.Domain.Programas.Entidades;

/// <summary>
/// Calendario académico configurado para un programa de becas en un período académico específico.
/// </summary>
public sealed class CalendarioAcademicoPrograma : EntidadAuditable<Guid>
{
    private CalendarioAcademicoPrograma()
    {
    }

    private CalendarioAcademicoPrograma(
        Guid id,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        DateOnly fechaLimiteReporteAcademico,
        DateOnly? ventanaRenovacionInicio,
        DateOnly? ventanaRenovacionFin,
        Guid? periodoSiguienteId,
        bool activo,
        DateTimeOffset fechaCreacion,
        Guid usuarioCreacionId)
        : base(id, fechaCreacion, usuarioCreacionId)
    {
        ProgramaBecaId = programaBecaId;
        PeriodoAcademicoId = periodoAcademicoId;
        FechaLimiteReporteAcademico = fechaLimiteReporteAcademico;
        VentanaRenovacionInicio = ventanaRenovacionInicio;
        VentanaRenovacionFin = ventanaRenovacionFin;
        PeriodoSiguienteId = periodoSiguienteId;
        Activo = activo;
    }

    public Guid ProgramaBecaId { get; private set; }

    public Guid PeriodoAcademicoId { get; private set; }

    public DateOnly FechaLimiteReporteAcademico { get; private set; }

    public DateOnly? VentanaRenovacionInicio { get; private set; }

    public DateOnly? VentanaRenovacionFin { get; private set; }

    public Guid? PeriodoSiguienteId { get; private set; }

    public bool Activo { get; private set; }

    internal static CalendarioAcademicoPrograma Crear(
        Guid programaBecaId,
        Guid periodoAcademicoId,
        DateOnly fechaLimiteReporteAcademico,
        DateOnly? ventanaRenovacionInicio,
        DateOnly? ventanaRenovacionFin,
        bool activo,
        Guid usuarioCreacionId,
        DateTimeOffset fechaCreacion,
        Guid? periodoSiguienteId = null)
    {
        if (programaBecaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del programa de becas es obligatorio.", nameof(programaBecaId));
        }

        if (periodoAcademicoId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del período académico es obligatorio.", nameof(periodoAcademicoId));
        }

        if (usuarioCreacionId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del usuario creador es obligatorio.", nameof(usuarioCreacionId));
        }

        ValidarFechasYEnlace(
            periodoAcademicoId,
            fechaLimiteReporteAcademico,
            ventanaRenovacionInicio,
            ventanaRenovacionFin,
            periodoSiguienteId);

        var fechaUtc = fechaCreacion.ToUniversalTime();

        return new CalendarioAcademicoPrograma(
            UuidV7.Nuevo(fechaUtc),
            programaBecaId,
            periodoAcademicoId,
            fechaLimiteReporteAcademico,
            ventanaRenovacionInicio,
            ventanaRenovacionFin,
            periodoSiguienteId,
            activo,
            fechaUtc,
            usuarioCreacionId);
    }

    internal void Actualizar(
        DateOnly fechaLimiteReporteAcademico,
        DateOnly? ventanaRenovacionInicio,
        DateOnly? ventanaRenovacionFin,
        bool activo,
        Guid usuarioModificacionId,
        DateTimeOffset fechaModificacion,
        Guid? periodoSiguienteId = null)
    {
        if (usuarioModificacionId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del usuario modificador es obligatorio.", nameof(usuarioModificacionId));
        }

        ValidarFechasYEnlace(
            PeriodoAcademicoId,
            fechaLimiteReporteAcademico,
            ventanaRenovacionInicio,
            ventanaRenovacionFin,
            periodoSiguienteId);

        FechaLimiteReporteAcademico = fechaLimiteReporteAcademico;
        VentanaRenovacionInicio = ventanaRenovacionInicio;
        VentanaRenovacionFin = ventanaRenovacionFin;
        PeriodoSiguienteId = periodoSiguienteId;
        Activo = activo;

        ActualizarAuditoria(usuarioModificacionId, fechaModificacion.ToUniversalTime());
    }

    private static void ValidarFechasYEnlace(
        Guid periodoAcademicoId,
        DateOnly fechaLimiteReporteAcademico,
        DateOnly? ventanaRenovacionInicio,
        DateOnly? ventanaRenovacionFin,
        Guid? periodoSiguienteId)
    {
        if (fechaLimiteReporteAcademico == default)
        {
            throw new CalendarioAcademicoInvalidoException(
                "La fecha límite de reporte académico es obligatoria.");
        }

        if (periodoSiguienteId.HasValue)
        {
            if (periodoSiguienteId.Value == Guid.Empty)
            {
                throw new CalendarioAcademicoInvalidoException(
                    "El identificador del período siguiente no puede ser vacío.");
            }

            if (periodoSiguienteId.Value == periodoAcademicoId)
            {
                throw new CalendarioAcademicoInvalidoException(
                    "El período siguiente no puede ser igual al período académico actual.");
            }
        }

        if (ventanaRenovacionInicio.HasValue != ventanaRenovacionFin.HasValue)
        {
            throw new CalendarioAcademicoInvalidoException(
                "Debe especificar tanto el inicio como el fin de la ventana de renovación, o omitir ambos.");
        }

        if (ventanaRenovacionInicio.HasValue && ventanaRenovacionFin.HasValue)
        {
            if (ventanaRenovacionInicio.Value == default || ventanaRenovacionFin.Value == default)
            {
                throw new CalendarioAcademicoInvalidoException(
                    "Las fechas de la ventana de renovación no pueden estar vacías.");
            }

            if (ventanaRenovacionFin.Value < ventanaRenovacionInicio.Value)
            {
                throw new CalendarioAcademicoInvalidoException(
                    "La fecha de fin de la ventana de renovación no puede ser anterior a la fecha de inicio.");
            }
        }
    }
}
