using System.Text.RegularExpressions;
using Ascenso.Plataforma.Domain.Comun;

namespace Ascenso.Plataforma.Domain.Rbac.Entidades;

/// <summary>
/// Permiso atómico del catálogo oficial de la plataforma en formato <c>recurso:accion</c>.
/// </summary>
public sealed partial class Permiso : EntidadAuditable
{
    public const int LongitudMaximaCodigo = 100;
    public const int LongitudMaximaNombre = 120;
    public const int LongitudMaximaDescripcion = 300;
    public const int LongitudMaximaModulo = 60;

    private Permiso()
    {
    }

    private Permiso(
        Guid id,
        string codigo,
        string nombre,
        string descripcion,
        string modulo,
        bool esSensible,
        DateTimeOffset fechaCreacionUtc,
        Guid usuarioCreacionId)
        : base(id, fechaCreacionUtc, usuarioCreacionId)
    {
        Codigo = codigo;
        Nombre = nombre;
        Descripcion = descripcion;
        Modulo = modulo;
        EsSensible = esSensible;
    }

    public string Codigo { get; private set; } = string.Empty;

    public string Nombre { get; private set; } = string.Empty;

    public string Descripcion { get; private set; } = string.Empty;

    public string Modulo { get; private set; } = string.Empty;

    public bool EsSensible { get; private set; }

    public static Permiso Crear(
        Guid id,
        string codigo,
        string nombre,
        string descripcion,
        string modulo,
        bool esSensible,
        DateTimeOffset fechaCreacionUtc,
        Guid usuarioCreacionId)
    {
        var codigoNormalizado = ValidarCodigo(codigo);
        var nombreLimpio = ValidarTextoObligatorio(nombre, LongitudMaximaNombre, nameof(nombre));
        var descripcionLimpia = ValidarTextoObligatorio(descripcion, LongitudMaximaDescripcion, nameof(descripcion));
        var moduloLimpio = ValidarTextoObligatorio(modulo, LongitudMaximaModulo, nameof(modulo));

        return new Permiso(
            id,
            codigoNormalizado,
            nombreLimpio,
            descripcionLimpia,
            moduloLimpio,
            esSensible,
            fechaCreacionUtc,
            usuarioCreacionId);
    }

    private static string ValidarCodigo(string codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
        {
            throw new ArgumentException("El código del permiso es obligatorio.", nameof(codigo));
        }

        var limpio = codigo.Trim();

        if (limpio.Length > LongitudMaximaCodigo)
        {
            throw new ArgumentException(
                $"El código del permiso no puede exceder {LongitudMaximaCodigo} caracteres.",
                nameof(codigo));
        }

        if (!ExpresionCodigoPermiso().IsMatch(limpio))
        {
            throw new ArgumentException(
                $"El código de permiso '{limpio}' debe cumplir el formato 'recurso:accion' en minúsculas y sin tildes.",
                nameof(codigo));
        }

        return limpio;
    }

    private static string ValidarTextoObligatorio(string valor, int longitudMaxima, string nombreParametro)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            throw new ArgumentException($"El campo '{nombreParametro}' es obligatorio.", nombreParametro);
        }

        var limpio = valor.Trim();

        if (limpio.Length > longitudMaxima)
        {
            throw new ArgumentException(
                $"El campo '{nombreParametro}' no puede exceder {longitudMaxima} caracteres.",
                nombreParametro);
        }

        return limpio;
    }

    [GeneratedRegex("^[a-z][a-z0-9_]*:[a-z][a-z0-9_]*$", RegexOptions.CultureInvariant)]
    private static partial Regex ExpresionCodigoPermiso();
}
