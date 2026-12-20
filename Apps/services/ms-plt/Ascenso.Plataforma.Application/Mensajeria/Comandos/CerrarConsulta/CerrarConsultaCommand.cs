namespace Ascenso.Plataforma.Application.Mensajeria.Comandos.CerrarConsulta;

public sealed record CerrarConsultaCommand(
    Guid ConsultaId,
    int? VersionEsperada = null,
    string? NotaInterna = null);
