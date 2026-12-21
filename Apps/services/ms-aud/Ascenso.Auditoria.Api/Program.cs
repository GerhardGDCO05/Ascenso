using Ascenso.Auditoria.Api.Errores;
using Ascenso.Auditoria.Api.Seguridad;
using Ascenso.Auditoria.Infrastructure;
using Ascenso.Auditoria.Infrastructure.Mensajeria;
using Ascenso.Auditoria.Infrastructure.Persistence;
using Ascenso.Auditoria.Infrastructure.Reporteria;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ManejadorExcepciones>();
builder.Services.AgregarSeguridadAuditoria(builder.Configuration);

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

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { servicio = "ms-aud", estado = "ok" }));
app.MapControllers();

app.Run();

/// <summary>
/// Punto de entrada expuesto para las pruebas de integración con <c>WebApplicationFactory</c>.
/// </summary>
public partial class Program
{
}
