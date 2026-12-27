using Ascenso.Becas.Domain.Enums;

namespace Ascenso.Becas.Application.Otorgamiento.Consultas;

/// <summary>
/// Convierte códigos de enumeración en formato MAYÚSCULAS_CON_GUION_BAJO a su valor tipado.
/// </summary>
internal static class ParserCodigoEnum
{
    public static bool TryParse<TEnum>(string? codigo, out TEnum valor)
        where TEnum : struct, Enum
    {
        if (!string.IsNullOrWhiteSpace(codigo))
        {
            var limpio = codigo.Trim();
            foreach (var candidato in Enum.GetValues<TEnum>())
            {
                if (string.Equals(candidato.ACodigo(), limpio, StringComparison.OrdinalIgnoreCase))
                {
                    valor = candidato;
                    return true;
                }
            }
        }

        valor = default;
        return false;
    }
}
