using Ascenso.Plataforma.Application.Identidad.DTOs;
using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Application.Identidad.Consultas.ListarUsuariosInternos;

public sealed class ListarUsuariosInternosQueryHandler
{
    public const int TamanoPaginaMaximo = 100;

    private readonly IUsuarioRepository _usuarioRepository;

    public ListarUsuariosInternosQueryHandler(IUsuarioRepository usuarioRepository)
    {
        ArgumentNullException.ThrowIfNull(usuarioRepository);
        _usuarioRepository = usuarioRepository;
    }

    public async Task<ListaPaginadaDto<UsuarioInternoResumenDto>> EjecutarAsync(
        ListarUsuariosInternosQuery query,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var paginaNormalizada = Math.Max(1, query.Pagina);
        var tamanoNormalizado = Math.Clamp(query.TamanoPagina, 1, TamanoPaginaMaximo);

        var (elementos, totalRegistros) = await _usuarioRepository.ListarInternosAsync(
            query.Estado,
            query.CodigoRol,
            query.ProgramaId,
            paginaNormalizada,
            tamanoNormalizado,
            ct);

        var resumenes = elementos
            .Select(UsuarioInternoMapeador.MapearResumen)
            .ToArray();

        var totalPaginas = totalRegistros == 0
            ? 0
            : (int)Math.Ceiling(totalRegistros / (double)tamanoNormalizado);

        return new ListaPaginadaDto<UsuarioInternoResumenDto>(
            resumenes,
            paginaNormalizada,
            tamanoNormalizado,
            totalRegistros,
            totalPaginas);
    }
}
