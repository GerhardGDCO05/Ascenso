namespace Ascenso.Postulaciones.Application.Postulaciones.Consultas.VerificarTitularidadPostulacion;

public sealed record TitularidadPostulacionDto(
    bool Existe,
    bool EsTitular,
    Guid ProgramaId);
