using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;

namespace Ascenso.Plataforma.Domain.Tests.RF31_ComunicacionComite.ObjectMothers;

/// <summary>
/// Reloj determinista para pruebas unitarias de dominio (RF-31).
/// </summary>
internal sealed class FakeTimeProvider : TimeProvider
{
    private DateTimeOffset _ahoraUtc;

    public FakeTimeProvider(DateTimeOffset ahoraUtc)
    {
        _ahoraUtc = ahoraUtc.ToUniversalTime();
    }

    public override DateTimeOffset GetUtcNow() => _ahoraUtc;

    public void Avanzar(TimeSpan delta) => _ahoraUtc = _ahoraUtc.Add(delta);
}

/// <summary>
/// Object Mother para crear instancias válidas y frescas del dominio de comunicaciones (RF-31).
/// </summary>
internal static class ComunicacionComiteMother
{
    public static readonly DateTimeOffset FechaBaseUtc = new(2026, 11, 10, 12, 0, 0, TimeSpan.Zero);
    public static readonly DateOnly FechaLimiteBase = new(2026, 11, 15);
    public static readonly Guid EvaluadorId = Guid.Parse("01950000-0000-7000-8000-000000003101");
    public static readonly Guid OtroEvaluadorId = Guid.Parse("01950000-0000-7000-8000-000000003102");
    public static readonly Guid ProgramaId = Guid.Parse("01950000-0000-7000-8000-000000003110");
    public static readonly Guid ConvocatoriaId = Guid.Parse("01950000-0000-7000-8000-000000003120");
    public static readonly Guid AsignacionId = Guid.Parse("01950000-0000-7000-8000-000000003130");
    public static readonly Guid CoordinadorId = Guid.Parse("01950000-0000-7000-8000-000000003140");

    public static Notificacion CrearNotificacion(
        Guid? id = null,
        Guid? destinatarioId = null,
        TipoHitoNotificacion tipoHito = TipoHitoNotificacion.AsignacionComite,
        PrioridadNotificacion prioridad = PrioridadNotificacion.Normal,
        DateTimeOffset? ahoraUtc = null)
    {
        var fecha = ahoraUtc ?? FechaBaseUtc;
        return Notificacion.CrearParaComite(
            id ?? UuidV7.Nuevo(fecha),
            destinatarioId ?? EvaluadorId,
            tipoHito,
            prioridad,
            "Nuevas postulaciones asignadas para evaluación",
            "Se le han asignado expedientes para evaluación.",
            "Revisar rúbrica y evaluar expedientes",
            "https://ascenso.edu/evaluaciones/convocatorias/01950000-0000-7000-8000-000000003120/rubrica",
            Notificacion.EntidadTipoConvocatoria,
            ConvocatoriaId,
            UsuarioSistema.Id,
            fecha);
    }

    public static ConfiguracionRecordatorio CrearConfiguracion(
        Guid? programaId = null,
        IReadOnlyCollection<int>? dias = null,
        bool activo = true,
        DateTimeOffset? ahoraUtc = null)
    {
        var fecha = ahoraUtc ?? FechaBaseUtc;
        return ConfiguracionRecordatorio.Crear(
            UuidV7.Nuevo(fecha),
            programaId ?? ProgramaId,
            TipoPlazoVencimiento.EvaluacionComite,
            dias ?? [5, 2],
            activo,
            CoordinadorId,
            fecha);
    }

    public static PlazoVigilado CrearPlazo(
        Guid? referenciaId = null,
        Guid? destinatarioId = null,
        DateOnly? fechaLimite = null,
        DateTimeOffset? ahoraUtc = null)
    {
        var fecha = ahoraUtc ?? FechaBaseUtc;
        return PlazoVigilado.Registrar(
            UuidV7.Nuevo(fecha),
            TipoPlazoVencimiento.EvaluacionComite,
            referenciaId ?? AsignacionId,
            destinatarioId ?? EvaluadorId,
            ProgramaId,
            ConvocatoriaId,
            "EXP-2026-001",
            "Beca Excelencia Académica",
            fechaLimite ?? FechaLimiteBase,
            UsuarioSistema.Id,
            fecha);
    }

    public static RegistroRecordatorio CrearRegistro(
        int diasAnticipacion = 5,
        Guid? notificacionId = null,
        DateTimeOffset? ahoraUtc = null)
    {
        var fecha = ahoraUtc ?? FechaBaseUtc;
        return RegistroRecordatorio.Crear(
            UuidV7.Nuevo(fecha),
            TipoPlazoVencimiento.EvaluacionComite,
            ConvocatoriaId,
            EvaluadorId,
            diasAnticipacion,
            notificacionId ?? UuidV7.Nuevo(fecha),
            UsuarioSistema.Id,
            UuidV7.Nuevo(fecha),
            fecha);
    }
}
