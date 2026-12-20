namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Base para las violaciones de reglas de negocio del dominio de plataforma e identidad.
/// </summary>
public class ExcepcionReglaNegocio : DomainException
{
    public ExcepcionReglaNegocio(string codigo, string mensaje, int estadoHttp = 422)
        : base(codigo, estadoHttp, mensaje)
    {
    }
}
