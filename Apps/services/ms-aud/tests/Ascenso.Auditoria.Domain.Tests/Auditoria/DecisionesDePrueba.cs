using Ascenso.Auditoria.Domain.Auditoria.Enums;
using Ascenso.Auditoria.Domain.Auditoria.ObjetosValor;

namespace Ascenso.Auditoria.Domain.Tests.Auditoria;

/// <summary>
/// Decisiones de ejemplo. Todos los datos son fijos salvo el evento de origen,
/// para que dos decisiones solo difieran en lo que cada prueba cambia.
/// </summary>
internal static class DecisionesDePrueba
{
    public static readonly DateTimeOffset Fecha = new(2026, 11, 30, 10, 15, 0, TimeSpan.FromHours(-4));

    private static readonly Guid _correlacionId = Guid.Parse("0193a1b2-0000-7000-8000-000000000001");
    private static readonly Guid _coordinadorId = Guid.Parse("0193a1b2-0000-7000-8000-000000000002");
    private static readonly Guid _becaId = Guid.Parse("0193a1b2-0000-7000-8000-000000000003");
    private static readonly Guid _postulanteId = Guid.Parse("0193a1b2-0000-7000-8000-000000000004");
    private static readonly Guid _programaId = Guid.Parse("0193a1b2-0000-7000-8000-000000000005");

    public static DatosDecisionAuditada Suspension(
        Guid? eventoOrigenId = null,
        string motivo = "Bajo rendimiento académico en el periodo 2026-1.")
        => new(
            eventoOrigenId ?? Guid.NewGuid(),
            _correlacionId,
            "ms-bec",
            Fecha,
            _coordinadorId,
            "COORDINADOR_PROGRAMA",
            "Coordinador de Prueba",
            TipoAccionAuditoria.Suspension,
            "Beca",
            _becaId,
            "ACTIVA",
            "SUSPENDIDA",
            motivo,
            postulanteEstudianteId: _postulanteId,
            becaId: _becaId,
            programaBecaId: _programaId);
}
