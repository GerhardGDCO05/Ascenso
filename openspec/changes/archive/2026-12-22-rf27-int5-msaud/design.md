# Design

## Context

`MS-BEC` publica `PausaBecaSolicitada`, `PausaBecaAprobada` y `BecaReactivadaTrasPausa` en intercambios `Ascenso.Becas:<payload>`. Sus payloads solo traen `pausaId`, `becaId` y fechas: no traen becario, cadena, programa, periodo, autor ni motivo. El cambio de estado de la beca (`ACTIVA → SUSPENDIDA → ACTIVA`) ya llega por `HechoHistorialBecario`, con su autor.

## Goals / Non-Goals

**Goals:** que la línea de tiempo del becario muestre la solicitud, la aprobación y la reactivación de cada pausa, una sola vez por `eventId`, aunque lleguen fuera de orden.

**Non-Goals:** reglas de la pausa (duración máxima, detener desembolsos, verificar estatus académico), que son de `MS-BEC`; notificaciones (`MS-PLT`).

## Decisions

1. **Reutilizar `evento_historial_becario`.** Los hitos se guardan como hechos con `tipoEntidad = PAUSA_APLAZAMIENTO` y `entidadReferenciaId = pausaId`. Así la paginación y el orden de la línea de tiempo no cambian y no hace falta migración. El último estado por beca filtra `tipoEntidad = BECA`, de modo que la pausa no altera el estado vigente.
2. **Correlación por `becaId`.** Las claves se toman del último hecho de la beca, como indica el contrato de `MS-BEC`. Si todavía no hay ninguno, `ContextoBecaNoDisponibleException` provoca reintentos (8, exponenciales hasta 2 minutos); agotados, el mensaje queda en la cola de error para reenviarlo.
3. **Autor del sistema.** Como el contrato no informa usuario, se registra un autor fijo `AutorSistemaMsBec`. El coordinador que decide queda en el hecho de la beca con la misma correlación.
4. **Sin texto libre.** El motivo es una etiqueta controlada (`SOLICITUD_PAUSA`, `SOLICITUD_APLAZAMIENTO`, `PAUSA_APROBADA_DESEMBOLSOS_DETENIDOS`, `REACTIVACION_CON_EVALUACION_FAVORABLE`).

## Risks / Trade-offs

- **[Riesgo] Un hito llega antes que cualquier hecho de su beca y se agotan los reintentos** → queda en la cola de error con la excepción; se reenvía cuando llegue el hecho.
- **[Trade-off] El estado anterior de la aprobación es nulo** → puede venir de `SOLICITADA` o `EN_REVISION` y el contrato no lo dice; se prefiere no inventarlo.
