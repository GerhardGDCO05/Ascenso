namespace Ascenso.Plataforma.Application.Comunicaciones.Servicios;

/// <summary>
/// Formatea referencias cortas y legibles (<c>PREFIJO-XXXXXXXX</c>) para correos y avisos
/// sin exponer UUIDs completos ni cadenas hexadecimales de 32 caracteres (H-03).
/// </summary>
public static class FormateadorReferenciaCorreo
{
    public const string PrefijoBeca = "BEC";
    public const string PrefijoReporte = "REP";
    public const string PrefijoEvaluacion = "EVA";
    public const string PrefijoPeriodo = "PER";
    public const string PrefijoConsulta = "CON";

    public static string Formatear(string prefijo, Guid identificador)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(prefijo);

        var sufijo = identificador.ToString("N")[^8..].ToUpperInvariant();
        return $"{prefijo.Trim().ToUpperInvariant()}-{sufijo}";
    }
}
