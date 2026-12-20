using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Application.Comunicaciones.Opciones;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;

namespace Ascenso.Plataforma.Application.Tests.RF31_ComunicacionComite.ObjectMothers;

/// <summary>
/// Reloj determinista para pruebas unitarias de aplicación (RF-31).
/// </summary>
internal sealed class FakeTimeProvider : TimeProvider
{
    private DateTimeOffset _ahoraUtc;

    public FakeTimeProvider(DateTimeOffset ahoraUtc)
    {
        _ahoraUtc = ahoraUtc.ToUniversalTime();
    }

    public override DateTimeOffset GetUtcNow() => _ahoraUtc;
}

/// <summary>
/// Doble de usuario autenticado para casos de uso de comunicaciones (RF-31).
/// </summary>
internal sealed class UsuarioActualFijo(Guid usuarioId, bool estaAutenticado = true) : IUsuarioActual
{
    public bool EstaAutenticado => estaAutenticado;

    public Guid UsuarioId => usuarioId;

    public IReadOnlyCollection<string> Roles => [];

    public IReadOnlyCollection<string> Permisos => [];

    public IReadOnlyCollection<Guid> ProgramaIds => [];

    public Guid? PostulanteId => null;
}

/// <summary>
/// Object Mother para datos y entidades del módulo de comunicaciones en pruebas de aplicación (RF-31).
/// </summary>
internal static class ComunicacionAplicacionMother
{
    public static readonly DateTimeOffset FechaBaseUtc = new(2026, 11, 10, 12, 0, 0, TimeSpan.Zero);
    public static readonly DateOnly FechaLimiteCincoDias = new(2026, 11, 15);
    public static readonly DateOnly FechaLimiteDosDias = new(2026, 11, 12);
    public static readonly Guid EvaluadorAId = Guid.Parse("01950000-0000-7000-8000-000000004101");
    public static readonly Guid EvaluadorBId = Guid.Parse("01950000-0000-7000-8000-000000004102");
    public static readonly Guid CoordinadorId = Guid.Parse("01950000-0000-7000-8000-000000004103");
    public static readonly Guid ProgramaId = Guid.Parse("01950000-0000-7000-8000-000000004110");
    public static readonly Guid ConvocatoriaId = Guid.Parse("01950000-0000-7000-8000-000000004120");
    public static readonly Guid Asignacion1Id = Guid.Parse("01950000-0000-7000-8000-000000004131");
    public static readonly Guid Asignacion2Id = Guid.Parse("01950000-0000-7000-8000-000000004132");
    public static readonly Guid Asignacion3Id = Guid.Parse("01950000-0000-7000-8000-000000004133");
    public static readonly Guid Asignacion4Id = Guid.Parse("01950000-0000-7000-8000-000000004134");

    public static OpcionesComunicaciones OpcionesPorDefecto() => new()
    {
        UrlBaseFrontend = "https://plataforma.ascenso.edu",
        RutaRubrica = "/evaluaciones/convocatorias/{convocatoriaId}/rubrica",
        RutaFormularioCalificacion = "/evaluaciones/convocatorias/{convocatoriaId}"
    };

    public static DestinatarioCorreo DestinatarioActivo(Guid? usuarioId = null, string correo = "evaluador@ascenso.edu") =>
        new(usuarioId ?? EvaluadorAId, correo, Activo: true);

    public static DestinatarioCorreo DestinatarioInactivo(Guid? usuarioId = null, string correo = "inactivo@ascenso.edu") =>
        new(usuarioId ?? EvaluadorAId, correo, Activo: false);

    public static PlazoVigilado CrearPlazo(
        Guid referenciaId,
        Guid evaluadorId,
        string codigoExpediente,
        DateOnly? fechaLimite = null,
        Guid? programaId = null,
        Guid? convocatoriaId = null) =>
        PlazoVigilado.Registrar(
            UuidV7.Nuevo(FechaBaseUtc),
            TipoPlazoVencimiento.EvaluacionComite,
            referenciaId,
            evaluadorId,
            programaId ?? ProgramaId,
            convocatoriaId ?? ConvocatoriaId,
            codigoExpediente,
            "Beca Talento Universitario",
            fechaLimite ?? FechaLimiteCincoDias,
            UsuarioSistema.Id,
            FechaBaseUtc);

    public static Notificacion CrearNotificacion(
        Guid destinatarioId,
        Guid? id = null,
        DateTimeOffset? ahoraUtc = null)
    {
        var fecha = ahoraUtc ?? FechaBaseUtc;
        return Notificacion.CrearParaComite(
            id ?? UuidV7.Nuevo(fecha),
            destinatarioId,
            TipoHitoNotificacion.AsignacionComite,
            PrioridadNotificacion.Normal,
            "Nuevas postulaciones asignadas",
            "Expedientes asignados: EXP-2026-001.",
            "Evaluar expedientes",
            "https://plataforma.ascenso.edu/evaluaciones/convocatorias/01950000-0000-7000-8000-000000004120/rubrica",
            Notificacion.EntidadTipoConvocatoria,
            ConvocatoriaId,
            UsuarioSistema.Id,
            fecha);
    }

    public static ConfiguracionRecordatorio CrearConfiguracion(
        Guid? programaId = null,
        IReadOnlyCollection<int>? dias = null,
        bool activo = true) =>
        ConfiguracionRecordatorio.Crear(
            UuidV7.Nuevo(FechaBaseUtc),
            programaId ?? ProgramaId,
            TipoPlazoVencimiento.EvaluacionComite,
            dias ?? [5, 2],
            activo,
            CoordinadorId,
            FechaBaseUtc);
}
