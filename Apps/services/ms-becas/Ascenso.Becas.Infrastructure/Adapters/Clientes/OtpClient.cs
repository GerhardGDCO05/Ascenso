using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ascenso.Becas.Application.Correlacion;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Ports;
using Ascenso.Becas.Domain.Servicios;

namespace Ascenso.Becas.Infrastructure.Adapters.Clientes;

/// <summary>Cliente interno de MS-PLT para consumo y conciliación OTP.</summary>
public sealed class OtpClient : IOtpClient
{
    private readonly HttpClient _cliente;
    private readonly ICorrelacionContexto _correlacion;
    private readonly bool _conciliacionHabilitada;

    public OtpClient(
        HttpClient cliente,
        ICorrelacionContexto correlacion,
        bool conciliacionHabilitada = true)
    {
        _cliente = cliente ?? throw new ArgumentNullException(nameof(cliente));
        _correlacion = correlacion ?? throw new ArgumentNullException(nameof(correlacion));
        _conciliacionHabilitada = conciliacionHabilitada;
    }

    public async Task<ResultadoConsumoOtp> ConsumirAsync(
        Guid autorizacionOtpId,
        Guid usuarioId,
        TipoOperacionOTP operacion,
        string recursoTipo,
        Guid recursoId,
        string huellaPayload,
        string codigo,
        CancellationToken cancellationToken = default)
    {
        ValidarVinculacion(autorizacionOtpId, usuarioId, recursoTipo, recursoId, huellaPayload);
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);
        var clave = ClaveIdempotencia(autorizacionOtpId);
        var huella = CalcularHuella(autorizacionOtpId, usuarioId, operacion,
            recursoTipo, recursoId, huellaPayload);

        using var peticion = SolicitudIntegracion.Crear(
            HttpMethod.Post, "internal/v1/otp/consumir", _correlacion);
        peticion.Headers.TryAddWithoutValidation(
            ProgramasClient.EncabezadoIdempotencia, clave);
        peticion.Content = SolicitudIntegracion.ContenidoJson(new
        {
            autorizacionOtpId,
            usuarioId,
            operacion = operacion.ACodigo(),
            recursoTipo,
            recursoId,
            huellaPayload,
            codigo
        });

        using var respuesta = await EnviarAsync(peticion, cancellationToken);
        var cuerpo = await SolicitudIntegracion.LeerCuerpoAsync(respuesta, cancellationToken);
        if (respuesta.StatusCode == HttpStatusCode.OK)
        {
            var resultado = LeerJson<RespuestaConsumo>(cuerpo);
            if (resultado?.Consumido == false && !string.IsNullOrWhiteSpace(resultado.CodigoError))
                return new ResultadoConsumoOtp(false, resultado.CodigoError);
            if (resultado?.Consumido != true
                || resultado.ReciboConsumoId is not { } recibo
                || recibo == Guid.Empty
                || resultado.AutorizacionOtpId != autorizacionOtpId
                || !string.Equals(resultado.ClaveIdempotencia, clave, StringComparison.Ordinal)
                || !string.Equals(resultado.HuellaVinculacion, huella, StringComparison.Ordinal)
                || resultado.FechaConsumoUtc is null)
                throw NoDisponible();

            return new ResultadoConsumoOtp(true, null,
                ReciboConsumoId: recibo,
                AutorizacionOtpId: resultado.AutorizacionOtpId,
                ClaveIdempotencia: resultado.ClaveIdempotencia,
                HuellaVinculacion: resultado.HuellaVinculacion,
                FechaConsumoUtc: resultado.FechaConsumoUtc);
        }

        if (respuesta.StatusCode == HttpStatusCode.NoContent
            || respuesta.IsSuccessStatusCode)
            throw NoDisponible();

