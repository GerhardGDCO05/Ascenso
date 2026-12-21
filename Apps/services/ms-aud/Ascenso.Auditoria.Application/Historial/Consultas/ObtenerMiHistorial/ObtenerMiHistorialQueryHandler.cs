using Ascenso.Auditoria.Application.Comun;
using Ascenso.Auditoria.Application.Historial.Puertos;

namespace Ascenso.Auditoria.Application.Historial.Consultas.ObtenerMiHistorial;

/// <summary>
/// Devuelve el historial propio del becario, del hecho más reciente al más antiguo.
/// </summary>
public sealed class ObtenerMiHistorialQueryHandler
{
    private readonly IHistorialBecarioLectura _lectura;

    public ObtenerMiHistorialQueryHandler(IHistorialBecarioLectura lectura)
    {
        _lectura = lectura ?? throw new ArgumentNullException(nameof(lectura));
    }

    public Task<PaginaResultado<HechoHistorialDto>> HandleAsync(
        ObtenerMiHistorialQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.PostulanteEstudianteId == Guid.Empty)
        {
            throw new ConsultaInvalidaException("El usuario en sesión no tiene un postulante asociado.");
        }

        ValidacionPaginacion.Validar(query.Pagina, query.TamanoPagina);

        return _lectura.ObtenerPorPostulanteAsync(
            query.PostulanteEstudianteId,
            periodoAcademicoId: null,
            query.Pagina,
            query.TamanoPagina,
            cancellationToken);
    }
}
