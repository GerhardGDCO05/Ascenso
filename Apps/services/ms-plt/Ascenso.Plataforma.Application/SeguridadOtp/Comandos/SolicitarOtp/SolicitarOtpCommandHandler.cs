using Ascenso.Plataforma.Application.Common;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Application.SeguridadOtp.DTOs;
using Ascenso.Plataforma.Application.SeguridadOtp.Interfaces;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.SeguridadOtp.Agregados;
using Ascenso.Plataforma.Domain.SeguridadOtp.Enums;
using FluentValidation;

namespace Ascenso.Plataforma.Application.SeguridadOtp.Comandos.SolicitarOtp;

/// <summary>
/// Emite una autorización OTP vinculada a una operación crítica para el usuario autenticado
/// y entrega el código numérico de 6 dígitos por correo electrónico (RN-PLT-03).
/// </summary>
public sealed class SolicitarOtpCommandHandler
{
    private readonly IAutorizacionOtpRepository _otpRepository;
    private readonly IProveedorCodigoOtp _proveedorCodigoOtp;
    private readonly IResolvedorDestinatarioCorreo _resolvedorCorreo;
    private readonly IServicioCorreoElectronico _servicioCorreo;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IUsuarioActual _usuarioActual;
    private readonly IValidator<SolicitarOtpCommand> _validator;
    private readonly TimeProvider _timeProvider;

    public SolicitarOtpCommandHandler(
        IAutorizacionOtpRepository otpRepository,
        IProveedorCodigoOtp proveedorCodigoOtp,
        IResolvedorDestinatarioCorreo resolvedorCorreo,
        IServicioCorreoElectronico servicioCorreo,
        IUnitOfWork unitOfWork,
        IUsuarioActual usuarioActual,
        IValidator<SolicitarOtpCommand> validator,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(otpRepository);
        ArgumentNullException.ThrowIfNull(proveedorCodigoOtp);
        ArgumentNullException.ThrowIfNull(resolvedorCorreo);
        ArgumentNullException.ThrowIfNull(servicioCorreo);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(usuarioActual);
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _otpRepository = otpRepository;
        _proveedorCodigoOtp = proveedorCodigoOtp;
        _resolvedorCorreo = resolvedorCorreo;
        _servicioCorreo = servicioCorreo;
        _unitOfWork = unitOfWork;
        _usuarioActual = usuarioActual;
        _validator = validator;
        _timeProvider = timeProvider;
    }

    public async Task<SolicitarOtpResponse> EjecutarAsync(
        SolicitarOtpCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido();
        await _validator.ValidateAndThrowAsync(command, ct);

        var ahoraUtc = _timeProvider.GetUtcNow();
        if (await _otpRepository.ExisteBloqueoVigenteUsuarioAsync(usuarioId, ahoraUtc, ct))
        {
            throw new OtpBloqueadoException();
        }

        var correoDestinatario = await ResolverCorreoDestinatarioAsync(usuarioId, ct);

        var operacion = TipoOperacionOtpExtensions.DesdeCodigo(command.Operacion);
        var codigoPlano = _proveedorCodigoOtp.GenerarCodigoNumerico();
        var codigoHash = _proveedorCodigoOtp.CalcularHash(codigoPlano);

        var autorizacionId = UuidV7.Nuevo(ahoraUtc);
        var autorizacion = AutorizacionOTP.Emitir(
            autorizacionId,
            usuarioId,
            operacion,
            command.RecursoTipo,
            command.RecursoId,
            command.HuellaPayload,
            codigoHash,
            ahoraUtc,
            usuarioId,
            command.IpSolicitud);

        var asunto = $"Código de verificación OTP — {operacion.ACodigo()}";
        var cuerpo =
            $"Su código de verificación de un solo uso para la operación {operacion.ACodigo()} es: {codigoPlano}. "
            + $"Este código vence en {AutorizacionOTP.VigenciaMinutos} minutos y es personal e intransferible.";

        await _unitOfWork.EjecutarEnTransaccionAsync(async token =>
        {
            await _servicioCorreo.EnviarAsync(correoDestinatario, asunto, cuerpo, token);
            await _otpRepository.AgregarAsync(autorizacion, token);
            await _unitOfWork.GuardarCambiosAsync(token);
        }, ct);

        return new SolicitarOtpResponse(autorizacion.Id, autorizacion.FechaExpiracion);
    }

    private async Task<string> ResolverCorreoDestinatarioAsync(Guid usuarioId, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(_usuarioActual.CorreoElectronico))
        {
            return _usuarioActual.CorreoElectronico.Trim();
        }

        var destinatario = await _resolvedorCorreo.ResolverPorUsuarioIdAsync(usuarioId, ct);
        if (destinatario is null || !destinatario.Activo || string.IsNullOrWhiteSpace(destinatario.CorreoElectronico))
        {
            throw new OtpCorreoNoDisponibleException();
        }

        return destinatario.CorreoElectronico.Trim();
    }
}
