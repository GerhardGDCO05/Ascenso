using Ascenso.Becas.Domain.Otorgamiento.ValueObjects;

namespace Ascenso.Becas.Application.Renovacion.Puertos;

/// <summary>Persiste la decisión antes de cualquier efecto remoto de la aprobación.</summary>
public interface IIntencionAprobacionRenovacionStore
{
    Task GuardarAsync(IntencionAprobacionRenovacion intencion,
        CancellationToken cancellationToken = default);

    Task RegistrarReservaAsync(Guid solicitudId, Guid reservaId,
        CancellationToken cancellationToken = default);

    Task RegistrarConfirmacionAsync(Guid solicitudId,
        CancellationToken cancellationToken = default);

    Task RegistrarActivacionAsync(Guid solicitudId,
        CancellationToken cancellationToken = default);

    Task<IntencionAprobacionRenovacion?> ObtenerAsync(Guid solicitudId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> ListarPendientesAsync(int limite,
        Guid? despuesDe = null, CancellationToken cancellationToken = default);

    Task DescartarReservaRechazadaAsync(Guid solicitudId,
        CancellationToken cancellationToken = default);

    Task EliminarEnTransaccionAsync(Guid solicitudId,
        CancellationToken cancellationToken = default);
}

/// <summary>Plan oficial y contexto originales para reintentar sin reinterpretar la decisión.</summary>
public sealed record IntencionAprobacionRenovacion(
    Guid SolicitudId, Guid BecaId, Guid ProgramaBecaId,
    decimal MontoSolicitado, string MotivoDecision, PlanNuevoPeriodo Plan,
    ContextoOperacion Contexto, Guid? ReservaId = null,
    bool ReservaConfirmada = false, bool ReservaActivada = false,
    string? RolAutor = null, string? NombreAutor = null,
    Guid? ReservaAnteriorId = null, decimal? SaldoAnterior = null,
    Guid? BecaSucesoraId = null);
