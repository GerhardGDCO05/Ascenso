using Ascenso.Plataforma.Api.Configuracion;
using Ascenso.Plataforma.Api.Hubs;
using Ascenso.Plataforma.Api.Middlewares;
using Ascenso.Plataforma.Api.Seguridad;
using Ascenso.Plataforma.Application;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Application.Mensajeria.Interfaces;
using Ascenso.Plataforma.Infrastructure;
using Ascenso.Plataforma.Infrastructure.Persistence;
using Ascenso.Plataforma.Infrastructure.Persistence.Semilla;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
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
        Title = "Ascenso Plataforma API",
        Version = "v1",
        Description = "API de plataforma, identidad/RBAC, calendario académico y comunicaciones (MS-PLT)."
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Access token emitido por Keycloak (sin prefijo Bearer)."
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
builder.Services.AddSingleton(OpcionesSeguridadPlataforma.Leer(builder.Configuration));
builder.Services.TryAddSingleton(TimeProvider.System);
builder.Services.AddSignalR();
builder.Services.AddSingleton<IRegistroPresenciaConsultas, RegistroPresenciaConsultasEnMemoria>();
builder.Services.AddScoped<INotificadorTiempoRealConsulta, NotificadorTiempoRealConsultasSignalR>();

var keycloakAuthority = builder.Configuration["Keycloak:Authority"];
var keycloakAudience = builder.Configuration["Keycloak:Audience"];
// En Docker la API descarga las claves por el nombre interno del contenedor, pero
// Keycloak firma los tokens con la URL pública: Keycloak:Issuer permite indicarla.
var keycloakIssuer = builder.Configuration["Keycloak:Issuer"];
var requireHttpsMetadata = builder.Configuration.GetValue<bool?>("Keycloak:RequireHttpsMetadata")
    ?? !builder.Environment.IsDevelopment();
var esEntornoDesarrolloOPruebas = builder.Environment.IsDevelopment()
    || builder.Environment.IsEnvironment("Testing");

if (!esEntornoDesarrolloOPruebas
    && (string.IsNullOrWhiteSpace(keycloakAuthority) || string.IsNullOrWhiteSpace(keycloakAudience)))
{
    throw new InvalidOperationException(
        "Configuración JWT incompleta en MS-PLT: 'Keycloak:Authority' y 'Keycloak:Audience' son obligatorios fuera de Development/Testing.");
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
        var validIssuersExplicitos = (builder.Configuration.GetSection("Keycloak:ValidIssuers").Get<string[]>() ?? [])
            .Where(valor => !string.IsNullOrWhiteSpace(valor))
            .Select(valor => valor.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();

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
            ValidateIssuer = issuerNormalizado is not null || validIssuersExplicitos.Length > 0,
            ValidIssuer = validIssuersExplicitos.Length == 0 ? issuerNormalizado : null,
            ValidIssuers = validIssuersExplicitos.Length > 0 ? validIssuersExplicitos : null,
            ValidateAudience = audienceNormalizada is not null
        };

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                var ruta = context.HttpContext.Request.Path;

                if (!string.IsNullOrEmpty(accessToken)
                    && ruta.StartsWithSegments(ConsultasHub.Ruta, StringComparison.OrdinalIgnoreCase))
                {
                    context.Token = accessToken;
                }

                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(
        PoliticasPermisosPlataforma.GestionRoles,
        policy => policy.RequerirPermiso(PoliticasPermisosPlataforma.PermisoRolesGestionar));

    options.AddPolicy(
        PoliticasPermisosPlataforma.LecturaRoles,
        policy => policy.RequerirAlgunoDePermisos(
            PoliticasPermisosPlataforma.PermisoRolesGestionar,
            PoliticasPermisosPlataforma.PermisoUsuariosAsignarRoles));

    options.AddPolicy(
        PoliticasPermisosPlataforma.DirectorioComite,
        policy => policy.RequerirPermiso("comites:gestionar"));

    options.AddPolicy(
        PoliticasPermisosPlataforma.AsignacionRoles,
        policy => policy.RequerirPermiso(PoliticasPermisosPlataforma.PermisoUsuariosAsignarRoles));

    options.AddPolicy(
        PoliticasPermisosPlataforma.AtencionPostulaciones,
        policy => policy.RequerirPermiso(PoliticasPermisosPlataforma.PermisoMensajeriaAtenderPostulaciones));

    options.AddPolicy(
        PoliticasPermisosPlataforma.AtencionMensajeria,
        policy => policy
            .RequerirAlgunoDePermisos(
                PoliticasPermisosPlataforma.PermisoMensajeriaAtenderPostulaciones,
                PoliticasPermisosPlataforma.PermisoMensajeriaAtenderBecas)
            .RequireAssertion(contexto => PoliticasPermisosPlataforma.TieneRolAdministrativo(contexto.User)));

    options.AddPolicy(
        PoliticasPermisosPlataforma.GestionCalendario,
        policy => policy.RequerirPermiso(PoliticasPermisosPlataforma.PermisoCalendarioGestionar));

    options.AddPolicy(
        PoliticasPermisosPlataforma.ActivacionPeriodoCalendario,
        policy => policy.RequerirPermiso(PoliticasPermisosPlataforma.PermisoCalendarioActivarPeriodo));

    options.AddPolicy(
        PoliticasPermisosPlataforma.ServicioInterno,
        policy => policy.AddRequirements(new ServicioInternoRequirement()));
});

builder.Services.AddSingleton<IAuthorizationHandler, ServicioInternoAuthorizationHandler>();

builder.Services.AgregarAplicacionPlataforma();

var cadenaConexionPlataforma = builder.Configuration.GetConnectionString("Plataforma");
if (!string.IsNullOrWhiteSpace(cadenaConexionPlataforma))
{
    builder.Services.AgregarInfraestructuraPlataforma(
        cadenaConexionPlataforma,
        builder.Configuration);
}

builder.Services.AgregarHangfirePlataforma(cadenaConexionPlataforma, builder.Configuration);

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

        if (allowedOrigins.Length > 0)
        {
            policy.AllowCredentials();
        }
    });
});

var app = builder.Build();

await using (var alcanceInicial = app.Services.CreateAsyncScope())
{
    var dbContext = alcanceInicial.ServiceProvider.GetService<PlataformaDbContext>();
    if (dbContext is not null && dbContext.Database.IsRelational())
    {
        if (app.Environment.IsDevelopment()
            && builder.Configuration.GetValue("BaseDatos:MigrarAlIniciar", true))
        {
            await dbContext.Database.MigrateAsync();
        }

        if (builder.Configuration.GetValue("Rbac:SembrarAlIniciar", true))
        {
            await InicializadorSemillaRbac.SembrarAsync(dbContext);
            await InicializadorSemillaDesarrollo.SembrarAsync(
                dbContext, app.Environment, builder.Configuration["Desarrollo:UsuariosLocales"],
                TimeProvider.System.GetUtcNow());
        }
    }
}

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Ascenso Plataforma API v1");
        options.RoutePrefix = "swagger";
    });
    app.MapOpenApi();
}

app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { estado = "saludable", servicio = "ms-plt" }))
    .AllowAnonymous();

app.MapControllers();
app.MapHub<ConsultasHub>(ConsultasHub.Ruta);
app.UsarHangfirePlataforma();

app.Run();

public partial class Program
{
}
