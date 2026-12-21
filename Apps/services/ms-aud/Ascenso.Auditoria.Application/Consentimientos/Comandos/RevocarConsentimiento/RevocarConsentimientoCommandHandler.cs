using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Interfaces;

namespace Ascenso.Auditoria.Application.Consentimientos.Comandos.RevocarConsentimiento;

/// <summary>
/// Revoca un consentimiento del becario titular.
/// </summary>
public sealed class RevocarConsentimientoCommandHandler
{
    private readonly IConsentimientoDatosBecarioRepository _repositorio;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public RevocarConsentimientoCommandHandler(
        IConsentimientoDatosBecarioRepository repositorio,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _repositorio = repositorio ?? throw new ArgumentNullException(nameof(repositorio));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public Task HandleAsync(RevocarConsentimientoCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return _unitOfWork.EjecutarEnTransaccionAsync(
            async token =>
            {
                var consentimiento = await _repositorio.ObtenerPorIdAsync(command.ConsentimientoId, token)
                    ?? throw new ConsentimientoNoEncontradoException(command.ConsentimientoId);

                consentimiento.Revocar(command.PostulanteEstudianteId, command.UsuarioId, _timeProvider.GetUtcNow());
            },
            cancellationToken);
    }
}
