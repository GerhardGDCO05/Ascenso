## ADDED Requirements

### Requirement: Consulta de estado de activación y alerta preventiva sin transición automática

El sistema SHALL exponer `GET /api/v1/periodos-academicos/estado-activacion` para usuarios autenticados con 2FA y permiso `calendario:activar_periodo`, devolviendo el periodo `VIGENTE` actual (o `null`), el siguiente `PROGRAMADO` elegible en `ordenSecuencia` (o `null`), sus tokens `version` y `requiereAlertaPreventiva = true` cuando la fecha local (`America/Caracas`, `UTC-4`) alcance o supere `fechaInicio` del siguiente `PROGRAMADO`, sin activar jamás el periodo automáticamente.

#### Scenario: Alerta preventiva activa cuando llegó la fechaInicio del siguiente periodo PROGRAMADO
- **GIVEN** un periodo `"2026-1"` en estado `VIGENTE` (`ordenSecuencia = 1`) y el siguiente periodo `"2026-2"` en estado `PROGRAMADO` (`ordenSecuencia = 2`, `fechaInicio = 2026-06-20`), cuando la fecha local del servidor en Caracas es `2026-06-25`
- **WHEN** un usuario autenticado con 2FA y permiso `calendario:activar_periodo` invoca `GET /api/v1/periodos-academicos/estado-activacion`
- **THEN** el servidor responde `200 OK` con `requiereAlertaPreventiva = true`, `diasTranscurridosDesdeFechaInicio = 5`, `periodoVigenteActual.codigo = "2026-1"` y `siguientePeriodoProgramado.codigo = "2026-2"`
- **AND** `"2026-1"` permanece en `VIGENTE` y `"2026-2"` permanece en `PROGRAMADO` sin mutación automática.

#### Scenario: Sin alerta preventiva cuando aún no llega la fechaInicio del siguiente periodo
- **GIVEN** que el siguiente periodo `PROGRAMADO` tiene `fechaInicio = 2026-06-20` y la fecha local del servidor en Caracas es `2026-06-19`
- **WHEN** un usuario autorizado consulta `GET /api/v1/periodos-academicos/estado-activacion`
- **THEN** el servidor responde `200 OK` con `requiereAlertaPreventiva = false` y `diasTranscurridosDesdeFechaInicio = 0`.

---

### Requirement: Activación manual atómica, secuencial e irreversible del periodo vigente

El sistema SHALL activar manualmente el siguiente periodo `PROGRAMADO` en `ordenSecuencia` (`POST /api/v1/periodos-academicos/{id}/activar`) con 2FA, `calendario:activar_periodo`, `confirmacionExplicita = true` y versiones optimistas, cerrando atómicamente el saliente a `FINALIZADO` y pasando el entrante a `VIGENTE`, rechazando transiciones inválidas (`409 TRANSICION_INVALIDA`) y publicando `PeriodoAcademicoActivado`.

#### Scenario: Activación manual atómica cerrando el periodo vigente saliente y preservando su consulta histórica
- **GIVEN** que `"2026-1"` (`ordenSecuencia = 1`, `version = 2`) es el único periodo `VIGENTE` y `"2026-2"` (`ordenSecuencia = 2`, `version = 1`) está en `PROGRAMADO`
- **WHEN** un usuario con 2FA y `calendario:activar_periodo` envía `POST /api/v1/periodos-academicos/{idDe2026_2}/activar` con `confirmacionExplicita = true`, `versionEntrante = 1` y `versionSaliente = 2`
- **THEN** en una única transacción `"2026-1"` pasa a `FINALIZADO` (`esActual = false`) y `"2026-2"` pasa a `VIGENTE` (`esActual = true`)
- **AND** `GET /internal/v1/periodos-academicos/actual` devuelve `"2026-2"`, mientras `GET /internal/v1/periodos-academicos/{idDe2026_1}` sigue devolviendo `"2026-1"` en `FINALIZADO` sin interrumpir trámites asociados a su `periodoAcademicoId`
- **AND** registra la decisión en `IPublicadorAuditoria` y publica `PeriodoAcademicoActivado` por RabbitMQ.

#### Scenario: Activación inicial del primer periodo PROGRAMADO cuando aún no existe periodo vigente
- **GIVEN** que no existe ningún periodo `VIGENTE` ni `FINALIZADO` y existen `"2026-1"` (`ordenSecuencia = 1`, `PROGRAMADO`) y `"2026-2"` (`ordenSecuencia = 2`, `PROGRAMADO`)
- **WHEN** Dirección activa `"2026-1"` con `confirmacionExplicita = true`, `versionEntrante = 1` y `versionSaliente = null`
- **THEN** `"2026-1"` pasa a `VIGENTE` (`esActual = true`) y se publica `PeriodoAcademicoActivado` con `periodoSalienteId = null`.

#### Scenario: Rechazo de reactivación de periodo FINALIZADO o salto de ordenSecuencia
- **GIVEN** `"2025-2"` en `FINALIZADO` (`ordenSecuencia = 1`), `"2026-1"` en `VIGENTE` (`ordenSecuencia = 2`), `"2026-2"` en `PROGRAMADO` (`ordenSecuencia = 3`) y `"2027-1"` en `PROGRAMADO` (`ordenSecuencia = 4`)
- **WHEN** se intenta activar `"2025-2"`, re-activar `"2026-1"` o activar `"2027-1"` saltándose `"2026-2"`
- **THEN** el servidor rechaza cualquiera de las tres solicitudes con `409 Conflict` y código `TRANSICION_INVALIDA`.

#### Scenario: Protección bajo concurrencia, confirmación explícita y control PBAC con 2FA
- **GIVEN** dos solicitudes concurrentes de activación con las mismas versiones, o una solicitud con `confirmacionExplicita = false`, o un usuario sin `calendario:activar_periodo` (como `COORDINADOR_PROGRAMA`) o sin 2FA
- **WHEN** se envían a `MS-PLT`
- **THEN** la segunda solicitud concurrente es rechazada con `409 CONCURRENCY_CONFLICT` manteniendo un único periodo `VIGENTE`, `confirmacionExplicita = false` recibe `400 CONFIRMACION_ACTIVACION_REQUERIDA`, la falta de permiso recibe `403 Forbidden` y la falta de 2FA recibe `401 SEGUNDO_FACTOR_REQUERIDO`.
