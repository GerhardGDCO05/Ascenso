namespace Ascenso.Auditoria.Application.Comun;

/// <summary>
/// Reglas comunes de paginación de las consultas de MS-AUD.
/// </summary>
public static class ValidacionPaginacion
{
    public const int TamanoPaginaMaximo = 100;

    public static void Validar(int pagina, int tamanoPagina)
    {
        if (pagina < 1)
        {
            throw new ConsultaInvalidaException("La página debe ser mayor o igual a 1.");
        }

        if (tamanoPagina is < 1 or > TamanoPaginaMaximo)
        {
            throw new ConsultaInvalidaException($"El tamaño de página debe estar entre 1 y {TamanoPaginaMaximo}.");
        }
    }
}
