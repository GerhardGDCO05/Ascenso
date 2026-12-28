using System.Text.Json.Nodes;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Ascenso.Becas.Api.OpenApi;

/// <summary>
/// Publica el esquema de seguridad Bearer de Keycloak y lo aplica globalmente
/// al documento OpenAPI.
/// </summary>
public sealed class DocumentoOpenApiTransformer : IOpenApiDocumentTransformer
{
    public const string NombreEsquemaSeguridad = "Bearer";

    public Task TransformAsync(
        OpenApiDocument document,
        OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);

        document.Info.Title = "MS-BEC — API de Becas";
        document.Info.Description =
            "Otorgamiento, compromisos, desembolsos, ciclo de vida, "
            + "seguimiento académico, renovación y pausas de becas. "
            + "Las operaciones que requieren contratos externos aún no "
            + "aceptados fallan cerrado hasta completar su integración.";

        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??=
            new Dictionary<string, IOpenApiSecurityScheme>();

        document.Components.SecuritySchemes[NombreEsquemaSeguridad] =
            new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description =
                    "JWT emitido por Keycloak. Los clientes internos usan un "
                    + "Service Token con el alcance becas.internal.read."
            };

        document.Components.Schemas ??= new Dictionary<string, IOpenApiSchema>();
        foreach (var (nombre, codigos) in CodigosEnumsDesembolso())
        {
            document.Components.Schemas[nombre] = new OpenApiSchema
            {
                Type = JsonSchemaType.String,
                Enum = codigos
                    .Select(codigo => (JsonNode)JsonValue.Create(codigo)!)
                    .ToList()
            };
        }

        document.Security ??= [];
        document.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference(NombreEsquemaSeguridad, document)] = []
        });

        return Task.CompletedTask;
    }

    private static Dictionary<string, string[]> CodigosEnumsDesembolso() =>
        new Dictionary<string, string[]>
        {
            ["FrecuenciaDesembolso"] = ["MENSUAL", "SEMESTRAL"],
            ["DestinatarioPago"] = ["BECARIO", "INSTITUCION"],
            ["MetodoPago"] = ["TRANSFERENCIA_BANCARIA"],
            ["EstadoPlanDesembolso"] =
                ["PROGRAMADO", "SUSPENDIDO", "COMPLETADO", "CANCELADO"],
            ["EstadoDatosPago"] = ["ACTIVO", "REEMPLAZADO"],
            ["EstadoDesembolso"] =
                ["PROGRAMADO", "EN_PROCESO", "PAGADO_CONFIRMADO", "FALLIDO",
                    "DEVUELTO", "SUSPENDIDO", "CANCELADO"],
            ["TipoIncidenciaDesembolso"] = ["FALLO_BANCARIO", "DEVOLUCION_BANCARIA"],
            ["EstadoIncidencia"] = ["ABIERTA", "RESUELTA"]
        };
}
