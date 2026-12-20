using Ascenso.Postulaciones.Domain.Enums;

namespace Ascenso.Postulaciones.Domain.Interfaces.Contratos;

/// <summary>
/// Vista mínima de una beca activa del postulante devuelta por MS-BEC.
/// </summary>
public sealed record class BecaActivaInformacion(
    Guid BecaId,
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    string Estado,
    ModalidadCobertura ModalidadCobertura,
    bool PermiteAcumulacion);
