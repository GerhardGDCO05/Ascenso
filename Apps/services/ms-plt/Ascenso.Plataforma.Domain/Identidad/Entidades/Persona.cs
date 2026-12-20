using Ascenso.Plataforma.Domain.Comun;

namespace Ascenso.Plataforma.Domain.Identidad.Entidades;

/// <summary>
/// Datos personales e identificación básica de un individuo vinculado a una cuenta de usuario.
/// </summary>
public sealed class Persona : EntidadAuditable
{
    public const int LongitudMaximaNombres = 100;
    public const int LongitudMaximaApellidos = 100;
    public const int LongitudMaximaEmail = 200;
    public const int LongitudMaximaTipoDocumento = 30;
    public const int LongitudMaximaNumeroDocumento = 40;
    public const int LongitudMaximaTelefono = 30;

    private Persona()
    {
    }

    private Persona(
        Guid id,
        string nombres,
        string apellidos,
        string email,
        string? tipoDocumento,
        string? numeroDocumento,
        string? telefono,
        DateTimeOffset fechaCreacionUtc,
        Guid usuarioCreacionId)
        : base(id, fechaCreacionUtc, usuarioCreacionId)
    {
        Nombres = nombres;
        Apellidos = apellidos;
        Email = email;
        TipoDocumento = tipoDocumento;
        NumeroDocumento = numeroDocumento;
        Telefono = telefono;
    }

    public string Nombres { get; private set; } = string.Empty;

    public string Apellidos { get; private set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;

    public string? TipoDocumento { get; private set; }

    public string? NumeroDocumento { get; private set; }

    public string? Telefono { get; private set; }

    public static Persona Crear(
        Guid id,
        string nombres,
        string apellidos,
        string email,
        string? tipoDocumento,
        string? numeroDocumento,
        string? telefono,
        DateTimeOffset ahoraUtc,
        Guid actorId)
    {
        var nombresLimpios = ValidarObligatorio(nombres, LongitudMaximaNombres, nameof(nombres));
        var apellidosLimpios = ValidarObligatorio(apellidos, LongitudMaximaApellidos, nameof(apellidos));
        var emailLimpio = ValidarEmail(email);
        var tipoDocLimpio = ValidarOpcional(tipoDocumento, LongitudMaximaTipoDocumento, nameof(tipoDocumento));
        var numeroDocLimpio = ValidarOpcional(numeroDocumento, LongitudMaximaNumeroDocumento, nameof(numeroDocumento));
        var telefonoLimpio = ValidarOpcional(telefono, LongitudMaximaTelefono, nameof(telefono));

        return new Persona(
            id,
            nombresLimpios,
            apellidosLimpios,
            emailLimpio,
            tipoDocLimpio,
            numeroDocLimpio,
            telefonoLimpio,
            ahoraUtc,
            actorId);
    }

    public static string ValidarEmail(string email)
    {
        var limpio = ValidarObligatorio(email, LongitudMaximaEmail, nameof(email)).ToLowerInvariant();
        var indiceArroba = limpio.IndexOf('@', StringComparison.Ordinal);

        if (indiceArroba <= 0
            || indiceArroba == limpio.Length - 1
            || limpio.IndexOf('.', indiceArroba) <= indiceArroba + 1)
        {
            throw new ArgumentException($"El correo electrónico '{email}' no tiene un formato válido.", nameof(email));
        }

        return limpio;
    }

    private static string ValidarObligatorio(string valor, int maxLongitud, string parametro)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            throw new ArgumentException($"El campo '{parametro}' es obligatorio.", parametro);
        }

        var limpio = valor.Trim();
        if (limpio.Length > maxLongitud)
        {
            throw new ArgumentException(
                $"El campo '{parametro}' no puede exceder {maxLongitud} caracteres.",
                parametro);
        }

        return limpio;
    }

    private static string? ValidarOpcional(string? valor, int maxLongitud, string parametro)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return null;
        }

        var limpio = valor.Trim();
        if (limpio.Length > maxLongitud)
        {
            throw new ArgumentException(
                $"El campo '{parametro}' no puede exceder {maxLongitud} caracteres.",
                parametro);
        }

        return limpio;
    }
}
