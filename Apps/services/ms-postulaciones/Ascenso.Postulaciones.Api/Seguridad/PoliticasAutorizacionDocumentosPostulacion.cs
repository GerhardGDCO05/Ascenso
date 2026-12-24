using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

namespace Ascenso.Postulaciones.Api.Seguridad;

/// <summary>
/// Políticas PBAC puras para operaciones documentales de postulaciones (HU 3.4 / HU 37.1),
/// basadas en el permiso atómico <c>postulaciones:revisar_documentos</c> del claim <c>permissions</c>.
/// </summary>
public static class PoliticasAutorizacionDocumentosPostulacion
{
    public const string ClaimPermissions = EvaluadorPermisosPbac.ClaimPermissions;
    public const string LecturaEquipo = "LecturaPostulacionesEquipo";
    public const string RevisionDocumentos = "RevisionDocumentosPostulacion";
    public const string PermisoLeerTodas = "postulaciones:leer_todas";
    public const string PermisoRevisarDocumentos = "postulaciones:revisar_documentos";

    public static AuthorizationPolicyBuilder RequerirPermiso(
        this AuthorizationPolicyBuilder builder,
        string permisoRequerido)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(permisoRequerido);

        return builder
            .RequireAuthenticatedUser()
            .RequireAssertion(contexto => TienePermiso(contexto.User, permisoRequerido));
    }

    public static bool TienePermiso(ClaimsPrincipal usuario, string permisoRequerido)
        => EvaluadorPermisosPbac.TienePermiso(usuario, permisoRequerido);
}
