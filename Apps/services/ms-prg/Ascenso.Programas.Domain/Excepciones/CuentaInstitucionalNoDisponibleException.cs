namespace Ascenso.Programas.Domain.Excepciones;

public sealed class CuentaInstitucionalNoDisponibleException()
    : DomainException("CUENTA_INSTITUCIONAL_NO_DISPONIBLE", 404,
        "No hay una cuenta institucional habilitada para la matrícula y el plan indicados.");
