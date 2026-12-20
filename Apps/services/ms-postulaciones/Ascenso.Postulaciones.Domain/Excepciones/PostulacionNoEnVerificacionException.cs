namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando se intenta ejecutar una acción de revisión o subsanación documental
/// sobre una postulación que no se encuentra en estado EN_VERIFICACION.
/// </summary>
public sealed class PostulacionNoEnVerificacionException : DomainException
{
    public const string CodigoError = "POSTULACION_NO_EN_VERIFICACION";

    public PostulacionNoEnVerificacionException(string? mensaje = null)
        : base(
            CodigoError,
            409,
            string.IsNullOrWhiteSpace(mensaje)
                ? "La postulación debe encontrarse en estado EN_VERIFICACION para realizar esta operación."
                : mensaje)
    {
    }
}
