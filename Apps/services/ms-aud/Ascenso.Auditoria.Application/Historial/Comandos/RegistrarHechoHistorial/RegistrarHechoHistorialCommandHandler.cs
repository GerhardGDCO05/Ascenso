using Ascenso.Auditoria.Domain.Historial.Agregados;
using Ascenso.Auditoria.Domain.Interfaces;

namespace Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHechoHistorial;

/// <summary>
/// Agrega el hecho al historial del becario. Un reenvío con el mismo
/// <c>eventId</c> se confirma sin crear otra fila (Inbox por <c>eventId</c>).
/// </summary>
public sealed class RegistrarHechoHistorialCommandHandler
{
    private readonly IEventoHistorialBecarioRepository _repositorio;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public RegistrarHechoHistorialCommandHandler(
        IEventoHistorialBecarioRepository repositorio,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _repositorio = repositorio ?? throw new ArgumentNullException(nameof(repositorio));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    /// <returns><c>true</c> si se agregó el hecho; <c>false</c> si era un duplicado.</returns>
    public async Task<bool> HandleAsync(RegistrarHechoHistorialCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var evento = EventoHistorialBecario.Registrar(
            command.EventoOrigenId,
            command.CorrelacionId,
            command.FechaHecho,
            command.HistorialId,
            command.PostulanteEstudianteId,
            command.CadenaBecaId,
            command.BecaId,
            command.ProgramaBecaId,
            command.PeriodoAcademicoId,
            command.TipoEntidad,
            command.EntidadReferenciaId,
            command.EstadoAnterior,
            command.EstadoNuevo,
            command.UsuarioAutorId,
            command.MotivoJustificado,
            command.TieneJustificacionDetallada,
            command.AutorizacionOtpId,
            command.EstadoTerminalIrreversible,
            _timeProvider.GetUtcNow());

        var registrado = false;

        await _unitOfWork.EjecutarEnTransaccionAsync(
            async token =>
            {
                if (await _repositorio.ExistePorEventoOrigenAsync(evento.EventoOrigenId, token))
                {
                    return;
                }

                await _repositorio.AgregarAsync(evento, token);
                registrado = true;
            },
            cancellationToken);

        return registrado;
    }
}
