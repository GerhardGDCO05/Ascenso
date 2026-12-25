using Ascenso.Auditoria.Api.Errores;
using Ascenso.Auditoria.Api.Hubs;
using Ascenso.Auditoria.Api.Seguridad;
using Ascenso.Auditoria.Application.Indicadores.Puertos;
using Ascenso.Auditoria.Infrastructure;
using Ascenso.Auditoria.Infrastructure.Adapters.Mensajeria;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence;
using Ascenso.Auditoria.Infrastructure.Adapters.Reporteria;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddControllers();
builder.Services.AddSignalR();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ManejadorExcepciones>();
builder.Services.AgregarSeguridadAuditoria(builder.Configuration);
builder.Services.AddSingleton<INotificadorIndicadoresDireccion, NotificadorIndicadoresDireccionSignalR>();

var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>()?
    .Where(origen => !string.IsNullOrWhiteSpace(origen))
    .Select(origen => origen.Trim())
    .ToArray() ?? [];
if (allowedOrigins.Length == 0 && builder.Environment.IsDevelopment())
{
    allowedOrigins = ["http://localhost:3000"];
}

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

var cadenaConexion = builder.Configuration.GetConnectionString("Auditoria")
    ?? AuditoriaDbContextFactory.CadenaConexionPorDefecto;
var opcionesReporteria = (builder.Configuration.GetSection("Reporteria").Get<OpcionesReporteria>() ?? new OpcionesReporteria()) with
{
    CadenaConexionLectura = builder.Configuration.GetConnectionString("AuditoriaReportes"),
};
builder.Services.AgregarPersistenciaAuditoria(cadenaConexion, opcionesReporteria);

// Permite levantar la API sin RabbitMQ (por ejemplo, en desarrollo local).
if (builder.Configuration.GetValue("Mensajeria:Habilitada", defaultValue: true))
{
    var opcionesRabbitMq = builder.Configuration.GetSection("RabbitMq").Get<OpcionesRabbitMq>() ?? new OpcionesRabbitMq();
    builder.Services.AgregarMensajeriaAuditoria(opcionesRabbitMq);
}

var app = builder.Build();

app.UseExceptionHandler();

// En Docker Compose la base nace vacía: se aplican las migraciones al arrancar si se pide.
if (app.Configuration.GetValue("Persistencia:MigrarAlIniciar", defaultValue: false))
{
    await using var alcance = app.Services.CreateAsyncScope();
    await alcance.ServiceProvider.GetRequiredService<AuditoriaDbContext>().Database.MigrateAsync();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { servicio = "ms-aud", estado = "ok" }));
app.MapControllers();
app.MapHub<IndicadoresDireccionHub>(IndicadoresDireccionHub.Ruta);

await app.RunAsync();

/// <summary>
/// Punto de entrada expuesto para las pruebas de integración con <c>WebApplicationFactory</c>.
/// </summary>
public partial class Program
{
}
