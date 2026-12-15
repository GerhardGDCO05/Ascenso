using Ascenso.Programas.Domain.Comun;

namespace Ascenso.Programas.Infrastructure.Persistence.Entidades;

/// <summary>
/// Registro técnico de idempotencia transaccional para operaciones internas <c>POST</c>.
/// </summary>
public sealed class RegistroIdempotencia
{
    private RegistroIdempotencia()
    {
    }

    private RegistroIdempotencia(
        Guid id,
        string claveIdempotencia,
        string operacion,
        string huellaPayload,
        int estadoHttp,
        string respuestaJson,
        DateTimeOffset fechaCreacion)
    {
        Id = id;
        ClaveIdempotencia = claveIdempotencia;
        Operacion = operacion;
        HuellaPayload = huellaPayload;
        EstadoHttp = estadoHttp;
        RespuestaJson = respuestaJson;
        FechaCreacion = fechaCreacion;
    }

    public Guid Id { get; private set; }

    public string ClaveIdempotencia { get; private set; } = string.Empty;

    public string Operacion { get; private set; } = string.Empty;

    public string HuellaPayload { get; private set; } = string.Empty;

    public int EstadoHttp { get; private set; }

    public string RespuestaJson { get; private set; } = string.Empty;

    public DateTimeOffset FechaCreacion { get; private set; }

    public static RegistroIdempotencia Crear(
        string claveIdempotencia,
        string operacion,
        string huellaPayload,
        int estadoHttp,
        string respuestaJson,
        DateTimeOffset fechaCreacion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(claveIdempotencia);
        ArgumentException.ThrowIfNullOrWhiteSpace(operacion);
        ArgumentException.ThrowIfNullOrWhiteSpace(huellaPayload);
        ArgumentException.ThrowIfNullOrWhiteSpace(respuestaJson);

        var fechaUtc = fechaCreacion.ToUniversalTime();

        return new RegistroIdempotencia(
            UuidV7.Nuevo(fechaUtc),
            claveIdempotencia.Trim(),
            operacion.Trim(),
            huellaPayload.Trim(),
            estadoHttp,
            respuestaJson,
            fechaUtc);
    }
}
