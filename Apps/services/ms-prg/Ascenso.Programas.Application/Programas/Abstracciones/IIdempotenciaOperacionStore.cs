using System.Security.Cryptography;
using System.Text;
using Ascenso.Programas.Domain.Excepciones;

namespace Ascenso.Programas.Application.Programas.Abstracciones;

public sealed record ResultadoIdempotente<TResponse>(
    TResponse Respuesta,
    int EstadoHttp,
    bool EsReintento);

public sealed record RegistroIdempotenciaLectura<TResponse>(
    TResponse Respuesta,
    string HuellaPayload,
    int EstadoHttp,
    DateTimeOffset FechaCreacion);

/// <summary>
/// Puerto de persistencia transaccional para garantizar idempotencia real mediante <c>Idempotency-Key</c>.
/// </summary>
public interface IIdempotenciaOperacionStore
{
    Task<ResultadoIdempotente<TResponse>> EjecutarAsync<TResponse>(
        string claveIdempotencia,
        string operacion,
        string huellaPayload,
        int estadoHttpExito,
        Func<CancellationToken, Task<TResponse>> ejecutarOperacionAsync,
        CancellationToken cancellationToken = default)
        where TResponse : class;

    Task<RegistroIdempotenciaLectura<TResponse>?> ObtenerAsync<TResponse>(
        string claveIdempotencia,
        string operacion,
        CancellationToken cancellationToken = default)
        where TResponse : class;
}

public static class HuellaIdempotencia
{
    public const int LongitudMaximaClave = 200;

    public static string NormalizarClave(string? clave)
    {
        if (string.IsNullOrWhiteSpace(clave))
        {
            throw new IdempotencyKeyRequeridaException();
        }

        var normalizada = clave.Trim();
        if (normalizada.Length > LongitudMaximaClave)
        {
            throw new IdempotencyKeyRequeridaException(
                $"El encabezado 'Idempotency-Key' no puede superar los {LongitudMaximaClave} caracteres.");
        }

        if (normalizada.Any(char.IsControl))
        {
            throw new IdempotencyKeyRequeridaException(
                "El encabezado 'Idempotency-Key' no puede contener caracteres de control.");
        }

        return normalizada;
    }

    public static string Calcular(params string[] partes)
    {
        var canónico = string.Join('|', partes.Select(parte => parte?.Trim() ?? string.Empty));
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(canónico));
        return Convert.ToHexStringLower(bytes);
    }
}
