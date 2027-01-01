using Ascenso.Postulaciones.Api.Desarrollo;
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
builder.Services.AddScoped<IPermisosUsuarioActual, PermisosUsuarioActualJwt>();

var keycloakAuthority = builder.Configuration["Keycloak:Authority"];
var keycloakAudience = builder.Configuration["Keycloak:Audience"];
// En Docker la API descarga las claves por el nombre interno del contenedor, pero
// Keycloak firma los tokens con la URL pública: Keycloak:Issuer permite indicarla.
var keycloakIssuer = builder.Configuration["Keycloak:Issuer"];
var requireHttpsMetadata = builder.Configuration.GetValue<bool?>("Keycloak:RequireHttpsMetadata")
    ?? !builder.Environment.IsDevelopment();
var esEntornoDesarrolloOPruebas = builder.Environment.IsDevelopment()
    || builder.Environment.IsEnvironment("Testing");

if (!esEntornoDesarrolloOPruebas && string.IsNullOrWhiteSpace(keycloakAuthority))
{
    throw new InvalidOperationException(
        "Configuración JWT incompleta en MS-POS: 'Keycloak:Authority' es obligatorio fuera de Development/Testing.");
}

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.RequireHttpsMetadata = requireHttpsMetadata;

        var authorityNormalizada = string.IsNullOrWhiteSpace(keycloakAuthority)
            ? null
            : keycloakAuthority.Trim();
        var audienceNormalizada = string.IsNullOrWhiteSpace(keycloakAudience)
            ? null
            : keycloakAudience.Trim();
        var issuerNormalizado = string.IsNullOrWhiteSpace(keycloakIssuer)
            ? authorityNormalizada
            : keycloakIssuer.Trim();

        if (authorityNormalizada is not null)
        {
            options.Authority = authorityNormalizada;
        }

        if (audienceNormalizada is not null)
        {
            options.Audience = audienceNormalizada;
        }

        options.TokenValidationParameters = new TokenValidationParameters
        {
            NameClaimType = "sub",
            RoleClaimType = "roles",
            ValidateIssuer = issuerNormalizado is not null,
            ValidIssuer = issuerNormalizado,
            ValidateAudience = audienceNormalizada is not null
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(
        PoliticasAutorizacionRubricas.CoordinadorPrograma,
        policy => policy.RequerirPermiso(PoliticasAutorizacionRubricas.PermisoGestionarRubricas));

    options.AddPolicy(
        PoliticasAutorizacionRubricas.LecturaRubrica,
        policy => policy.RequerirAlgunoDePermisos(
            PoliticasAutorizacionRubricas.PermisoGestionarRubricas,
            PoliticasAutorizacionRubricas.PermisoCalificarEvaluaciones));

    options.AddPolicy(
        PoliticasAutorizacionComites.GestionComitesEvaluadores,
        policy => policy.RequerirPermiso(PoliticasAutorizacionComites.PermisoGestionarComites));

    options.AddPolicy(
        PoliticasAutorizacionAsignaciones.GestionAsignacionesEvaluacion,
        policy => policy.RequerirPermiso(PoliticasAutorizacionAsignaciones.PermisoGestionarComites));

    options.AddPolicy(
        PoliticasAutorizacionAsignaciones.AutorizacionExcepcionEvaluadorUnico,
        policy => policy.RequerirPermiso(PoliticasAutorizacionAsignaciones.PermisoAutorizarExcepcion));

    options.AddPolicy(
        PoliticasAutorizacionAsignaciones.ConsultaExcepcionEvaluadorUnico,
        policy => policy.RequerirAlgunoDePermisos(
            PoliticasAutorizacionAsignaciones.PermisoGestionarComites,
            PoliticasAutorizacionAsignaciones.PermisoAutorizarExcepcion));

    options.AddPolicy(
        PoliticasAutorizacionAsignaciones.ConsultaMisAsignaciones,
        policy => policy.RequerirPermiso(PoliticasAutorizacionAsignaciones.PermisoCalificarEvaluaciones));

    options.AddPolicy(
        PoliticasAutorizacionEvaluaciones.GestionMisEvaluaciones,
        policy => policy.RequerirPermiso(PoliticasAutorizacionEvaluaciones.PermisoCalificarEvaluaciones));

    options.AddPolicy(
        PoliticasAutorizacionEvaluaciones.SupervisionEvaluaciones,
        policy => policy.RequerirPermiso(PoliticasAutorizacionEvaluaciones.PermisoGestionarComites));

    options.AddPolicy(
        PoliticasAutorizacionConsolidacion.ConsultaConsolidacion,
        policy => policy.RequerirPermiso(PoliticasAutorizacionConsolidacion.PermisoLeerResultados));

    options.AddPolicy(
        PoliticasAutorizacionConsolidacion.GestionConsolidacion,
        policy => policy.RequerirPermiso(PoliticasAutorizacionConsolidacion.PermisoConsolidarEvaluaciones));

    options.AddPolicy(
        PoliticasAutorizacionConsolidacion.ResolucionCasosLimiteRanking,
        policy => policy.RequerirAlgunoDePermisos(
            PoliticasAutorizacionConsolidacion.PermisoConsolidarEvaluaciones,
            PoliticasAutorizacionConsolidacion.PermisoCalificarEvaluaciones));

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
            || EvaluadorPermisosPbac.TienePermiso(
                context.User,
                PoliticasAutorizacionConsolidacion.PermisoLecturaInterna)
            || EvaluadorPermisosPbac.TienePermiso(
                context.User,
                PoliticasAutorizacionConsolidacion.PermisoLeerTodas)));

    options.AddPolicy(
        PoliticasAutorizacionConsolidacion.OtorgamientoPostulacionInterna,
        policy => policy
            .RequireAuthenticatedUser()
            .RequireAssertion(context =>
                context.User.Claims.Any(claim =>
                    (string.Equals(claim.Type, "scope", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(claim.Type, "scp", StringComparison.OrdinalIgnoreCase))
                    && claim.Value
                        .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                        .Contains(PoliticasAutorizacionConsolidacion.ScopeEscrituraInterna, StringComparer.Ordinal))
                || EvaluadorPermisosPbac.TienePermiso(
                    context.User,
                    PoliticasAutorizacionConsolidacion.PermisoEscrituraInterna)));

    options.AddPolicy(
        PoliticasAutorizacionListaEspera.ConsultaListaEspera,
        policy => policy.RequerirPermiso(PoliticasAutorizacionListaEspera.PermisoLeerResultados));

    options.AddPolicy(
        PoliticasAutorizacionListaEspera.GestionListaEspera,
        policy => policy.RequerirPermiso(PoliticasAutorizacionListaEspera.PermisoConsolidarEvaluaciones));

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
            || EvaluadorPermisosPbac.TienePermiso(
                context.User,
                PoliticasAutorizacionListaEspera.PermisoEscrituraInterna)));

    options.AddPolicy(
        PoliticasAutorizacionConflictosInteres.RegistroConflictoInteres,
        policy => policy.RequerirAlgunoDePermisos(
            PoliticasAutorizacionConflictosInteres.PermisoCalificarEvaluaciones,
            PoliticasAutorizacionConflictosInteres.PermisoGestionarComites));

    options.AddPolicy(
        PoliticasAutorizacionConflictosInteres.ConsultaConflictosInteresPostulacion,
        policy => policy.RequerirAlgunoDePermisos(
            PoliticasAutorizacionConflictosInteres.PermisoCalificarEvaluaciones,
            PoliticasAutorizacionConflictosInteres.PermisoGestionarConflictosInteres));

    options.AddPolicy(
        PoliticasAutorizacionConflictosInteres.ListadoAlertasConflictosInteres,
        policy => policy.RequerirPermiso(PoliticasAutorizacionConflictosInteres.PermisoGestionarConflictosInteres));

    options.AddPolicy(
        PoliticasAutorizacionConflictosInteres.GestionDelegacionConflictoInteres,
        policy => policy.RequerirPermiso(PoliticasAutorizacionConflictosInteres.PermisoGestionarConflictosInteres));

    options.AddPolicy(
        PoliticasAutorizacionElegibilidad.AnulacionElegibilidad,
        policy => policy.RequireRole(
            PoliticasAutorizacionElegibilidad.RolCoordinadorPrograma,
            PoliticasAutorizacionElegibilidad.RolDireccion));

    options.AddPolicy(
        PoliticasAutorizacionDocumentosPostulacion.LecturaEquipo,
        policy => policy.RequerirAlgunoDePermisos(
            PoliticasAutorizacionDocumentosPostulacion.PermisoLeerTodas,
            PoliticasAutorizacionDocumentosPostulacion.PermisoRevisarDocumentos));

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

var relojRevision = RelojRevision.Configurar(builder.Services, builder.Environment, builder.Configuration["Desarrollo:FechaRevision"]);
var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    if (relojRevision is not null)
    {
        Console.WriteLine($"Simulación local de evaluación y ranking activa. Inicio UTC {relojRevision.GetUtcNow():O}");
    }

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
