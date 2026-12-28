using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

namespace Ascenso.Auditoria.Api.Seguridad;

/// <summary>
/// Autenticación JWT de Keycloak (realm <c>ascenso</c>) y políticas PBAC de MS-AUD,
/// con el mismo esquema que MS-PRG.
/// </summary>
public static class ConfiguracionSeguridad
{
    public static IServiceCollection AgregarSeguridadAuditoria(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var authority = configuration["Keycloak:Authority"];
        var audience = configuration["Keycloak:Audience"];

        // En Docker la API descarga las claves por el nombre interno del contenedor, pero
        // Keycloak firma los tokens con la URL pública: Keycloak:Issuer permite indicarla.
        var issuer = configuration["Keycloak:Issuer"];

        if (string.IsNullOrWhiteSpace(authority))
        {
            services
                .AddAuthentication(AutenticacionNoConfiguradaHandler.Esquema)
                .AddScheme<AuthenticationSchemeOptions, AutenticacionNoConfiguradaHandler>(
                    AutenticacionNoConfiguradaHandler.Esquema,
                    _ => { });
        }
        else
        {
            services
                .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options =>
                {
                    options.Authority = authority.Trim();
                    options.Audience = string.IsNullOrWhiteSpace(audience) ? null : audience.Trim();
                    options.RequireHttpsMetadata = configuration.GetValue("Keycloak:RequireHttpsMetadata", true);
                    options.MapInboundClaims = false;
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidIssuer = string.IsNullOrWhiteSpace(issuer) ? authority.Trim() : issuer.Trim(),
                        ValidateAudience = !string.IsNullOrWhiteSpace(audience),
                        ValidAudience = string.IsNullOrWhiteSpace(audience) ? null : audience.Trim(),
                        ValidateIssuerSigningKey = true,
                        ValidateLifetime = true,
                        ClockSkew = TimeSpan.FromSeconds(30),
                        RoleClaimType = "roles",
                        NameClaimType = "preferred_username"
                    };
                    options.Events = new JwtBearerEvents
                    {
                        OnMessageReceived = context =>
                        {
                            var accessToken = context.Request.Query["access_token"];
                            var ruta = context.HttpContext.Request.Path;

                            if (!string.IsNullOrEmpty(accessToken)
                                && ruta.StartsWithSegments("/hubs", StringComparison.OrdinalIgnoreCase))
                            {
                                context.Token = accessToken;
                            }

                            return Task.CompletedTask;
                        },
                    };
                });
        }

        services.AddSingleton<IAuthorizationHandler, Requiere2FAHandler>();
        services.AddSingleton<IAuthorizationMiddlewareResultHandler, AutorizacionResultadoHandler>();

        services.AddAuthorizationBuilder()
            .AddPolicy(PermisosReportes.Financiero, politica => politica
                .RequireAuthenticatedUser()
                .RequireClaim(PermisosAuditoria.ClaimPermisos, "programas:leer")
                .RequireClaim("roles", "DIRECCION", "ADMIN_FINANCIERO", "COORDINADOR_PROGRAMA")
                .RequireAssertion(ctx => Guid.TryParse(ctx.User.FindFirst("sub")?.Value, out var id) && id != Guid.Empty)
                .AddRequirements(new Requiere2FARequirement()))
            .AddPolicy(PermisosAuditoria.Leer, politica => politica
                .RequireAuthenticatedUser()
                .RequireClaim(PermisosAuditoria.ClaimPermisos, PermisosAuditoria.Leer))
            .AddPolicy(PoliticasHistorial.LeerPropio, politica => politica
                .RequireAuthenticatedUser()
                .RequireClaim(PermisosAuditoria.ClaimPermisos, PoliticasHistorial.LeerPropio)
                .RequireClaim(PoliticasHistorial.ClaimPostulante))
            .AddPolicy(PoliticasHistorial.Leer, politica => politica
                .RequireAuthenticatedUser()
                .RequireClaim(PermisosAuditoria.ClaimPermisos, PoliticasHistorial.Leer))
            .AddPolicy(PermisosReportes.LeerInstitucional, politica => politica
                .RequireAuthenticatedUser()
                .RequireClaim(PermisosAuditoria.ClaimPermisos, PermisosReportes.LeerInstitucional))
            .AddPolicy(PermisosReportes.LeerImpactoDonante, politica => politica
                .RequireAuthenticatedUser()
                .RequireClaim(PermisosAuditoria.ClaimPermisos, PermisosReportes.LeerImpactoDonante))
            .AddPolicy(PermisosReportes.ExportarImpactoDonante, politica => politica
                .RequireAuthenticatedUser()
                .RequireClaim(PermisosAuditoria.ClaimPermisos, PermisosReportes.ExportarImpactoDonante)
                .RequireClaim(PoliticasHistorial.ClaimUsuario))
            .AddPolicy(PermisosAuditoriaExterna.Exportar, politica => politica
                .RequireAuthenticatedUser()
                .RequireClaim(PermisosAuditoria.ClaimPermisos, PermisosAuditoriaExterna.Exportar)
                .RequireClaim(PoliticasHistorial.ClaimUsuario)
                .AddRequirements(new Requiere2FARequirement()))
            .AddPolicy(PermisosReportes.GestionarConsentimientoPropio, politica => politica
                .RequireAuthenticatedUser()
                .RequireClaim(PermisosAuditoria.ClaimPermisos, PermisosReportes.GestionarConsentimientoPropio)
                .RequireClaim(PoliticasHistorial.ClaimPostulante)
                .RequireClaim(PoliticasHistorial.ClaimUsuario))
            .AddPolicy(PoliticasIndicadoresDireccion.PoliticaIndicadoresDireccion, politica => politica
                .RequireAuthenticatedUser()
                .RequireClaim(PermisosAuditoria.ClaimPermisos, PermisosReportes.LeerInstitucional)
                .AddRequirements(new Requiere2FARequirement()));

        return services;
    }
}
