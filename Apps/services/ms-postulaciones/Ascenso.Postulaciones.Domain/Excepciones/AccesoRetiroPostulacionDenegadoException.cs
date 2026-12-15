namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando un usuario autenticado distinto al postulante titular intenta
/// retirar una postulación (RF-05 / Tabla 3.1).
/// </summary>
public sealed class AccesoRetiroPostulacionDenegadoException : ExcepcionReglaNegocio
{
    public const string CodigoError = "ACCESO_RETIRO_POSTULACION_DENEGADO";

    public AccesoRetiroPostulacionDenegadoException(string? mensaje = null)
        : base(
            CodigoError,
            string.IsNullOrWhiteSpace(mensaje)
                ? "Solo el postulante titular puede retirar su postulación."
                : mensaje,
            403)
    {
    }
}
