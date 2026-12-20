using Ascenso.Postulaciones.Application.Evaluaciones.Interfaces;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Interfaces;

namespace Ascenso.Postulaciones.Application.Evaluaciones.Servicios;

public sealed class BloqueadorRubricaEvaluacionAdapter : IBloqueadorRubricaEvaluacion
{
    private readonly IRubricaRepository _rubricaRepository;
    private readonly TimeProvider _timeProvider;

    public BloqueadorRubricaEvaluacionAdapter(
        IRubricaRepository rubricaRepository,
        TimeProvider timeProvider)
    {
        _rubricaRepository = rubricaRepository
            ?? throw new ArgumentNullException(nameof(rubricaRepository));
        _timeProvider = timeProvider
            ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task BloquearPorPrimeraCalificacionAsync(
        Guid rubricaId,
        CancellationToken cancellationToken = default)
    {
        await _rubricaRepository.BloquearSiPublicadaAsync(
            rubricaId,
            MotivoBloqueoRubrica.PrimeraCalificacion,
            _timeProvider.GetUtcNow(),
            UsuarioSistema.Id,
            cancellationToken);
    }
}
