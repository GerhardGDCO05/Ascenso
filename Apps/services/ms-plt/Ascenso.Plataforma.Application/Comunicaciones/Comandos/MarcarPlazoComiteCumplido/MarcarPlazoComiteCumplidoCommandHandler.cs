using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Application.Comunicaciones.Comandos.MarcarPlazoComiteCumplido;

/// <summary>
/// Marca como cumplido el <see cref="Domain.Comunicaciones.Entidades.PlazoVigilado"/> asociado
/// a una asignación completada o retirada por conflicto de interés (no-op si el plazo no existe).
/// </summary>
public sealed class MarcarPlazoComiteCumplidoCommandHandler
{
    private readonly IPlazoVigiladoRepository _plazoVigiladoRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public MarcarPlazoComiteCumplidoCommandHandler(
        IPlazoVigiladoRepository plazoVigiladoRepository,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(plazoVigiladoRepository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _plazoVigiladoRepository = plazoVigiladoRepository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<bool> EjecutarAsync(
        MarcarPlazoComiteCumplidoCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.AsignacionEvaluacionId == Guid.Empty || command.EvaluadorId == Guid.Empty)
        {
            return false;
        }

        var plazo = await _plazoVigiladoRepository.ObtenerPorClaveAsync(
            TipoPlazoVencimiento.EvaluacionComite,
            command.AsignacionEvaluacionId,
            command.EvaluadorId,
            ct);

        if (plazo is null || plazo.Cumplido)
        {
            return false;
        }

        plazo.MarcarCumplido(_timeProvider.GetUtcNow());
        await _unitOfWork.GuardarCambiosAsync(ct);
        return true;
    }
}
