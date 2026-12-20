namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando un usuario autenticado distinto al postulante titular y sin rol
/// administrativo autorizado intenta consultar el dictamen de elegibilidad (HU 4.2 / RNF).
/// </summary>
public sealed class AccesoVerificacionElegibilidadDenegadoException : ExcepcionReglaNegocio
{
    public const string CodigoError = "ACCESO_VERIFICACION_ELEGIBILIDAD_DENEGADO";

    public AccesoVerificacionElegibilidadDenegadoException(string? mensaje = null)
        : base(
            CodigoError,
            string.IsNullOrWhiteSpace(mensaje)
                ? "No tiene permisos para consultar el dictamen de verificación de elegibilidad de esta postulación."
                : mensaje,
            403)
    {
    }
}
