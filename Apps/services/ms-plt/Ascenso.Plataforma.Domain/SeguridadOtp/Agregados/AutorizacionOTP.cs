using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.SeguridadOtp.Enums;
using Ascenso.Plataforma.Domain.SeguridadOtp.Servicios;

namespace Ascenso.Plataforma.Domain.SeguridadOtp.Agregados;

/// <summary>
/// Agregado raíz que gobierna el ciclo de vida de una autorización OTP transaccional
/// para operaciones financieras y de ciclo de vida críticas (RN-PLT-03).
/// </summary>
public sealed class AutorizacionOTP : AggregateRoot
{
    public const int VigenciaMinutos = 5;
    public const int MaxIntentosPorDefecto = 3;
    public const int DuracionBloqueoMinutos = 15;

    public const int LongitudMaximaOperacion = 40;
    public const int LongitudMaximaRecursoTipo = 40;
    public const int LongitudMaximaHuellaPayload = 128;
    public const int LongitudHuellaVinculacion = 64;
    public const int LongitudMaximaCodigoHash = 256;
    public const int LongitudMaximaCanal = 40;
    public const int LongitudMaximaEstado = 20;
    public const int LongitudMaximaIpSolicitud = 64;
    public const int LongitudMaximaClaveIdempotencia = 128;

    private AutorizacionOTP()
    {
    }

    private AutorizacionOTP(
        Guid id,
        Guid usuarioId,
        TipoOperacionOtp operacion,
        string recursoTipo,
        Guid recursoId,
        string huellaPayload,
        string huellaVinculacion,
        string codigoHash,
        CanalOtp canal,
        DateTimeOffset fechaGeneracionUtc,
        DateTimeOffset fechaExpiracionUtc,
        int maxIntentos,
        string? ipSolicitud,
        Guid usuarioCreacionId)
        : base(id, fechaGeneracionUtc, usuarioCreacionId)
    {
        UsuarioId = usuarioId;
        Operacion = operacion;
        RecursoTipo = recursoTipo;
        RecursoId = recursoId;
        HuellaPayload = huellaPayload;
        HuellaVinculacion = huellaVinculacion;
        CodigoHash = codigoHash;
        Canal = canal;
        Estado = EstadoOtp.Pendiente;
        FechaGeneracion = fechaGeneracionUtc;
        FechaExpiracion = fechaExpiracionUtc;
        FechaConsumo = null;
        IntentosFallidos = 0;
        MaxIntentos = maxIntentos;
        BloqueadoHasta = null;
        IpSolicitud = ipSolicitud;
        ReciboConsumoId = null;
        ClaveIdempotencia = null;
    }

    public Guid UsuarioId { get; private set; }

    public TipoOperacionOtp Operacion { get; private set; }

    public string RecursoTipo { get; private set; } = string.Empty;

    public Guid RecursoId { get; private set; }

    public string HuellaPayload { get; private set; } = string.Empty;

    public string HuellaVinculacion { get; private set; } = string.Empty;

    public string CodigoHash { get; private set; } = string.Empty;

    public CanalOtp Canal { get; private set; }

    public EstadoOtp Estado { get; private set; }

    public DateTimeOffset FechaGeneracion { get; private set; }

    public DateTimeOffset FechaExpiracion { get; private set; }

    public DateTimeOffset? FechaConsumo { get; private set; }

    public int IntentosFallidos { get; private set; }

    public int MaxIntentos { get; private set; }

    public DateTimeOffset? BloqueadoHasta { get; private set; }

    public string? IpSolicitud { get; private set; }

    public Guid? ReciboConsumoId { get; private set; }

    public string? ClaveIdempotencia { get; private set; }

