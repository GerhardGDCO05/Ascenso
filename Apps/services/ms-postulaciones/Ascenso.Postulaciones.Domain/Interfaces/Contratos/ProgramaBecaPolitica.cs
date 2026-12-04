using Ascenso.Postulaciones.Domain.Enums;

namespace Ascenso.Postulaciones.Domain.Interfaces.Contratos;

/// <summary>
/// Política de cobertura y acumulación de un programa de becas obtenida desde MS-PRG.
/// </summary>
public sealed record class ProgramaBecaPolitica(
    Guid Id,
    ModalidadCobertura ModalidadCobertura,
    bool PermiteAcumulacion);
