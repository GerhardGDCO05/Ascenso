using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Application.SeguridadOtp.Comandos.ConsumirOtp;
using Ascenso.Plataforma.Application.SeguridadOtp.Comandos.SolicitarOtp;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.SeguridadOtp.Agregados;
using Ascenso.Plataforma.Domain.SeguridadOtp.Enums;
using NSubstitute;

namespace Ascenso.Plataforma.Application.Tests.RF_SeguridadOtp.ObjectMothers;

/// <summary>
/// Reloj determinista para pruebas unitarias de aplicación de seguridad OTP (RN-PLT-03).
/// </summary>
internal sealed class FakeTimeProviderOtp : TimeProvider
{
    private DateTimeOffset _ahoraUtc;

    public FakeTimeProviderOtp(DateTimeOffset ahoraUtc)
    {
        _ahoraUtc = ahoraUtc.ToUniversalTime();
    }

    public override DateTimeOffset GetUtcNow() => _ahoraUtc;

    public void Avanzar(TimeSpan delta) => _ahoraUtc = _ahoraUtc.Add(delta);
}

/// <summary>
/// Object Mother para crear comandos, usuarios y agregados OTP deterministas en pruebas de aplicación.
/// </summary>
internal static class OtpAplicacionMother
{
    public static readonly DateTimeOffset FechaBaseUtc = new(2026, 12, 20, 15, 0, 0, TimeSpan.Zero);
    public static readonly Guid UsuarioId = Guid.Parse("01950000-0000-7000-8000-000000008101");
    public static readonly Guid AutorizacionId = Guid.Parse("01950000-0000-7000-8000-000000008201");
    public static readonly Guid RecursoId = Guid.Parse("01950000-0000-7000-8000-000000008301");
    public static readonly Guid CorrelationId = Guid.Parse("01950000-0000-7000-8000-000000008401");
    public const string OperacionDefecto = "CONFIRMAR_DESEMBOLSO";
    public const string RecursoTipoDefecto = "DESEMBOLSO";
    public const string HuellaPayloadDefecto = "ABCDEF0123456789";
    public const string CodigoPlanoDefecto = "482910";
    public const string CodigoHashDefecto = "v1$100000$c2FsdDE2Ynl0ZXMxMjM0NQ==$aGFzaDMyYnl0ZXMxMjM0NTY3ODkwMTIzNDU2Nzg5MDEy";
    public const string CorreoUsuarioDefecto = "admin.financiero@ascenso.edu";
    public const string ClaveIdempotenciaDefecto = "otp-01950000000070008000000000008201";

    public static IUsuarioActual CrearUsuarioAutenticado(
        Guid? usuarioId = null,
        string? correoElectronico = CorreoUsuarioDefecto)
    {
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(true);
        usuario.UsuarioId.Returns(usuarioId ?? UsuarioId);
        usuario.CorreoElectronico.Returns(correoElectronico);
        return usuario;
    }

    public static IUsuarioActual CrearUsuarioAnonimo()
    {
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(false);
        usuario.UsuarioId.Returns(Guid.Empty);
        usuario.CorreoElectronico.Returns((string?)null);
        return usuario;
    }

    public static IUnitOfWork CrearUnitOfWorkTransaccional()
    {
        var uow = Substitute.For<IUnitOfWork>();
        uow.EjecutarEnTransaccionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => callInfo.Arg<Func<CancellationToken, Task>>()(callInfo.Arg<CancellationToken>()));
        return uow;
    }

    public static SolicitarOtpCommand CrearComandoSolicitar(
        string operacion = OperacionDefecto,
        string recursoTipo = RecursoTipoDefecto,
        Guid? recursoId = null,
        string huellaPayload = HuellaPayloadDefecto,
        string? ipSolicitud = "10.0.0.10")
        => new(operacion, recursoTipo, recursoId ?? RecursoId, huellaPayload, ipSolicitud);

    public static ConsumirOtpCommand CrearComandoConsumir(
        Guid? autorizacionOtpId = null,
        Guid? usuarioId = null,
        string operacion = OperacionDefecto,
        string recursoTipo = RecursoTipoDefecto,
        Guid? recursoId = null,
        string huellaPayload = HuellaPayloadDefecto,
        string codigo = CodigoPlanoDefecto,
        string claveIdempotencia = ClaveIdempotenciaDefecto,
        string? correlationId = null)
        => new(
            autorizacionOtpId ?? AutorizacionId,
            usuarioId ?? UsuarioId,
            operacion,
            recursoTipo,
            recursoId ?? RecursoId,
            huellaPayload,
            codigo,
            claveIdempotencia,
            correlationId ?? CorrelationId.ToString("D"));

    public static AutorizacionOTP CrearAutorizacionPendiente(
        Guid? id = null,
        Guid? usuarioId = null,
        TipoOperacionOtp operacion = TipoOperacionOtp.ConfirmarDesembolso,
        string recursoTipo = RecursoTipoDefecto,
        Guid? recursoId = null,
        string huellaPayload = HuellaPayloadDefecto,
        string codigoHash = CodigoHashDefecto,
        DateTimeOffset? ahoraUtc = null)
    {
        var fecha = ahoraUtc ?? FechaBaseUtc;
        var usuario = usuarioId ?? UsuarioId;
        return AutorizacionOTP.Emitir(
            id ?? AutorizacionId,
            usuario,
            operacion,
            recursoTipo,
            recursoId ?? RecursoId,
            huellaPayload,
            codigoHash,
            fecha,
            usuario,
            "10.0.0.10");
    }

    public static AutorizacionOTP CrearAutorizacionConsumida(
        Guid? id = null,
        Guid? reciboId = null,
        string claveIdempotencia = ClaveIdempotenciaDefecto,
        DateTimeOffset? ahoraUtc = null)
    {
        var fecha = ahoraUtc ?? FechaBaseUtc;
        var autorizacion = CrearAutorizacionPendiente(id: id, ahoraUtc: fecha);
        autorizacion.Consumir(
            reciboId ?? Guid.Parse("01950000-0000-7000-8000-000000008501"),
            claveIdempotencia,
            fecha.AddSeconds(45),
            UsuarioSistema.Id);
        return autorizacion;
    }

    public static AutorizacionOTP CrearAutorizacionBloqueada(
        Guid? id = null,
        DateTimeOffset? ahoraUtc = null)
    {
        var fecha = ahoraUtc ?? FechaBaseUtc;
        var autorizacion = CrearAutorizacionPendiente(id: id, ahoraUtc: fecha);
        autorizacion.RegistrarIntentoFallido(fecha.AddSeconds(10), UsuarioSistema.Id);
        autorizacion.RegistrarIntentoFallido(fecha.AddSeconds(20), UsuarioSistema.Id);
        autorizacion.RegistrarIntentoFallido(fecha.AddSeconds(30), UsuarioSistema.Id);
        return autorizacion;
    }
}
