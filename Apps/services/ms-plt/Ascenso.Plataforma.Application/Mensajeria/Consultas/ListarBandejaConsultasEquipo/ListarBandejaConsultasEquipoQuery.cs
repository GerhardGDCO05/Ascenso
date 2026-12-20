namespace Ascenso.Plataforma.Application.Mensajeria.Consultas.ListarBandejaConsultasEquipo;

public sealed record ListarBandejaConsultasEquipoQuery(
    string? Estado = null,
    string? TipoReferencia = null,
    Guid? ProgramaId = null,
    int Pagina = 1,
    int TamanoPagina = 10);
