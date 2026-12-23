using System.Collections.Frozen;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Postulaciones.Api.Seguridad;

public sealed class ManejadorResultadoAutorizacionRubricas : IAuthorizationMiddlewareResultHandler
{
    public const string CodigoPermisoDenegado = "PERMISO_DENEGADO";

    private static readonly FrozenDictionary<string, string> _recursosPorPolitica =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [PoliticasAutorizacionRubricas.CoordinadorPrograma] = "las rúbricas de evaluación",
            [PoliticasAutorizacionRubricas.LecturaRubrica] = "las rúbricas de evaluación",
            [PoliticasAutorizacionComites.GestionComitesEvaluadores] = "los comités evaluadores",
            [PoliticasAutorizacionAsignaciones.GestionAsignacionesEvaluacion] = "las asignaciones de evaluación",
            [PoliticasAutorizacionAsignaciones.AutorizacionExcepcionEvaluadorUnico] = "las asignaciones de evaluación",
            [PoliticasAutorizacionAsignaciones.ConsultaExcepcionEvaluadorUnico] = "las asignaciones de evaluación",
            [PoliticasAutorizacionAsignaciones.ConsultaMisAsignaciones] = "las asignaciones de evaluación",
            [PoliticasAutorizacionEvaluaciones.GestionMisEvaluaciones] = "las evaluaciones de postulaciones",
            [PoliticasAutorizacionEvaluaciones.SupervisionEvaluaciones] = "las evaluaciones de postulaciones",
            [PoliticasAutorizacionConsolidacion.ConsultaConsolidacion] = "los resultados consolidados y alertas de discrepancia",
            [PoliticasAutorizacionConsolidacion.GestionConsolidacion] = "los resultados consolidados y alertas de discrepancia",
            [PoliticasAutorizacionConsolidacion.ResolucionCasosLimiteRanking] = "los resultados consolidados y alertas de discrepancia",
            [PoliticasAutorizacionConsolidacion.ConsultaAdjudicabilidadInterna] = "los resultados consolidados y alertas de discrepancia",
            [PoliticasAutorizacionConsolidacion.OtorgamientoPostulacionInterna] = "el otorgamiento interno de postulaciones",
            [PoliticasAutorizacionListaEspera.ConsultaListaEspera] = "la lista de espera de postulaciones",
            [PoliticasAutorizacionListaEspera.GestionListaEspera] = "la lista de espera de postulaciones",
            [PoliticasAutorizacionListaEspera.RegistroVacanteListaEsperaInterna] = "la lista de espera de postulaciones",
            [PoliticasAutorizacionConflictosInteres.RegistroConflictoInteres] = "los conflictos de interés",
            [PoliticasAutorizacionConflictosInteres.ConsultaConflictosInteresPostulacion] = "los conflictos de interés",
            [PoliticasAutorizacionConflictosInteres.ListadoAlertasConflictosInteres] = "los conflictos de interés",
            [PoliticasAutorizacionConflictosInteres.GestionDelegacionConflictoInteres] = "los conflictos de interés",
            [PoliticasAutorizacionDocumentosPostulacion.RevisionDocumentos] = "la revisión documental de postulaciones"
        }.ToFrozenDictionary(StringComparer.Ordinal);

    private readonly AuthorizationMiddlewareResultHandler _manejadorPredeterminado = new();

    public async Task HandleAsync(
        RequestDelegate next,
        HttpContext context,
        AuthorizationPolicy policy,
        PolicyAuthorizationResult authorizeResult)
    {
        ArgumentNullException.ThrowIfNull(next);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(authorizeResult);

        if (authorizeResult.Forbidden && ObtenerRecursoDePolitica(context) is { } recurso)
        {
            var problema = new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Acceso denegado",
                Detail = $"El usuario autenticado no tiene permisos para ejecutar esta operación sobre {recurso}.",
                Instance = context.Request.Path
            };
            problema.Extensions["codigo"] = CodigoPermisoDenegado;

            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(problema, context.RequestAborted);
            return;
        }

        await _manejadorPredeterminado.HandleAsync(next, context, policy, authorizeResult);
    }

    private static string? ObtenerRecursoDePolitica(HttpContext context)
    {
        var metadatosAutorizacion = context.GetEndpoint()?.Metadata.GetOrderedMetadata<IAuthorizeData>();
        if (metadatosAutorizacion is null || metadatosAutorizacion.Count == 0)
        {
            return null;
        }

        foreach (var dato in metadatosAutorizacion)
        {
            if (dato.Policy is not null && _recursosPorPolitica.TryGetValue(dato.Policy, out var recurso))
            {
                return recurso;
            }
        }

        return null;
    }
}
