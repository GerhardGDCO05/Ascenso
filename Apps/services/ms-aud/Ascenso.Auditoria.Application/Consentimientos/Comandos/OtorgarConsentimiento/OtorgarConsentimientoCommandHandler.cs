using Ascenso.Auditoria.Application.Historial.Puertos;
using Ascenso.Auditoria.Domain.Consentimientos.Agregados;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Interfaces;

namespace Ascenso.Auditoria.Application.Consentimientos.Comandos.OtorgarConsentimiento;

/// <summary>
/// Registra el consentimiento si la beca pertenece al becario y no hay otro vigente
/// para la misma beca y el mismo donante.
/// </summary>
public sealed class OtorgarConsentimientoCommandHandler
{
    private readonly IConsentimientoDatosBecarioRepository _repositorio;
    private readonly IHistorialBecarioLectura _historial;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public OtorgarConsentimientoCommandHandler(
        IConsentimientoDatosBecarioRepository repositorio,
        IHistorialBecarioLectura historial,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _repositorio = repositorio ?? throw new ArgumentNullException(nameof(repositorio));
        _historial = historial ?? throw new ArgumentNullException(nameof(historial));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<Guid> HandleAsync(OtorgarConsentimientoCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var consentimiento = ConsentimientoDatosBecario.Otorgar(
            command.PostulanteEstudianteId,
            command.BecaId,
            command.DonanteId,
            command.AlcanceConsentimiento,
            command.UsuarioId,
            _timeProvider.GetUtcNow());

        var becas = await _historial.ObtenerEstadosBecasAsync(command.PostulanteEstudianteId, cancellationToken);
        if (!becas.Any(b => b.BecaId == command.BecaId))
        {
            throw new ConsentimientoAjenoException();
        }

        await _unitOfWork.EjecutarEnTransaccionAsync(
            async token =>
            {
                if (await _repositorio.ExisteVigenteAsync(command.BecaId, command.DonanteId, token))
                {
                    throw new ConsentimientoDuplicadoException();
                }

                await _repositorio.AgregarAsync(consentimiento, token);
            },
            cancellationToken);

        return consentimiento.Id;
    }
}
