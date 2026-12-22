namespace Ascenso.Auditoria.Domain.Excepciones;

/// <summary>
/// Los parámetros de la plantilla de exportación no son válidos (HU-36A).
/// </summary>
public sealed class PlantillaExportacionInvalidaException : DomainException
{
    public const string CodigoError = "PLANTILLA_EXPORTACION_INVALIDA";

    public PlantillaExportacionInvalidaException(string campo, string motivo)
        : base(CodigoError, 400, $"La plantilla de exportación es inválida: {campo} {motivo}.")
    {
        Campo = campo;
    }

    public string Campo { get; }
}

/// <summary>
/// No existe la plantilla de exportación (HU-36A).
/// </summary>
public sealed class PlantillaExportacionNoEncontradaException : DomainException
{
    public const string CodigoError = "PLANTILLA_EXPORTACION_NO_ENCONTRADA";

    public PlantillaExportacionNoEncontradaException(Guid plantillaId)
        : base(CodigoError, 404, $"No existe la plantilla de exportación {plantillaId}.")
    {
    }
}

/// <summary>
/// La plantilla está desactivada y ya no puede modificarse ni usarse (HU-36A).
/// </summary>
public sealed class PlantillaExportacionInactivaException : DomainException
{
    public const string CodigoError = "PLANTILLA_EXPORTACION_INACTIVA";

    public PlantillaExportacionInactivaException(Guid plantillaId)
        : base(CodigoError, 409, $"La plantilla de exportación {plantillaId} está desactivada.")
    {
    }
}

/// <summary>
/// Ya existe otra plantilla activa con el mismo nombre (HU-36A).
/// </summary>
public sealed class PlantillaExportacionDuplicadaException : DomainException
{
    public const string CodigoError = "PLANTILLA_EXPORTACION_DUPLICADA";

    public PlantillaExportacionDuplicadaException(string nombre)
        : base(CodigoError, 409, $"Ya existe una plantilla activa llamada '{nombre}'.")
    {
    }
}

/// <summary>
/// Las sumas de los archivos del paquete no coinciden con el resumen; el paquete no se
/// entrega (HU-36B).
/// </summary>
public sealed class SumatoriaDesembolsosNoCuadraException : DomainException
{
    public const string CodigoError = "SUMATORIA_DESEMBOLSOS_NO_CUADRA";

    public SumatoriaDesembolsosNoCuadraException(string detalle)
        : base(CodigoError, 409, $"El paquete no se generó porque las sumas no cuadran: {detalle}.")
    {
    }
}

/// <summary>
/// La solicitud del paquete no acreditó el segundo factor (HU-36B).
/// </summary>
public sealed class SegundoFactorNoVerificadoException : DomainException
{
    public const string CodigoError = "SEGUNDO_FACTOR_REQUERIDO";

    public SegundoFactorNoVerificadoException()
        : base(CodigoError, 401, "La generación del paquete exige completar el segundo factor de autenticación.")
    {
    }
}

/// <summary>
/// No existe el paquete de auditoría con ese código de verificación (HU-36B).
/// </summary>
public sealed class PaqueteAuditoriaNoEncontradoException : DomainException
{
    public const string CodigoError = "PAQUETE_AUDITORIA_NO_ENCONTRADO";

    public PaqueteAuditoriaNoEncontradoException(Guid codigo)
        : base(CodigoError, 404, $"No existe el paquete de auditoría {codigo}.")
    {
    }
}
