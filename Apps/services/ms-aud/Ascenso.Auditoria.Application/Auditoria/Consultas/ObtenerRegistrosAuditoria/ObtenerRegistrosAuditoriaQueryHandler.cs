using Ascenso.Auditoria.Application.Auditoria.Puertos;
using Ascenso.Auditoria.Application.Comun;

namespace Ascenso.Auditoria.Application.Auditoria.Consultas.ObtenerRegistrosAuditoria;

/// <summary>
/// Valida los filtros y la paginación de la búsqueda y delega en el puerto de lectura.
/// </summary>
public sealed class ObtenerRegistrosAuditoriaQueryHandler
{
    public const int TamanoPaginaMaximo = 100;

    private readonly IRegistroAuditoriaLectura _lectura;

    public ObtenerRegistrosAuditoriaQueryHandler(IRegistroAuditoriaLectura lectura)
    {
        _lectura = lectura ?? throw new ArgumentNullException(nameof(lectura));
    }

    public Task<PaginaResultado<RegistroAuditoriaDto>> HandleAsync(
        ObtenerRegistrosAuditoriaQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.Pagina < 1)
        {
            throw new ConsultaInvalidaException("La página debe ser mayor o igual a 1.");
        }

        if (query.TamanoPagina is < 1 or > TamanoPaginaMaximo)
        {
            throw new ConsultaInvalidaException($"El tamaño de página debe estar entre 1 y {TamanoPaginaMaximo}.");
        }

        if (query.Desde is not null && query.Hasta is not null && query.Desde > query.Hasta)
        {
            throw new ConsultaInvalidaException("La fecha 'desde' no puede ser posterior a la fecha 'hasta'.");
        }

        var filtro = new FiltroRegistrosAuditoria(
            query.Desde?.ToUniversalTime(),
            query.Hasta?.ToUniversalTime(),
            query.PostulanteEstudianteId,
            query.BecaId,
            query.ProgramaBecaId,
            query.UsuarioAutorId);

        return _lectura.BuscarAsync(filtro, query.Pagina, query.TamanoPagina, cancellationToken);
    }
}
