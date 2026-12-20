using Ascenso.Postulaciones.Api.Middlewares;
using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Application;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddOpenApi();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Ascenso Postulaciones API",
        Version = "v1",
        Description = "API de postulaciones de ascenso. Endpoints protegidos con JWT de Keycloak."
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Pega el access token de Keycloak sin la palabra Bearer."
    });

    options.AddSecurityRequirement(_ => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer")] = []
    });
});
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ManejadorExcepcionesDominio>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IUsuarioActual, UsuarioActualJwt>();
builder.Services.AddScoped<IRolesUsuarioActual, RolesUsuarioActualJwt>();

var keycloakAuthority = builder.Configuration["Keycloak:Authority"];
var keycloakAudience = builder.Configuration["Keycloak:Audience"];
var requireHttpsMetadata = builder.Configuration.GetValue<bool?>("Keycloak:RequireHttpsMetadata")
    ?? !builder.Environment.IsDevelopment();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.RequireHttpsMetadata = requireHttpsMetadata;

        if (!string.IsNullOrWhiteSpace(keycloakAuthority))
        {
            options.Authority = keycloakAuthority;
        }

        if (!string.IsNullOrWhiteSpace(keycloakAudience))
        {
            options.Audience = keycloakAudience;
        }

        options.TokenValidationParameters = new TokenValidationParameters
        {
            NameClaimType = "sub",
            RoleClaimType = "roles",
            ValidateIssuer = !string.IsNullOrWhiteSpace(keycloakAuthority),
            ValidateAudience = !string.IsNullOrWhiteSpace(keycloakAudience)
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(
        PoliticasAutorizacionRubricas.CoordinadorPrograma,
        policy => policy.RequireRole(PoliticasAutorizacionRubricas.RolCoordinadorPrograma));

    options.AddPolicy(
        PoliticasAutorizacionRubricas.LecturaRubrica,
        policy => policy.RequireRole(
            PoliticasAutorizacionRubricas.RolCoordinadorPrograma,
            PoliticasAutorizacionRubricas.RolMiembroComite));

    options.AddPolicy(
        PoliticasAutorizacionComites.GestionComitesEvaluadores,
        policy => policy.RequireRole(PoliticasAutorizacionComites.RolCoordinadorPrograma));

    options.AddPolicy(
        PoliticasAutorizacionAsignaciones.GestionAsignacionesEvaluacion,
        policy => policy.RequireRole(PoliticasAutorizacionAsignaciones.RolCoordinadorPrograma));

    options.AddPolicy(
        PoliticasAutorizacionAsignaciones.AutorizacionExcepcionEvaluadorUnico,
        policy => policy.RequireRole(
            PoliticasAutorizacionAsignaciones.RolCoordinadorPrograma,
            PoliticasAutorizacionAsignaciones.RolDireccion));

    options.AddPolicy(
        PoliticasAutorizacionAsignaciones.ConsultaMisAsignaciones,
        policy => policy.RequireRole(PoliticasAutorizacionAsignaciones.RolMiembroComite));

    options.AddPolicy(
        PoliticasAutorizacionEvaluaciones.GestionMisEvaluaciones,
        policy => policy.RequireRole(PoliticasAutorizacionEvaluaciones.RolMiembroComite));

    options.AddPolicy(
        PoliticasAutorizacionEvaluaciones.SupervisionEvaluaciones,
        policy => policy.RequireRole(PoliticasAutorizacionEvaluaciones.RolCoordinadorPrograma));

    options.AddPolicy(
        PoliticasAutorizacionConsolidacion.ConsultaConsolidacion,
        policy => policy.RequireRole(
            PoliticasAutorizacionConsolidacion.RolCoordinadorPrograma,
            PoliticasAutorizacionConsolidacion.RolDireccion));

    options.AddPolicy(
        PoliticasAutorizacionConsolidacion.GestionConsolidacion,
        policy => policy.RequireRole(PoliticasAutorizacionConsolidacion.RolCoordinadorPrograma));

    options.AddPolicy(
        PoliticasAutorizacionConsolidacion.ResolucionCasosLimiteRanking,
        policy => policy.RequireRole(
            PoliticasAutorizacionConsolidacion.RolCoordinadorPrograma,
            PoliticasAutorizacionConsolidacion.RolDireccion,
            PoliticasAutorizacionConsolidacion.RolMiembroComite));

    options.AddPolicy(
        PoliticasAutorizacionConsolidacion.ConsultaAdjudicabilidadInterna,
        policy => policy.RequireAssertion(context =>
            context.User.IsInRole(PoliticasAutorizacionConsolidacion.RolCoordinadorPrograma)
            || context.User.IsInRole(PoliticasAutorizacionConsolidacion.RolDireccion)
            || context.User.Claims.Any(claim =>
                (string.Equals(claim.Type, "scope", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(claim.Type, "scp", StringComparison.OrdinalIgnoreCase))
                && claim.Value
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Contains(PoliticasAutorizacionConsolidacion.ScopeLecturaInterna, StringComparer.Ordinal))
            || context.User.Claims.Any(claim =>
                string.Equals(claim.Type, "permissions", StringComparison.OrdinalIgnoreCase)
                && string.Equals(claim.Value, PoliticasAutorizacionConsolidacion.PermisoLecturaInterna, StringComparison.Ordinal))));

    options.AddPolicy(
        PoliticasAutorizacionListaEspera.ConsultaListaEspera,
        policy => policy.RequireRole(
            PoliticasAutorizacionListaEspera.RolCoordinadorPrograma,
            PoliticasAutorizacionListaEspera.RolDireccion));

    options.AddPolicy(
        PoliticasAutorizacionListaEspera.GestionListaEspera,
        policy => policy.RequireRole(PoliticasAutorizacionListaEspera.RolCoordinadorPrograma));

    options.AddPolicy(
        PoliticasAutorizacionListaEspera.RegistroVacanteListaEsperaInterna,
        policy => policy.RequireAssertion(context =>
            context.User.IsInRole(PoliticasAutorizacionListaEspera.RolCoordinadorPrograma)
            || context.User.Claims.Any(claim =>
                (string.Equals(claim.Type, "scope", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(claim.Type, "scp", StringComparison.OrdinalIgnoreCase))
                && claim.Value
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Contains(PoliticasAutorizacionListaEspera.ScopeEscrituraInterna, StringComparer.Ordinal))
            || context.User.Claims.Any(claim =>
                string.Equals(claim.Type, "permissions", StringComparison.OrdinalIgnoreCase)
                && string.Equals(claim.Value, PoliticasAutorizacionListaEspera.PermisoEscrituraInterna, StringComparison.Ordinal))));

    options.AddPolicy(
        PoliticasAutorizacionConflictosInteres.RegistroConflictoInteres,
        policy => policy.RequireRole(
            PoliticasAutorizacionConflictosInteres.RolMiembroComite,
            PoliticasAutorizacionConflictosInteres.RolCoordinadorPrograma));

    options.AddPolicy(
        PoliticasAutorizacionConflictosInteres.ConsultaConflictosInteresPostulacion,
        policy => policy.RequireRole(
            PoliticasAutorizacionConflictosInteres.RolMiembroComite,
            PoliticasAutorizacionConflictosInteres.RolCoordinadorPrograma,
            PoliticasAutorizacionConflictosInteres.RolDireccion));

    options.AddPolicy(
        PoliticasAutorizacionConflictosInteres.ListadoAlertasConflictosInteres,
        policy => policy.RequireRole(
            PoliticasAutorizacionConflictosInteres.RolCoordinadorPrograma,
            PoliticasAutorizacionConflictosInteres.RolDireccion));

    options.AddPolicy(
        PoliticasAutorizacionConflictosInteres.GestionDelegacionConflictoInteres,
        policy => policy.RequireRole(
            PoliticasAutorizacionConflictosInteres.RolCoordinadorPrograma,
            PoliticasAutorizacionConflictosInteres.RolDireccion));

    options.AddPolicy(
        PoliticasAutorizacionElegibilidad.AnulacionElegibilidad,
        policy => policy.RequireRole(
            PoliticasAutorizacionElegibilidad.RolCoordinadorPrograma,
            PoliticasAutorizacionElegibilidad.RolDireccion));

    options.AddPolicy(
        PoliticasAutorizacionDocumentosPostulacion.RevisionDocumentos,
        policy => policy.RequerirPermiso(PoliticasAutorizacionDocumentosPostulacion.PermisoRevisarDocumentos));
});
builder.Services.AddSingleton(OpcionesSeguridadElegibilidad.Leer(builder.Configuration));
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, ManejadorResultadoAutorizacionRubricas>();

builder.Services.AgregarAplicacionPostulaciones();

var cadenaConexionPostulaciones = builder.Configuration.GetConnectionString("Postulaciones");
if (!string.IsNullOrWhiteSpace(cadenaConexionPostulaciones))
{
    builder.Services.AgregarInfraestructuraPostulaciones(
        cadenaConexionPostulaciones,
        builder.Configuration);
}

var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? [];

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Ascenso Postulaciones API v1");
        options.RoutePrefix = "swagger";
    });
    app.MapOpenApi();
}

app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

public partial class Program
{
}
