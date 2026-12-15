namespace Ascenso.Postulaciones.Application.Postulaciones.Comandos.RetirarPostulacion;

public sealed record class RetirarPostulacionCommand(
    Guid PostulacionId,
    int? VersionEsperada = null,
    string? Motivo = null);
