namespace Ascenso.Programas.Application.Convocatorias.Comandos.PublicarConvocatoria;

public sealed record PublicarConvocatoriaCommand(
    Guid ConvocatoriaId,
    Guid UsuarioModificacionId,
    int? VersionEsperada = null,
    bool EsAccesoGlobal = true,
    IReadOnlyCollection<Guid>? ProgramasAutorizados = null);
