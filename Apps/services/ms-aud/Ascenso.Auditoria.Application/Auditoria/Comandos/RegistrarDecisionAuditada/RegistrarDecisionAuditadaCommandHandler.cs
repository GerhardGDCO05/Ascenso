using Ascenso.Auditoria.Domain.Auditoria.Agregados;
using Ascenso.Auditoria.Domain.Auditoria.ObjetosValor;
using Ascenso.Auditoria.Domain.Interfaces;

namespace Ascenso.Auditoria.Application.Auditoria.Comandos.RegistrarDecisionAuditada;

/// <summary>
/// Registra una decisión como nuevo eslabón de la bitácora. Dentro de una
/// transacción bloquea la cadena, descarta duplicados por evento de origen
/// (idempotencia) y encadena el hash con el último eslabón.
/// </summary>
public sealed class RegistrarDecisionAuditadaCommandHandler
{
    private readonly IRegistroAuditoriaRepository _registroAuditoriaRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public RegistrarDecisionAuditadaCommandHandler(
        IRegistroAuditoriaRepository registroAuditoriaRepository,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _registroAuditoriaRepository = registroAuditoriaRepository
            ?? throw new ArgumentNullException(nameof(registroAuditoriaRepository));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<RegistrarDecisionAuditadaResponse> HandleAsync(
        RegistrarDecisionAuditadaCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        // Valida los datos obligatorios antes de abrir la transacción (HU-35A).
        var datos = new DatosDecisionAuditada(
            command.EventoOrigenId,
            command.CorrelacionId,
            command.MicroservicioOrigen,
            command.FechaHoraExacta,
            command.UsuarioAutorId,
            command.RolAutor,
            command.NombreAutor,
            command.TipoAccion,
            command.EntidadAfectada,
            command.IdEntidadAfectada,
            command.EstadoAnterior,
            command.EstadoNuevo,
            command.MotivoJustificado,
            command.PostulanteEstudianteId,
            command.BecaId,
            command.ProgramaBecaId,
            command.OperacionCriticaConOtp);

        var respuesta = RegistrarDecisionAuditadaResponse.Duplicado();

        await _unitOfWork.EjecutarEnTransaccionAsync(
            async token =>
            {
                await _registroAuditoriaRepository.BloquearCadenaAsync(token);

                if (await _registroAuditoriaRepository.ExistePorEventoOrigenAsync(datos.EventoOrigenId, token))
                {
                    return;
                }

                var ultimoEslabon = await _registroAuditoriaRepository.ObtenerUltimoEslabonAsync(token);
                var registro = RegistroAuditoria.Registrar(datos, ultimoEslabon, _timeProvider.GetUtcNow());

                await _registroAuditoriaRepository.AgregarAsync(registro, token);
                respuesta = new RegistrarDecisionAuditadaResponse(false, registro.Secuencia, registro.HashRegistro);
            },
            cancellationToken);

        return respuesta;
    }
}
