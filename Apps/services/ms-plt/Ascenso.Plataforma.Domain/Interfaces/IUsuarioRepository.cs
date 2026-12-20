using Ascenso.Plataforma.Domain.Identidad.Agregados;
using Ascenso.Plataforma.Domain.Identidad.Enums;

namespace Ascenso.Plataforma.Domain.Interfaces;

/// <summary>
/// Puerto de persistencia para el agregado <see cref="Usuario"/> y sus asignaciones de rol/alcance.
/// </summary>
public interface IUsuarioRepository
{
    Task<(IReadOnlyList<Usuario> Elementos, int TotalRegistros)> ListarInternosAsync(
        EstadoUsuario? estado = null,
        string? codigoRol = null,
        Guid? programaId = null,
        int pagina = 1,
        int tamanoPagina = 20,
        CancellationToken ct = default);

    Task<Usuario?> ObtenerPorIdAsync(Guid usuarioId, CancellationToken ct = default);

    Task<Usuario?> ObtenerPorEmailNormalizadoAsync(string emailNormalizado, CancellationToken ct = default);

    Task<bool> ExisteConEmailNormalizadoAsync(
        string emailNormalizado,
        Guid? excluirUsuarioId = null,
        CancellationToken ct = default);

    Task<int> ContarActivosConRolAsync(
        string codigoRol,
        Guid? excluirUsuarioId = null,
        CancellationToken ct = default);

    Task AgregarAsync(Usuario usuario, CancellationToken ct = default);
}
