using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;

namespace Ascenso.Postulaciones.Domain.Postulaciones.ObjetosValor;

/// <summary>
/// Resultado individual inmutable de una regla evaluada dentro de <see cref="Entidades.VerificacionElegibilidad"/>.
/// </summary>
public sealed record class DetalleReglaEvaluada : ValueObject
{
    private DetalleReglaEvaluada()
    {
    }

    public DetalleReglaEvaluada(
        CodigoReglaElegibilidad codigo,
        bool cumple,
        bool esExcluyente,
        string valorEsperado,
        string valorObtenido,
        string mensaje)
    {
        if (string.IsNullOrWhiteSpace(valorEsperado))
        {
            throw new ArgumentException("El valor esperado es obligatorio.", nameof(valorEsperado));
        }

        if (string.IsNullOrWhiteSpace(valorObtenido))
        {
            throw new ArgumentException("El valor obtenido es obligatorio.", nameof(valorObtenido));
        }

        if (string.IsNullOrWhiteSpace(mensaje))
        {
            throw new ArgumentException("El mensaje de la regla es obligatorio.", nameof(mensaje));
        }

        Codigo = codigo;
        Cumple = cumple;
        EsExcluyente = esExcluyente;
        ValorEsperado = valorEsperado.Trim();
        ValorObtenido = valorObtenido.Trim();
        Mensaje = mensaje.Trim();
    }

    public CodigoReglaElegibilidad Codigo { get; private set; }

    public bool Cumple { get; private set; }

    public bool EsExcluyente { get; private set; }

    public string ValorEsperado { get; private set; } = string.Empty;

    public string ValorObtenido { get; private set; } = string.Empty;

    public string Mensaje { get; private set; } = string.Empty;
}
