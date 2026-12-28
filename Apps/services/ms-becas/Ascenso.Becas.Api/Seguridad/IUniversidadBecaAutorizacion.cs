using System.Security.Claims;
using Ascenso.Becas.Application.SeguimientoAcademico.Puertos;

namespace Ascenso.Becas.Api.Seguridad;

public interface IUniversidadBecaAutorizacion
{
    Task<bool> PuedeEntregarAsync(ClaimsPrincipal usuario, Guid programaId,
        Guid universidadId, CancellationToken cancellationToken = default);
}

public sealed class UniversidadBecaAutorizacion(IVinculoProgramaUniversidad vinculo)
    : IUniversidadBecaAutorizacion
{
    public Task<bool> PuedeEntregarAsync(ClaimsPrincipal usuario, Guid programaId,
        Guid universidadId, CancellationToken cancellationToken = default)
    {
        if (!usuario.IsInRole(PoliticasSeguridad.RolEnlaceUniversidad)
            || universidadId == Guid.Empty
            || IdentificadorUnico(usuario, "universidad_id") != universidadId
            || IdentificadorUnico(usuario, "sub") is not Guid usuarioId)
            return Task.FromResult(false);

        return vinculo.VerificarAsync(programaId, universidadId, usuarioId, cancellationToken);
    }

    private static Guid? IdentificadorUnico(ClaimsPrincipal usuario, string tipo)
        => usuario.FindAll(tipo).ToArray() is [var claim]
            && Guid.TryParse(claim.Value, out var id) && id != Guid.Empty ? id : null;
}