    public static AutorizacionOTP Emitir(
        Guid id,
        Guid usuarioId,
        TipoOperacionOtp operacion,
        string recursoTipo,
        Guid recursoId,
        string huellaPayload,
        string codigoHash,
        DateTimeOffset ahoraUtc,
        Guid usuarioActorId,
        string? ipSolicitud = null,
        CanalOtp canal = CanalOtp.CorreoElectronico)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("El identificador de la autorización OTP es obligatorio.", nameof(id));
        }

        if (usuarioId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del usuario es obligatorio.", nameof(usuarioId));
        }

        if (recursoId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del recurso es obligatorio.", nameof(recursoId));
        }

        if (ahoraUtc == default)
        {
            throw new ArgumentException("La fecha de generación es obligatoria.", nameof(ahoraUtc));
        }

        if (usuarioActorId == Guid.Empty)
        {
            throw new ArgumentException("El usuario actor es obligatorio.", nameof(usuarioActorId));
        }

        _ = operacion.ACodigo();
        _ = canal.ACodigo();

        var recursoTipoNormalizado = CalculadorHuellaVinculacionOtp.NormalizarRecursoTipo(recursoTipo);
        if (recursoTipoNormalizado.Length > LongitudMaximaRecursoTipo)
        {
            throw new ArgumentException(
                $"El tipo de recurso no puede superar {LongitudMaximaRecursoTipo} caracteres.",
                nameof(recursoTipo));
        }

        var huellaPayloadNormalizada = CalculadorHuellaVinculacionOtp.NormalizarHuellaPayload(huellaPayload);
        if (huellaPayloadNormalizada.Length > LongitudMaximaHuellaPayload)
        {
            throw new ArgumentException(
                $"La huella del payload no puede superar {LongitudMaximaHuellaPayload} caracteres.",
                nameof(huellaPayload));
        }

        if (string.IsNullOrWhiteSpace(codigoHash))
        {
            throw new ArgumentException("El hash del código OTP es obligatorio.", nameof(codigoHash));
        }

        var codigoHashLimpio = codigoHash.Trim();
        if (codigoHashLimpio.Length > LongitudMaximaCodigoHash)
        {
            throw new ArgumentException(
                $"El hash del código OTP no puede superar {LongitudMaximaCodigoHash} caracteres.",
                nameof(codigoHash));
        }

        string? ipNormalizada = null;
        if (!string.IsNullOrWhiteSpace(ipSolicitud))
        {
            ipNormalizada = ipSolicitud.Trim();
            if (ipNormalizada.Length > LongitudMaximaIpSolicitud)
            {
                ipNormalizada = ipNormalizada[..LongitudMaximaIpSolicitud];
            }
        }

        var fechaGeneracionUtc = ahoraUtc.ToUniversalTime();
        var fechaExpiracionUtc = fechaGeneracionUtc.AddMinutes(VigenciaMinutos);
        var huellaVinculacion = CalculadorHuellaVinculacionOtp.Calcular(
            id,
            usuarioId,
            operacion,
            recursoTipoNormalizado,
            recursoId,
            huellaPayloadNormalizada);

        return new AutorizacionOTP(
            id,
            usuarioId,
            operacion,
            recursoTipoNormalizado,
            recursoId,
            huellaPayloadNormalizada,
            huellaVinculacion,
            codigoHashLimpio,
            canal,
            fechaGeneracionUtc,
            fechaExpiracionUtc,
            MaxIntentosPorDefecto,
            ipNormalizada,
            usuarioActorId);
    }

    public bool EstaExpirada(DateTimeOffset ahoraUtc)
        => Estado == EstadoOtp.Expirada
            || (Estado == EstadoOtp.Pendiente && ahoraUtc.ToUniversalTime() > FechaExpiracion);

    public bool TieneBloqueoVigente(DateTimeOffset ahoraUtc)
        => BloqueadoHasta.HasValue && BloqueadoHasta.Value > ahoraUtc.ToUniversalTime();

    /// <summary>
    /// Incrementa el contador de intentos fallidos. Al alcanzar <see cref="MaxIntentos"/>,
    /// transiciona la autorización a <see cref="EstadoOtp.Bloqueada"/> por 15 minutos UTC y devuelve <c>true</c>.
    /// </summary>
    public bool RegistrarIntentoFallido(DateTimeOffset ahoraUtc, Guid usuarioActorId)
    {
        ValidarAuditoriaOperacion(ahoraUtc, usuarioActorId);
        AsegurarEstadoPendiente();

        IntentosFallidos++;

        if (IntentosFallidos >= MaxIntentos)
        {
            BloqueadoHasta = ahoraUtc.ToUniversalTime().AddMinutes(DuracionBloqueoMinutos);
            TransicionarEstado(EstadoOtp.Bloqueada, ahoraUtc, usuarioActorId);
            return true;
        }

        ActualizarAuditoria(usuarioActorId, ahoraUtc);
        return false;
    }

    /// <summary>
    /// Marca una autorización pendiente como expirada. Es idempotente si ya está en <see cref="EstadoOtp.Expirada"/>.
    /// </summary>
    public void MarcarExpirada(DateTimeOffset ahoraUtc, Guid usuarioActorId)
    {
        ValidarAuditoriaOperacion(ahoraUtc, usuarioActorId);

        if (Estado == EstadoOtp.Expirada)
        {
            return;
        }

        AsegurarEstadoPendiente();
        TransicionarEstado(EstadoOtp.Expirada, ahoraUtc, usuarioActorId);
    }

    /// <summary>
    /// Marca la autorización como consumida de forma definitiva asignando su recibo y clave de idempotencia.
    /// </summary>
    public void Consumir(
        Guid reciboConsumoId,
        string claveIdempotencia,
        DateTimeOffset ahoraUtc,
        Guid usuarioActorId)
    {
        if (reciboConsumoId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del recibo de consumo es obligatorio.", nameof(reciboConsumoId));
        }

        if (string.IsNullOrWhiteSpace(claveIdempotencia))
        {
            throw new ArgumentException("La clave de idempotencia es obligatoria.", nameof(claveIdempotencia));
        }

        var claveNormalizada = claveIdempotencia.Trim();
        if (claveNormalizada.Length > LongitudMaximaClaveIdempotencia)
        {
            throw new ArgumentException(
                $"La clave de idempotencia no puede superar {LongitudMaximaClaveIdempotencia} caracteres.",
                nameof(claveIdempotencia));
        }

        ValidarAuditoriaOperacion(ahoraUtc, usuarioActorId);
        AsegurarEstadoPendiente();

        var instanteUtc = ahoraUtc.ToUniversalTime();
        if (instanteUtc > FechaExpiracion)
        {
            throw new OtpExpiradoException();
        }

        ReciboConsumoId = reciboConsumoId;
        ClaveIdempotencia = claveNormalizada;
        FechaConsumo = instanteUtc;
        TransicionarEstado(EstadoOtp.Consumida, instanteUtc, usuarioActorId);
    }

    private void AsegurarEstadoPendiente()
    {
        switch (Estado)
        {
            case EstadoOtp.Pendiente:
                return;
            case EstadoOtp.Consumida:
                throw new OtpYaConsumidoException();
            case EstadoOtp.Bloqueada:
                throw new OtpBloqueadoException();
            case EstadoOtp.Expirada:
                throw new OtpExpiradoException();
            default:
                throw new InvalidOperationException($"Estado OTP no soportado: {Estado}.");
        }
    }

    private void TransicionarEstado(EstadoOtp nuevoEstado, DateTimeOffset ahoraUtc, Guid usuarioActorId)
    {
        if (Estado != EstadoOtp.Pendiente)
        {
            throw new InvalidOperationException(
                $"No es posible transicionar una autorización OTP desde estado {Estado.ACodigo()} hacia {nuevoEstado.ACodigo()}.");
        }

        Estado = nuevoEstado;
        ActualizarAuditoria(usuarioActorId, ahoraUtc);
    }

    private static void ValidarAuditoriaOperacion(DateTimeOffset ahoraUtc, Guid usuarioActorId)
    {
        if (ahoraUtc == default)
        {
            throw new ArgumentException("La fecha de operación es obligatoria.", nameof(ahoraUtc));
        }

        if (usuarioActorId == Guid.Empty)
        {
            throw new ArgumentException("El usuario actor es obligatorio.", nameof(usuarioActorId));
        }
    }
}
