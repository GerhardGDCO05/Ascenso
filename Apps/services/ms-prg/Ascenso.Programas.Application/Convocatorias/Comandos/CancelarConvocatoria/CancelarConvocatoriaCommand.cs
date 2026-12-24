namespace Ascenso.Programas.Application.Convocatorias.Comandos.CancelarConvocatoria;

public sealed record CancelarConvocatoriaCommand(
    Guid ConvocatoriaId,
    Guid UsuarioModificacionId,
    string? Motivo = null,
    int? VersionEsperada = null,
    bool EsAccesoGlobal = true,
    IReadOnlyCollection<Guid>? ProgramasAutorizados = null);
