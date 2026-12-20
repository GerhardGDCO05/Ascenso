namespace Ascenso.Plataforma.Application.Mensajeria.Comandos.ResponderConsultaEquipo;

public sealed record ResponderConsultaEquipoCommand(
    Guid ConsultaId,
    string Contenido,
    int? VersionEsperada = null);
