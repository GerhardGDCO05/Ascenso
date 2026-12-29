using System.Security.Claims;
using Ascenso.Plataforma.Application.Interfaces;

namespace Ascenso.Plataforma.Api.Seguridad;

/// <summary>
/// Adaptador que resuelve la identidad del usuario autenticado desde el JWT de Keycloak.
/// </summary>
public sealed class UsuarioActualJwt : IUsuarioActual
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public UsuarioActualJwt(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor ?? throw new ArgumentNullException(nameof(httpContextAccessor));
    }

    public bool EstaAutenticado
        => (ObtenerPrincipal()?.Identity?.IsAuthenticated ?? false)
            && UsuarioId != Guid.Empty;

    public Guid UsuarioId
    {
        get
        {
            var usuario = ObtenerPrincipal();
            if (usuario?.Identity?.IsAuthenticated != true)
            {
                return Guid.Empty;
            }

            var sub = usuario.FindFirst("sub")?.Value
                ?? usuario.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            return Guid.TryParse(sub, out var usuarioId) && usuarioId != Guid.Empty
                ? usuarioId
                : Guid.Empty;
        }
    }

    public string? SujetoIdentidad
    {
        get
        {
            var usuario = ObtenerPrincipal();
            if (usuario?.Identity?.IsAuthenticated != true)
            {
                return null;
            }

            var sub = usuario.FindFirst("sub")?.Value
                ?? usuario.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            return string.IsNullOrWhiteSpace(sub) ? null : sub.Trim();
        }
    }

    public IReadOnlyCollection<string> Roles
    {
        get
        {
            var usuario = ObtenerPrincipal();
            if (usuario?.Identity?.IsAuthenticated != true)
            {
                return [];
            }

            return usuario.FindAll("roles")
                .Concat(usuario.FindAll(ClaimTypes.Role))
                .SelectMany(claim => VerificadorSegundoFactorJwt.ExtraerValores(claim.Value))
                .Select(valor => valor.Trim().ToUpperInvariant())
                .Where(valor => !string.IsNullOrWhiteSpace(valor))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
        }
    }

    public IReadOnlyCollection<string> Permisos
    {
        get
        {
            var usuario = ObtenerPrincipal();
            if (usuario?.Identity?.IsAuthenticated != true)
            {
                return [];
            }

            return usuario.FindAll(PoliticasPermisosPlataforma.ClaimPermissions)
                .SelectMany(claim => VerificadorSegundoFactorJwt.ExtraerValores(claim.Value))
                .Select(valor => valor.Trim().ToLowerInvariant())
                .Where(valor => !string.IsNullOrWhiteSpace(valor))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
        }
    }

    public IReadOnlyCollection<Guid> ProgramaIds
    {
        get
        {
            var usuario = ObtenerPrincipal();
            if (usuario?.Identity?.IsAuthenticated != true)
            {
                return [];
            }

            var resultado = new List<Guid>();
            var vistos = new HashSet<Guid>();

            foreach (var claim in usuario.FindAll("programa_ids"))
            {
                foreach (var valor in VerificadorSegundoFactorJwt.ExtraerValores(claim.Value))
                {
                    if (Guid.TryParse(valor, out var programaId) && programaId != Guid.Empty && vistos.Add(programaId))
                    {
                        resultado.Add(programaId);
                    }
                }
            }

            return resultado.ToArray();
        }
    }

    public Guid? PostulanteId
    {
        get
        {
            var usuario = ObtenerPrincipal();
            if (usuario?.Identity?.IsAuthenticated != true)
            {
                return null;
            }

            var valor = usuario.FindFirst("postulante_id")?.Value;
            return Guid.TryParse(valor, out var postulanteId) && postulanteId != Guid.Empty
                ? postulanteId
                : null;
        }
    }

    public string? NombreAuditoria => EstaAutenticado
        ? ObtenerPrincipal()?.FindFirst("name")?.Value ?? ObtenerPrincipal()?.FindFirst("preferred_username")?.Value
        : null;

    public string? CorreoElectronico
    {
        get
        {
            var usuario = ObtenerPrincipal();
            if (usuario?.Identity?.IsAuthenticated != true)
            {
                return null;
            }

            var correo = usuario.FindFirst("email")?.Value
                ?? usuario.FindFirst(ClaimTypes.Email)?.Value;

            return string.IsNullOrWhiteSpace(correo) ? null : correo.Trim();
        }
    }

    private ClaimsPrincipal? ObtenerPrincipal()
        => ContextoPrincipalSignalR.Actual ?? _httpContextAccessor.HttpContext?.User;
}
