namespace Ascenso.Programas.Domain.Excepciones;

public sealed class CifradoInstitucionalNoDisponibleException()
    : DomainException("CIFRADO_INSTITUCIONAL_NO_DISPONIBLE", 503,
        "No se puede proteger la cuenta institucional en este momento.");
