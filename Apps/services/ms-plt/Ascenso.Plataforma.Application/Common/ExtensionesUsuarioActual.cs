using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Domain.Excepciones;

namespace Ascenso.Plataforma.Application.Common;

internal static class ExtensionesUsuarioActual
{
    public static Guid ObtenerUsuarioIdRequerido(this IUsuarioActual usuarioActual)
    {
        ArgumentNullException.ThrowIfNull(usuarioActual);

        if (!usuarioActual.EstaAutenticado || usuarioActual.UsuarioId == Guid.Empty)
        {
            throw new NoAutenticadoException();
        }

        return usuarioActual.UsuarioId;
    }
}
