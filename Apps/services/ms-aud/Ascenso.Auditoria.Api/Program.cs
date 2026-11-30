var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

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
