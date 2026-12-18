namespace Ascenso.Plataforma.Application.Mensajeria.Consultas.ListarMisConsultas;

public sealed record ListarMisConsultasQuery(
    string? Estado = null,
    string? TipoReferencia = null,
    int Pagina = 1,
    int TamanoPagina = 10);
