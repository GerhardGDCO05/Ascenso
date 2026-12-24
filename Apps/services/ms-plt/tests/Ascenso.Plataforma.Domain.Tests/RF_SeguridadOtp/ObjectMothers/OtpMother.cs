using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.SeguridadOtp.Agregados;
using Ascenso.Plataforma.Domain.SeguridadOtp.Enums;

namespace Ascenso.Plataforma.Domain.Tests.RF_SeguridadOtp.ObjectMothers;

/// <summary>
/// Object Mother para crear instancias frescas y deterministas del dominio de seguridad OTP (RN-PLT-03).
/// </summary>
internal static class OtpMother
{
    public static readonly DateTimeOffset FechaBaseUtc = new(2026, 12, 20, 14, 0, 0, TimeSpan.Zero);
    public static readonly Guid UsuarioId = Guid.Parse("01950000-0000-7000-8000-000000009101");
    public static readonly Guid RecursoId = Guid.Parse("01950000-0000-7000-8000-000000009201");
    public static readonly Guid ReciboId = Guid.Parse("01950000-0000-7000-8000-000000009301");
    public const string RecursoTipoDefecto = "BECA";
    public const string HuellaPayloadDefecto = "A1B2C3D4E5F60708090A0B0C0D0E0F10";
    public const string CodigoHashDefecto = "v1$100000$c2FsdDE2Ynl0ZXMxMjM0NQ==$aGFzaDMyYnl0ZXMxMjM0NTY3ODkwMTIzNDU2Nzg5MDEy";
    public const string ClaveIdempotenciaDefecto = "otp-01950000000070008000000000009401";

    public static AutorizacionOTP CrearPendiente(
        Guid? id = null,
        Guid? usuarioId = null,
        TipoOperacionOtp operacion = TipoOperacionOtp.ConfirmarDesembolso,
        string recursoTipo = RecursoTipoDefecto,
        Guid? recursoId = null,
        string huellaPayload = HuellaPayloadDefecto,
        string codigoHash = CodigoHashDefecto,
        DateTimeOffset? ahoraUtc = null,
        string? ipSolicitud = "192.168.10.25")
    {
        var fecha = ahoraUtc ?? FechaBaseUtc;
        var autorizacionId = id ?? UuidV7.Nuevo(fecha);
        var usuario = usuarioId ?? UsuarioId;

        return AutorizacionOTP.Emitir(
            autorizacionId,
            usuario,
            operacion,
            recursoTipo,
            recursoId ?? RecursoId,
            huellaPayload,
            codigoHash,
            fecha,
            usuario,
            ipSolicitud);
    }

    public static AutorizacionOTP CrearConsumida(
        Guid? id = null,
        string claveIdempotencia = ClaveIdempotenciaDefecto,
        DateTimeOffset? ahoraUtc = null)
    {
        var fecha = ahoraUtc ?? FechaBaseUtc;
        var autorizacion = CrearPendiente(id: id, ahoraUtc: fecha);
        autorizacion.Consumir(ReciboId, claveIdempotencia, fecha.AddMinutes(1), UsuarioSistema.Id);
        return autorizacion;
    }

    public static AutorizacionOTP CrearBloqueada(
        Guid? id = null,
        DateTimeOffset? ahoraUtc = null)
    {
        var fecha = ahoraUtc ?? FechaBaseUtc;
        var autorizacion = CrearPendiente(id: id, ahoraUtc: fecha);
        autorizacion.RegistrarIntentoFallido(fecha.AddSeconds(10), UsuarioSistema.Id);
        autorizacion.RegistrarIntentoFallido(fecha.AddSeconds(20), UsuarioSistema.Id);
        autorizacion.RegistrarIntentoFallido(fecha.AddSeconds(30), UsuarioSistema.Id);
        return autorizacion;
    }

    public static AutorizacionOTP CrearExpirada(
        Guid? id = null,
        DateTimeOffset? ahoraUtc = null)
    {
        var fecha = ahoraUtc ?? FechaBaseUtc;
        var autorizacion = CrearPendiente(id: id, ahoraUtc: fecha);
        autorizacion.MarcarExpirada(fecha.AddMinutes(6), UsuarioSistema.Id);
        return autorizacion;
    }
}
