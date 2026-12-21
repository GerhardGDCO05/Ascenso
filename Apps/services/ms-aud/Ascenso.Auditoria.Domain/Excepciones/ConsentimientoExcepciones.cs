namespace Ascenso.Auditoria.Domain.Excepciones;

/// <summary>
/// El consentimiento no trae los datos obligatorios (RF-33).
/// </summary>
public sealed class ConsentimientoInvalidoException : DomainException
{
    public const string CodigoError = "CONSENTIMIENTO_INVALIDO";

    public ConsentimientoInvalidoException(string campo, string motivo)
        : base(CodigoError, 400, $"El consentimiento es inválido: {campo} {motivo}.")
    {
        Campo = campo;
    }

    public string Campo { get; }
}

/// <summary>
/// La beca o el consentimiento no pertenecen al becario en sesión (RF-33).
/// </summary>
public sealed class ConsentimientoAjenoException : DomainException
{
    public const string CodigoError = "CONSENTIMIENTO_AJENO";

    public ConsentimientoAjenoException()
        : base(CodigoError, 403, "Solo el becario titular de la beca puede gestionar este consentimiento.")
    {
    }
}

/// <summary>
/// El consentimiento solicitado no existe (RF-33).
/// </summary>
public sealed class ConsentimientoNoEncontradoException : DomainException
{
    public const string CodigoError = "CONSENTIMIENTO_NO_ENCONTRADO";

    public ConsentimientoNoEncontradoException(Guid consentimientoId)
        : base(CodigoError, 404, $"No existe el consentimiento {consentimientoId}.")
    {
    }
}

/// <summary>
/// Ya hay un consentimiento vigente para la misma beca y el mismo donante (RF-33).
/// </summary>
public sealed class ConsentimientoDuplicadoException : DomainException
{
    public const string CodigoError = "CONSENTIMIENTO_DUPLICADO";

    public ConsentimientoDuplicadoException()
        : base(CodigoError, 409, "Ya existe un consentimiento vigente para esta beca y este donante.")
    {
    }
}

/// <summary>
/// El consentimiento ya fue revocado y no puede revocarse de nuevo (RF-33).
/// </summary>
public sealed class ConsentimientoYaRevocadoException : DomainException
{
    public const string CodigoError = "CONSENTIMIENTO_YA_REVOCADO";

    public ConsentimientoYaRevocadoException(Guid consentimientoId)
        : base(CodigoError, 409, $"El consentimiento {consentimientoId} ya fue revocado.")
    {
    }
}
