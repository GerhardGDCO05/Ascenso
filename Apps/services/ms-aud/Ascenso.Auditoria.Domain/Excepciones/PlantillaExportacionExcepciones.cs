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
