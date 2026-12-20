namespace Ascenso.Plataforma.Domain.Calendario.Enums;

/// <summary>
/// Estado oficial del ciclo de vida de un periodo académico en MS-PLT (RN-PLT-04 / est_ndar_de_permisos_y_realm §6).
/// </summary>
public enum EstadoPeriodo
{
    Programado = 1,
    Vigente = 2,
    Finalizado = 3
}

/// <summary>
/// Conversión exacta entre <see cref="EstadoPeriodo"/> y sus códigos oficiales en MAYÚSCULAS.
/// </summary>
public static class EstadoPeriodoExtensions
{
    public const string CodigoProgramado = "PROGRAMADO";
    public const string CodigoVigente = "VIGENTE";
    public const string CodigoFinalizado = "FINALIZADO";

    public static string ACodigo(this EstadoPeriodo estado) => estado switch
    {
        EstadoPeriodo.Programado => CodigoProgramado,
        EstadoPeriodo.Vigente => CodigoVigente,
        EstadoPeriodo.Finalizado => CodigoFinalizado,
        _ => throw new ArgumentOutOfRangeException(nameof(estado), estado, "Estado de periodo académico no soportado.")
    };

    public static EstadoPeriodo DesdeCodigo(string codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
        {
            throw new ArgumentException("El estado del periodo académico es obligatorio.", nameof(codigo));
        }

        return codigo.Trim().ToUpperInvariant() switch
        {
            CodigoProgramado => EstadoPeriodo.Programado,
            CodigoVigente => EstadoPeriodo.Vigente,
            CodigoFinalizado => EstadoPeriodo.Finalizado,
            _ => throw new ArgumentException(
                $"El estado de periodo académico '{codigo}' no es válido. Valores permitidos: PROGRAMADO, VIGENTE, FINALIZADO.",
                nameof(codigo))
        };
    }

    public static bool IntentarDesdeCodigo(string? codigo, out EstadoPeriodo estado)
    {
        if (string.IsNullOrWhiteSpace(codigo))
        {
            estado = default;
            return false;
        }

        switch (codigo.Trim().ToUpperInvariant())
        {
            case CodigoProgramado:
                estado = EstadoPeriodo.Programado;
                return true;
            case CodigoVigente:
                estado = EstadoPeriodo.Vigente;
                return true;
            case CodigoFinalizado:
                estado = EstadoPeriodo.Finalizado;
                return true;
            default:
                estado = default;
                return false;
        }
    }
}
