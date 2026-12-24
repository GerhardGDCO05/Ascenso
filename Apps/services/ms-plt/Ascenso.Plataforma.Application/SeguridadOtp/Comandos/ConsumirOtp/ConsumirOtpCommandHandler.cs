using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Application.SeguridadOtp.DTOs;
using Ascenso.Plataforma.Application.SeguridadOtp.Interfaces;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.SeguridadOtp.Agregados;
using Ascenso.Plataforma.Domain.SeguridadOtp.Enums;
using Ascenso.Plataforma.Domain.SeguridadOtp.Eventos;
using Ascenso.Plataforma.Domain.SeguridadOtp.Servicios;
using FluentValidation;

namespace Ascenso.Plataforma.Application.SeguridadOtp.Comandos.ConsumirOtp;

/// <summary>
/// Consume atómicamente una autorización OTP bajo bloqueo pesimista e idempotencia estricta (RN-PLT-03).
/// Nunca lanza excepciones de fallo OTP dentro de la transacción para garantizar la persistencia
/// de intentos fallidos, bloqueos y expiraciones antes de notificar al llamador.
/// </summary>
public sealed class ConsumirOtpCommandHandler
{
    private readonly IAutorizacionOtpRepository _otpRepository;
    private readonly IProveedorCodigoOtp _proveedorCodigoOtp;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPublicadorEventosPlataforma _publicadorEventos;
    private readonly IRegistradorFalloAuditoria _registradorFallos;
    private readonly IValidator<ConsumirOtpCommand> _validator;
    private readonly TimeProvider _timeProvider;

    public ConsumirOtpCommandHandler(
        IAutorizacionOtpRepository otpRepository,
        IProveedorCodigoOtp proveedorCodigoOtp,
        IUnitOfWork unitOfWork,
        IPublicadorEventosPlataforma publicadorEventos,
        IRegistradorFalloAuditoria registradorFallos,
        IValidator<ConsumirOtpCommand> validator,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(otpRepository);
        ArgumentNullException.ThrowIfNull(proveedorCodigoOtp);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(publicadorEventos);
        ArgumentNullException.ThrowIfNull(registradorFallos);
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _otpRepository = otpRepository;
        _proveedorCodigoOtp = proveedorCodigoOtp;
        _unitOfWork = unitOfWork;
        _publicadorEventos = publicadorEventos;
        _registradorFallos = registradorFallos;
        _validator = validator;
        _timeProvider = timeProvider;
    }

    public async Task<ConsumoOtpResponse> EjecutarAsync(
        ConsumirOtpCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        await _validator.ValidateAndThrowAsync(command, ct);

        var operacion = TipoOperacionOtpExtensions.DesdeCodigo(command.Operacion);
        var claveIdempotencia = command.ClaveIdempotencia.Trim();
        var correlationId = Guid.TryParse(command.CorrelationId.Trim(), out var parsedCorrelationId)
            && parsedCorrelationId != Guid.Empty
            ? parsedCorrelationId
            : command.AutorizacionOtpId;

        var ahoraUtc = _timeProvider.GetUtcNow();
        var huellaVinculacionSolicitada = CalculadorHuellaVinculacionOtp.Calcular(
            command.AutorizacionOtpId,
            command.UsuarioId,
            operacion,
            command.RecursoTipo,
            command.RecursoId,
            command.HuellaPayload);

        ResultadoTransaccionConsumo? resultado = null;

        await _unitOfWork.EjecutarEnTransaccionAsync(async token =>
        {
            var existentePorClave = await _otpRepository.ObtenerPorClaveIdempotenciaAsync(claveIdempotencia, token);
            if (existentePorClave is not null)
            {
                resultado = string.Equals(
                    existentePorClave.HuellaVinculacion,
                    huellaVinculacionSolicitada,
                    StringComparison.Ordinal)
                    ? ResultadoTransaccionConsumo.ConExito(CrearRespuestaConsumo(existentePorClave))
                    : ResultadoTransaccionConsumo.ConError(new OtpIdempotenciaConflictoException());
                return;
            }

            var autorizacion = await _otpRepository.ObtenerPorIdConBloqueoAsync(command.AutorizacionOtpId, token);
            if (autorizacion is null)
            {
                resultado = ResultadoTransaccionConsumo.ConError(new OtpNoEncontradoException());
                return;
            }

            if (autorizacion.Estado == EstadoOtp.Consumida
                && string.Equals(autorizacion.ClaveIdempotencia, claveIdempotencia, StringComparison.Ordinal))
            {
                resultado = string.Equals(
                    autorizacion.HuellaVinculacion,
                    huellaVinculacionSolicitada,
                    StringComparison.Ordinal)
                    ? ResultadoTransaccionConsumo.ConExito(CrearRespuestaConsumo(autorizacion))
                    : ResultadoTransaccionConsumo.ConError(new OtpIdempotenciaConflictoException());
                return;
            }

            if (autorizacion.Estado == EstadoOtp.Consumida)
            {
                resultado = ResultadoTransaccionConsumo.ConError(new OtpYaConsumidoException());
                return;
            }

            var bloqueoActivo = autorizacion.Estado == EstadoOtp.Bloqueada
                || await _otpRepository.ExisteBloqueoVigenteUsuarioAsync(autorizacion.UsuarioId, ahoraUtc, token);

            if (bloqueoActivo)
            {
                var eventoBloqueo = CrearEventoSeguridad(
                    autorizacion,
                    EventoSeguridadOtpRegistrado.MotivoIntentoBajoBloqueoVigente,
                    correlationId,
                    ahoraUtc);
                resultado = ResultadoTransaccionConsumo.ConError(new OtpBloqueadoException(), eventoBloqueo);
                return;
            }

            if (autorizacion.EstaExpirada(ahoraUtc))
            {
                if (autorizacion.Estado == EstadoOtp.Pendiente)
                {
                    autorizacion.MarcarExpirada(ahoraUtc, UsuarioSistema.Id);
                    await _unitOfWork.GuardarCambiosAsync(token);
                }

                resultado = ResultadoTransaccionConsumo.ConError(new OtpExpiradoException());
                return;
            }

            var huellaCoincide = string.Equals(
                autorizacion.HuellaVinculacion,
                huellaVinculacionSolicitada,
                StringComparison.Ordinal);
            var codigoValido = _proveedorCodigoOtp.VerificarCodigo(command.Codigo.Trim(), autorizacion.CodigoHash);

            if (!huellaCoincide || !codigoValido)
            {
                var bloqueado = autorizacion.RegistrarIntentoFallido(ahoraUtc, UsuarioSistema.Id);
                await _unitOfWork.GuardarCambiosAsync(token);

                if (bloqueado)
                {
                    var eventoBloqueo = CrearEventoSeguridad(
                        autorizacion,
                        EventoSeguridadOtpRegistrado.MotivoBloqueadoIntentosFallidos,
                        correlationId,
                        ahoraUtc);
                    resultado = ResultadoTransaccionConsumo.ConError(new OtpBloqueadoException(), eventoBloqueo);
                    return;
                }

                resultado = ResultadoTransaccionConsumo.ConError(new OtpInvalidoException());
                return;
            }

            var reciboConsumoId = UuidV7.Nuevo(ahoraUtc);
            autorizacion.Consumir(reciboConsumoId, claveIdempotencia, ahoraUtc, UsuarioSistema.Id);
            await _unitOfWork.GuardarCambiosAsync(token);

            resultado = ResultadoTransaccionConsumo.ConExito(CrearRespuestaConsumo(autorizacion));
        }, ct);

        if (resultado is null)
        {
            throw new InvalidOperationException("La transacción de consumo OTP no produjo resultado.");
        }

        if (resultado.EventoSeguridad is not null)
        {
            await PublicarEventoSeguridadSilenciosamenteAsync(resultado.EventoSeguridad, ct);
        }

        if (resultado.Excepcion is not null)
        {
            throw resultado.Excepcion;
        }

        return resultado.Respuesta!;
    }

