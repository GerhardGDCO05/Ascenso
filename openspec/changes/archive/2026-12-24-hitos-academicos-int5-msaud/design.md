# Design

## Context

Los tres eventos académicos de `MS-BEC` solo traen identificadores (`becaId`, `reporteAcademicoId`, `evaluacionPermanenciaId`) y códigos controlados, sin calificaciones. `MS-AUD` ya resolvió el mismo problema para las pausas de `RF-27` con `IContextoBecaHistorial`.

## Decisions

1. **Hitos informativos.** Se registran con tipos de entidad propios (`REPORTE_ACADEMICO`, `EVALUACION_PERMANENCIA`) y nunca con `BECA`, de modo que el estado vigente no cambia. Así se cumple la regla de no inventar cambios de estado: un llamado de atención no se registra como suspensión.
2. **Correlación por beca.** Igual que en `RF-27`: becario, cadena y programa se toman del último hecho de la beca. El periodo se toma del reporte cuando el evento lo informa.
3. **Fuera de orden.** Si la beca no tiene hechos, `ContextoBecaNoDisponibleException` provoca reintento exponencial; los datos inválidos (`HechoHistorialInvalidoException`) no se reintentan.
4. **Consecuencia.** Se registra sobre la misma evaluación con estado anterior `NO_CUMPLE_CONDICIONES`, porque `MS-BEC` solo aplica consecuencias a evaluaciones que no cumplieron.
5. **Estructura.** Se mueven los adaptadores a `Infrastructure/Adapters` en el mismo cambio, sin tocar comportamiento; el recurso embebido de la fuente cambia de nombre lógico junto con su carpeta.

## Risks / Trade-offs

- Si `MS-BEC` cambia el nombre de un evento, el URN deja de coincidir. Lo cubren las pruebas que comparan el URN local con el de `MS-BEC`.
