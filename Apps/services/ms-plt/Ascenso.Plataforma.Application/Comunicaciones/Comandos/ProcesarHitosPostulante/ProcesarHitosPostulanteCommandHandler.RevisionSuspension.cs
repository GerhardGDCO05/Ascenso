using Ascenso.Plataforma.Application.Comunicaciones.DTOs;
using Ascenso.Plataforma.Application.Comunicaciones.Servicios;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Excepciones;

namespace Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarHitosPostulante;

public sealed partial class ProcesarHitosPostulanteCommandHandler
{
    public async Task<ResultadoProcesamientoHitoPostulante> EjecutarAsync(
        ProcesarRevisionSuspensionCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ExigirEvento(command.EventId, command.CorrelationId);
        ExigirIdentificadores(command.BecaId, command.ProgramaBecaId, command.PeriodoAcademicoId, command.SuspensionId);

        return await ProcesarPlazoRevisionAsync(command, false, ct);
    }

    public async Task<ResultadoProcesamientoHitoPostulante> EjecutarAsync(
        ProcesarRevisionPausaCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ExigirEvento(command.EventId, command.CorrelationId);
        ExigirIdentificadores(command.BecaId, command.PausaId, command.SuspensionId);
        if (!command.Reactivada && command.FechaRevisionObligatoria is null)
        {
            throw new NotificacionComiteInvalidaException("La aprobación de pausa requiere fecha de revisión.");
        }

        var expediente = await _expedienteRepository.ObtenerAsync(TipoExpedienteDestinatario.Beca, command.BecaId, ct);
        if (expediente?.ProgramaBecaId is not Guid programa || expediente.PeriodoAcademicoId is not Guid periodo)
        {
            throw new ExpedienteDestinatarioNoProyectadoException("Falta proyectar el programa y período de la beca.");
        }

        // El tipo de recordatorio es el mismo de la suspensión, pero la referencia es la pausa.
        return await ProcesarPlazoRevisionAsync(new ProcesarRevisionSuspensionCommand(
            command.EventId, command.CorrelationId, command.BecaId, command.PausaId, programa,
            periodo, command.FechaRevisionObligatoria, command.Reactivada), true, ct);
    }

    private async Task<ResultadoProcesamientoHitoPostulante> ProcesarPlazoRevisionAsync(
        ProcesarRevisionSuspensionCommand command, bool esPausa, CancellationToken ct)
    {
        var prefijo = esPausa ? "REVISION_PAUSA" : "REVISION_SUSPENSION";
        var referencia = $"{command.BecaId:N}:{command.SuspensionId:N}";
        var cierre = $"{prefijo}:CIERRE:{referencia}";
        var clave = command.Reanudada ? cierre : $"{prefijo}:ALTA:{referencia}";
        if (await _eventosProcesadosRepository.ExistePorEventIdAsync(command.EventId, ct)
            || await _eventosProcesadosRepository.ExistePorClaveAsync(clave, ct))
        {
            return ResultadoProcesamientoHitoPostulante.Duplicado();
        }

        // Resolver fuera del bloqueo. Una reanudación nunca depende de la disponibilidad de Keycloak.
        var usuarioId = Guid.Empty;
        if (!command.Reanudada && command.FechaRevisionProgramada.HasValue
            && !await _eventosProcesadosRepository.ExistePorClaveAsync(cierre, ct))
        {
            usuarioId = await ResolverTitularRevisionAsync(command, ct);
        }

        var resultado = ResultadoProcesamientoHitoPostulante.Duplicado();
        await _unitOfWork.EjecutarEnTransaccionAsync(async token =>
        {
            await _plazoVigiladoRepository.BloquearRevisionSuspensionAsync(command.SuspensionId, token);
            if (await _eventosProcesadosRepository.ExistePorClaveAsync(clave, token)
                || await _eventosProcesadosRepository.ExistePorEventIdAsync(command.EventId, token))
            {
                return;
            }

            var contexto = new ContextoHito(usuarioId, _timeProvider.GetUtcNow());
            // La marca de cierre se conserva incluso si el mensaje de apertura aún no llegó.
            if (command.Reanudada)
            {
                var pendientes = await _plazoVigiladoRepository.ListarPendientesPorReferenciaAsync(
                    TipoPlazoVencimiento.RevisionSuspension, command.SuspensionId, token);
                if (pendientes.Any(p => p.BecaId != command.BecaId || p.ProgramaBecaId != command.ProgramaBecaId
                    || p.PeriodoAcademicoId != command.PeriodoAcademicoId))
                {
                    throw new NotificacionComiteInvalidaException("La reanudación no corresponde a la suspensión.");
                }

                CerrarPlazos(contexto, pendientes);
            }
            else if (command.FechaRevisionProgramada.HasValue
                && !await _eventosProcesadosRepository.ExistePorClaveAsync(cierre, token))
            {
                await RegistrarPlazoAsync(contexto, TipoPlazoVencimiento.RevisionSuspension,
                    command.SuspensionId, command.ProgramaBecaId, command.BecaId, command.PeriodoAcademicoId,
                    null, command.FechaRevisionProgramada, reprogramarSiExiste: false, token);
            }

            var tipo = esPausa
                ? (command.Reanudada ? "BecaReactivadaTrasPausa" : "PausaBecaAprobada")
                : (command.Reanudada ? "DesembolsosBecaReanudados" : "DesembolsosBecaSuspendidos");
            await _eventosProcesadosRepository.AgregarAsync(EventoIntegracionProcesado.Crear(
                command.EventId, tipo, command.CorrelationId, command.BecaId, clave, contexto.AhoraUtc), token);
            await _unitOfWork.GuardarCambiosAsync(token);
            resultado = new(true, false, 0, contexto.PlazosRegistrados, contexto.PlazosCerrados);
        }, ct);
        return resultado;
    }

    private async Task<Guid> ResolverTitularRevisionAsync(ProcesarRevisionSuspensionCommand command, CancellationToken ct)
    {
        var expediente = await _expedienteRepository.ObtenerAsync(TipoExpedienteDestinatario.Beca, command.BecaId, ct)
            ?? throw new ExpedienteDestinatarioNoProyectadoException("Falta proyectar el titular de la beca.");
        if (expediente.ProgramaBecaId != command.ProgramaBecaId || expediente.PeriodoAcademicoId != command.PeriodoAcademicoId)
        {
            throw new NotificacionComiteInvalidaException("El programa o período no corresponde al expediente de la beca.");
        }

        var usuario = await _resolvedorUsuario.ResolverPorPostulanteIdAsync(expediente.PostulanteId, ct);
        if (usuario is null || usuario.UsuarioId == Guid.Empty)
        {
            throw new ExpedienteDestinatarioNoProyectadoException("Falta resolver la identidad del titular de la beca.");
        }

        return usuario.UsuarioId;
    }
}
