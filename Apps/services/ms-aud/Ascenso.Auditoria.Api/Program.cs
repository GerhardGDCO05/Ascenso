using Ascenso.Auditoria.Infrastructure;
using Ascenso.Auditoria.Infrastructure.Mensajeria;
using Ascenso.Auditoria.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

var cadenaConexion = builder.Configuration.GetConnectionString("Auditoria")
    ?? AuditoriaDbContextFactory.CadenaConexionPorDefecto;
builder.Services.AgregarPersistenciaAuditoria(cadenaConexion);

// Permite levantar la API sin RabbitMQ (por ejemplo, en desarrollo local).
if (builder.Configuration.GetValue("Mensajeria:Habilitada", defaultValue: true))
{
    var opcionesRabbitMq = builder.Configuration.GetSection("RabbitMq").Get<OpcionesRabbitMq>() ?? new OpcionesRabbitMq();
    builder.Services.AgregarMensajeriaAuditoria(opcionesRabbitMq);
}

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapGet("/health", () => Results.Ok(new { servicio = "ms-aud", estado = "ok" }));

app.Run();

/// <summary>
/// Punto de entrada expuesto para las pruebas de integración con <c>WebApplicationFactory</c>.
/// </summary>
public partial class Program
{
}
