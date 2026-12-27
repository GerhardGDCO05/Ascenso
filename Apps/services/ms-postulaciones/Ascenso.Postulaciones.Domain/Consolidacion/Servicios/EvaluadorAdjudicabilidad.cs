using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.ListaEspera.Agregados;

namespace Ascenso.Postulaciones.Domain.Consolidacion.Servicios;

/// <summary>
/// Regla pura de dominio compartida para determinar si una postulación resulta adjudicable
/// a partir de su resultado consolidado en el ranking confirmado y, cuando aplica, su promoción
/// en la lista de espera (RF-09 / RF-10 / RF-15).
/// </summary>
public static class EvaluadorAdjudicabilidad
{
    public static bool RequiereConsultarListaEspera(ResultadoConsolidadoRanking? resultado)
        => resultado is not null
            && resultado.EstadoConfirmacionRanking == EstadoRanking.Confirmado
            && resultado.Clasificacion == ClasificacionRanking.ListaDeEspera;

    public static bool EsAdjudicable(
        ResultadoConsolidadoRanking? resultado,
        EntradaListaEspera? entradaListaEspera = null,
        EstadoPostulacion? estadoPostulacion = null)
    {
        if (resultado is null)
        {
            return false;
        }

        if (estadoPostulacion.HasValue && estadoPostulacion.Value != EstadoPostulacion.EnEvaluacion)
        {
            return false;
        }

        if (resultado.EsAdjudicable)
        {
            return true;
        }

        return RequiereConsultarListaEspera(resultado)
            && entradaListaEspera?.EstaPromovida == true;
    }
}
