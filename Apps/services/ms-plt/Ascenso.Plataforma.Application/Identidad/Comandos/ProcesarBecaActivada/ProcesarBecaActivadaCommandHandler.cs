using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Application.Identidad.Comandos.ProcesarBecaActivada;

/// <summary>
/// Asigna de forma aditiva e idempotente el rol de realm <c>BECARIO</c> en Keycloak cuando se activa una beca.
/// Las ausencias de datos o usuario se marcan como advertencias terminales; los fallos transitorios de Keycloak
/// se propagan para reintento exponencial sin registrar el evento como procesado.
/// </summary>
public sealed class ProcesarBecaActivadaCommandHandler
{
    public const string NombreTipoEvento = "BecaActivada";
    public const string CodigoRolBecario = "BECARIO";

    private readonly IEventoIntegracionProcesadoRepository _eventosProcesadosRepository;
    private readonly ISincronizadorUsuariosKeycloak _sincronizadorUsuariosKeycloak;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public ProcesarBecaActivadaCommandHandler(
        IEventoIntegracionProcesadoRepository eventosProcesadosRepository,
        ISincronizadorUsuariosKeycloak sincronizadorUsuariosKeycloak,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(eventosProcesadosRepository);
        ArgumentNullException.ThrowIfNull(sincronizadorUsuariosKeycloak);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _eventosProcesadosRepository = eventosProcesadosRepository;
        _sincronizadorUsuariosKeycloak = sincronizadorUsuariosKeycloak;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<ProcesarBecaActivadaResultado> EjecutarAsync(
        ProcesarBecaActivadaCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.EventId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de evento es obligatorio.", nameof(command));
        }

        if (command.CorrelationId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de correlación es obligatorio.", nameof(command));
        }

        if (command.BecaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de beca es obligatorio.", nameof(command));
        }

        if (await _eventosProcesadosRepository.ExistePorEventIdAsync(command.EventId, ct))
        {
            return new ProcesarBecaActivadaResultado(
                Procesado: false,
                OmitidoPorDuplicado: true,
                RolAsignado: false);
        }

        var ahoraUtc = _timeProvider.GetUtcNow();
        if (!command.PostulanteEstudianteId.HasValue || command.PostulanteEstudianteId.Value == Guid.Empty)
        {
            return await RegistrarEventoYResponderAsync(
                command,
                ahoraUtc,
                rolAsignado: false,
                ProcesarBecaActivadaResultado.AdvertenciaPostulanteAusente,
                ct);
        }

        // Ante DependenciaNoDisponibleException no se persiste el evento para permitir reintento en MassTransit.
        var resultadoKeycloak = await _sincronizadorUsuariosKeycloak.AsignarRolRealmPorPostulanteIdAsync(
            command.PostulanteEstudianteId.Value,
            CodigoRolBecario,
            ct);

        var advertencia = resultadoKeycloak == ResultadoAsignacionRolExterno.UsuarioNoEncontrado
            ? ProcesarBecaActivadaResultado.AdvertenciaUsuarioNoEncontrado
            : null;

        return await RegistrarEventoYResponderAsync(
            command,
            ahoraUtc,
            rolAsignado: resultadoKeycloak == ResultadoAsignacionRolExterno.Asignado,
            advertencia,
            ct);
    }

    private async Task<ProcesarBecaActivadaResultado> RegistrarEventoYResponderAsync(
        ProcesarBecaActivadaCommand command,
        DateTimeOffset ahoraUtc,
        bool rolAsignado,
        string? codigoAdvertencia,
        CancellationToken ct)
    {
        try
        {
            await _unitOfWork.EjecutarEnTransaccionAsync(async token =>
            {
                var evento = EventoIntegracionProcesado.Crear(
                    command.EventId,
                    NombreTipoEvento,
                    command.CorrelationId,
                    command.BecaId,
                    claveDeduplicacionCorrelacion: null,
                    ahoraUtc);

                await _eventosProcesadosRepository.AgregarAsync(evento, token);
                await _unitOfWork.GuardarCambiosAsync(token);
            }, ct);
        }
        catch (ExcepcionConflictoConcurrencia)
        {
            if (await _eventosProcesadosRepository.ExistePorEventIdAsync(command.EventId, ct))
            {
                return new ProcesarBecaActivadaResultado(
                    Procesado: false,
                    OmitidoPorDuplicado: true,
                    RolAsignado: false);
            }

            throw;
        }

        return new ProcesarBecaActivadaResultado(
            Procesado: true,
            OmitidoPorDuplicado: false,
            RolAsignado: rolAsignado,
            CodigoAdvertencia: codigoAdvertencia);
    }
}