    private static ConsumoOtpResponse CrearRespuestaConsumo(AutorizacionOTP autorizacion)
        => new(
            Consumido: true,
            ReciboConsumoId: autorizacion.ReciboConsumoId
                ?? throw new InvalidOperationException("La autorización consumida no posee recibo de consumo."),
            AutorizacionOtpId: autorizacion.Id,
            ClaveIdempotencia: autorizacion.ClaveIdempotencia
                ?? throw new InvalidOperationException("La autorización consumida no posee clave de idempotencia."),
            HuellaVinculacion: autorizacion.HuellaVinculacion,
            FechaConsumoUtc: autorizacion.FechaConsumo
                ?? throw new InvalidOperationException("La autorización consumida no posee fecha de consumo."));

    private static EventoSeguridadOtpRegistrado CrearEventoSeguridad(
        AutorizacionOTP autorizacion,
        string motivoEvento,
        Guid correlationId,
        DateTimeOffset ahoraUtc)
        => new(
            autorizacion.Id,
            autorizacion.UsuarioId,
            autorizacion.Operacion,
            autorizacion.RecursoTipo,
            autorizacion.RecursoId,
            motivoEvento,
            autorizacion.IntentosFallidos,
            autorizacion.BloqueadoHasta,
            autorizacion.IpSolicitud,
            autorizacion.Version,
            correlationId,
            ahoraUtc);

    private async Task PublicarEventoSeguridadSilenciosamenteAsync(
        EventoSeguridadOtpRegistrado evento,
        CancellationToken ct)
    {
        try
        {
            await _publicadorEventos.PublicarEventoSeguridadOtpAsync(evento, ct);
        }
        catch (Exception ex)
        {
            _registradorFallos.RegistrarErrorPublicacion(
                $"EVENTO_SEGURIDAD_OTP:{evento.MotivoEvento}",
                evento.AutorizacionOtpId,
                ex);
        }
    }

    private sealed record ResultadoTransaccionConsumo(
        ConsumoOtpResponse? Respuesta,
        DomainException? Excepcion,
        EventoSeguridadOtpRegistrado? EventoSeguridad)
    {
        public static ResultadoTransaccionConsumo ConExito(ConsumoOtpResponse respuesta)
            => new(respuesta, null, null);

        public static ResultadoTransaccionConsumo ConError(
            DomainException excepcion,
            EventoSeguridadOtpRegistrado? eventoSeguridad = null)
            => new(null, excepcion, eventoSeguridad);
    }
}