        return await MapearErrorConsumoAsync(respuesta, cuerpo);
    }

    public async Task<ResultadoConsultaConsumoOtp> ConsultarConsumoAsync(
        Guid autorizacionOtpId,
        Guid usuarioId,
        TipoOperacionOTP operacion,
        string recursoTipo,
        Guid recursoId,
        string huellaPayload,
        CancellationToken cancellationToken = default)
    {
        if (!_conciliacionHabilitada)
            throw NoDisponible();
        ValidarVinculacion(autorizacionOtpId, usuarioId, recursoTipo, recursoId, huellaPayload);
        var clave = ClaveIdempotencia(autorizacionOtpId);
        var huella = CalcularHuella(autorizacionOtpId, usuarioId, operacion,
            recursoTipo, recursoId, huellaPayload);

        using var peticion = SolicitudIntegracion.Crear(
            HttpMethod.Get,
            $"internal/v1/otp/consumos/{Uri.EscapeDataString(clave)}",
            _correlacion);
        using var respuesta = await EnviarAsync(peticion, cancellationToken);
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
            return new ResultadoConsultaConsumoOtp(EstadoConciliacionOtp.NoEncontrado);

        var cuerpo = await SolicitudIntegracion.LeerCuerpoAsync(respuesta, cancellationToken);
        if (respuesta.StatusCode != HttpStatusCode.OK)
            throw NoDisponible();

        var estado = LeerJson<RespuestaConsulta>(cuerpo) ?? throw NoDisponible();
        if (estado.AutorizacionOtpId != autorizacionOtpId
            || !string.Equals(estado.ClaveIdempotencia, clave, StringComparison.Ordinal)
            || !string.Equals(estado.HuellaVinculacion, huella, StringComparison.Ordinal))
            throw NoDisponible();

        var estadoMapeado = estado.Estado switch
        {
            "CONSUMIDO" => EstadoConciliacionOtp.Consumido,
            "PENDIENTE" => EstadoConciliacionOtp.Pendiente,
            "EXPIRADO" => EstadoConciliacionOtp.Expirado,
            "BLOQUEADO" => EstadoConciliacionOtp.Bloqueado,
            _ => throw NoDisponible()
        };
        if (estadoMapeado == EstadoConciliacionOtp.Consumido
            ? estado.ReciboConsumoId is not { } recibo
                || recibo == Guid.Empty
                || estado.FechaConsumoUtc is null
            : estado.ReciboConsumoId is not null || estado.FechaConsumoUtc is not null)
            throw NoDisponible();

        return new ResultadoConsultaConsumoOtp(estadoMapeado,
            estado.ReciboConsumoId, estado.AutorizacionOtpId,
            estado.ClaveIdempotencia, estado.HuellaVinculacion,
            estado.FechaConsumoUtc);
    }

    private static Task<ResultadoConsumoOtp> MapearErrorConsumoAsync(
        HttpResponseMessage respuesta, string cuerpo)
    {
        var codigo = LeerCodigoError(cuerpo);
        if (respuesta.StatusCode == HttpStatusCode.Unauthorized)
            throw NoDisponible();

        if (respuesta.StatusCode == HttpStatusCode.Forbidden)
        {
            if (string.Equals(codigo, "OTP_BLOQUEADO", StringComparison.Ordinal))
                return Task.FromResult(new ResultadoConsumoOtp(false, codigo));
            throw NoDisponible();
        }

        if (respuesta.StatusCode == HttpStatusCode.Conflict)
        {
            if (codigo is "OTP_YA_CONSUMIDO" or "OTP_IDEMPOTENCIA_CONFLICTO")
                return Task.FromResult(new ResultadoConsumoOtp(false, codigo));
            throw NoDisponible();
        }

        if (respuesta.StatusCode is HttpStatusCode.NotFound
            or HttpStatusCode.Gone
            || (int)respuesta.StatusCode == 422)
        {
            if (!string.IsNullOrWhiteSpace(codigo))
                return Task.FromResult(new ResultadoConsumoOtp(false, codigo));
            throw NoDisponible();
        }

        throw NoDisponible();
    }

    private static string? LeerCodigoError(string cuerpo)
    {
        if (string.IsNullOrWhiteSpace(cuerpo))
            return null;
        var error = LeerJson<RespuestaError>(cuerpo);
        return error?.Codigo ?? error?.Code;
    }

    private async Task<HttpResponseMessage> EnviarAsync(
        HttpRequestMessage peticion, CancellationToken cancellationToken)
    {
        try
        {
            return await _cliente.SendAsync(peticion,
                HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (HttpRequestException)
        {
            throw NoDisponible();
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw NoDisponible();
        }
    }

    private static T? LeerJson<T>(string cuerpo)
    {
        if (string.IsNullOrWhiteSpace(cuerpo))
            return default;
        try
        {
            return JsonSerializer.Deserialize<T>(cuerpo, SolicitudIntegracion.OpcionesJson);
        }
        catch (JsonException)
        {
            throw NoDisponible();
        }
    }

    private static bool EsProblemJson(HttpResponseMessage respuesta)
        => string.Equals(respuesta.Content.Headers.ContentType?.MediaType,
            "application/problem+json", StringComparison.OrdinalIgnoreCase);

    private static string ClaveIdempotencia(Guid autorizacionOtpId)
        => $"otp-{autorizacionOtpId:N}";

    private static string CalcularHuella(
        Guid autorizacionOtpId, Guid usuarioId, TipoOperacionOTP operacion,
        string recursoTipo, Guid recursoId, string huellaPayload)
        => CalculadorHuellaVinculacionOtp.Calcular(autorizacionOtpId,
            usuarioId, operacion, recursoTipo, recursoId, huellaPayload);

    private static void ValidarVinculacion(
        Guid autorizacionOtpId, Guid usuarioId, string recursoTipo,
        Guid recursoId, string huellaPayload)
    {
        if (autorizacionOtpId == Guid.Empty)
            throw new ArgumentException("La autorización OTP es obligatoria.", nameof(autorizacionOtpId));
        if (usuarioId == Guid.Empty)
            throw new ArgumentException("El usuario es obligatorio.", nameof(usuarioId));
        ArgumentException.ThrowIfNullOrWhiteSpace(recursoTipo);
        if (recursoId == Guid.Empty)
            throw new ArgumentException("El recurso es obligatorio.", nameof(recursoId));
        ArgumentException.ThrowIfNullOrWhiteSpace(huellaPayload);
    }

    private static DependenciaNoDisponibleException NoDisponible()
        => new("MS-PLT");

    private sealed record RespuestaConsumo
    {
        [JsonPropertyName("consumido")]
        public bool? Consumido { get; init; }
        [JsonPropertyName("codigoError")]
        public string? CodigoError { get; init; }
        [JsonPropertyName("reciboConsumoId")]
        public Guid? ReciboConsumoId { get; init; }
        [JsonPropertyName("autorizacionOtpId")]
        public Guid? AutorizacionOtpId { get; init; }
        [JsonPropertyName("claveIdempotencia")]
        public string? ClaveIdempotencia { get; init; }
        [JsonPropertyName("huellaVinculacion")]
        public string? HuellaVinculacion { get; init; }
        [JsonPropertyName("fechaConsumoUtc")]
        public DateTimeOffset? FechaConsumoUtc { get; init; }
    }

    private sealed record RespuestaConsulta
    {
        [JsonPropertyName("estado")]
        public string? Estado { get; init; }
        [JsonPropertyName("reciboConsumoId")]
        public Guid? ReciboConsumoId { get; init; }
        [JsonPropertyName("autorizacionOtpId")]
        public Guid? AutorizacionOtpId { get; init; }
        [JsonPropertyName("claveIdempotencia")]
        public string? ClaveIdempotencia { get; init; }
        [JsonPropertyName("huellaVinculacion")]
        public string? HuellaVinculacion { get; init; }
        [JsonPropertyName("fechaConsumoUtc")]
        public DateTimeOffset? FechaConsumoUtc { get; init; }
    }

    private sealed record RespuestaError
    {
        [JsonPropertyName("codigo")]
        public string? Codigo { get; init; }
        [JsonPropertyName("code")]
        public string? Code { get; init; }
    }
}
