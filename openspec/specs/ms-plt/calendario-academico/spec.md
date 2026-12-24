# ms-plt/calendario-academico Specification

## Purpose
TBD - created by archiving change rf38-1-int1-msplt. Update Purpose after archive.

## Requirements

### Requirement: Creación de periodo académico con secuencia explícita y solapamiento permitido

El sistema SHALL permitir a un usuario autenticado con 2FA y permiso `calendario:gestionar` (sin OTP) crear un `PeriodoAcademico` vía `POST /api/v1/periodos-academicos` en estado `PROGRAMADO` (`esActual = false`), con `codigo` único normalizado, `nombre`, `ordenSecuencia` positivo único y `fechaInicio < fechaFin`, permitiendo solapamiento de fechas entre periodos y publicando auditoría (`MS-AUD`) y `PeriodoAcademicoCreado`.

#### Scenario: Creación exitosa de un periodo futuro con solapamiento de fechas respecto a otro existente
- **GIVEN** un usuario interno autenticado con 2FA y permiso `calendario:gestionar`, y un periodo existente `"2026-1"` con `ordenSecuencia = 1` y fechas `2026-01-15` a `2026-07-15`
- **WHEN** envía `POST /api/v1/periodos-academicos` con `codigo = "2026-2"`, `nombre = "Segundo Semestre 2026"`, `ordenSecuencia = 2`, `fechaInicio = "2026-06-20"` y `fechaFin = "2026-12-15"`
- **THEN** el sistema crea el `PeriodoAcademico` en estado `PROGRAMADO` con `esActual = false` y `version = 1` aceptando el solapamiento de fechas
- **AND** responde `201 Created` con el detalle del periodo creado y cabecera `Location`
- **AND** registra el alta en `IPublicadorAuditoria` y publica `PeriodoAcademicoCreado` por RabbitMQ.

#### Scenario: Rechazo por código duplicado, orden de secuencia duplicado o rango de fechas inválido
- **GIVEN** un usuario interno autenticado con 2FA y permiso `calendario:gestionar`, y un periodo existente con `codigo = "2026-1"` y `ordenSecuencia = 1`
- **WHEN** intenta crear un periodo con `codigo = "2026-1"` (incluso con distinta capitalización o espacios extremos), o con `ordenSecuencia = 1`, o con `fechaInicio >= fechaFin`, o con `ordenSecuencia <= 0`
- **THEN** el servidor rechaza código duplicado con `409 Conflict` (`CODIGO_PERIODO_DUPLICADO`), secuencia duplicada con `409 Conflict` (`ORDEN_SECUENCIA_PERIODO_DUPLICADO`) y fechas o secuencia inválida con `400 Bad Request` (`RANGO_FECHAS_PERIODO_INVALIDO` / `VALIDACION_INVALIDA`) sin persistir cambios ni emitir eventos.

#### Scenario: Rechazo de escritura sin permiso calendario:gestionar o sin 2FA
- **GIVEN** un usuario autenticado sin permiso `calendario:gestionar` o un usuario con `calendario:gestionar` sin verificación 2FA vigente
- **WHEN** envía `POST /api/v1/periodos-academicos`, `PUT /api/v1/periodos-academicos/{id}` o `DELETE /api/v1/periodos-academicos/{id}`
- **THEN** el servidor rechaza la solicitud con `403 Forbidden` (o `401 SEGUNDO_FACTOR_REQUERIDO` si falta 2FA) sin alterar datos.

---

### Requirement: Mutabilidad controlada por estado, extensión auditada y concurrencia optimista

El sistema SHALL gobernar `PUT /api/v1/periodos-academicos/{id}` según estado y `version`: `PROGRAMADO` es editable libremente; `VIGENTE` bloquea `codigo`, `ordenSecuencia` y `fechaInicio` (`409 PERIODO_INMUTABLE`) y exige `motivo` al cambiar `fechaFin` o `nombre` (`400 MOTIVO_EXTENSION_REQUERIDO`); `FINALIZADO` es inmutable (`409 PERIODO_INMUTABLE`). Ante conflicto de versión SHALL responder `409 CONCURRENCY_CONFLICT` y en éxito publicar `PeriodoAcademicoActualizado`.

#### Scenario: Edición libre de un periodo en estado PROGRAMADO
- **GIVEN** un periodo en estado `PROGRAMADO` con `version = 1`
- **WHEN** un usuario autorizado con 2FA y `calendario:gestionar` envía `PUT /api/v1/periodos-academicos/{id}` actualizando `codigo`, `nombre`, `ordenSecuencia`, `fechaInicio` y `fechaFin` con `version = 1`
- **THEN** el sistema persiste los cambios incrementando `version = 2`
- **AND** responde `200 OK` con el periodo actualizado
- **AND** publica `PeriodoAcademicoActualizado` con snapshot antes/después hacia `MS-AUD` y RabbitMQ.

#### Scenario: Extensión auditada de fechaFin en un periodo VIGENTE
- **GIVEN** un periodo `"2026-1"` en estado `VIGENTE` (`esActual = true`, `ordenSecuencia = 1`, `fechaInicio = 2026-01-15`, `fechaFin = 2026-07-15`, `version = 2`)
- **WHEN** un usuario autorizado envía `PUT /api/v1/periodos-academicos/{id}` manteniendo intactos `codigo`, `ordenSecuencia` y `fechaInicio`, extendiendo `fechaFin` a `"2026-08-15"` con `motivo = "Extensión por retraso de cierre en universidad aliada"` y `version = 2`
- **THEN** el sistema actualiza `fechaFin` y `motivoUltimaExtension`, incrementa `version = 3`, responde `200 OK` y publica `PeriodoAcademicoActualizado` con antes/después, actor y motivo.

#### Scenario: Rechazo al alterar campos inmutables en VIGENTE, omitir motivo o editar un periodo FINALIZADO
- **GIVEN** un periodo en estado `VIGENTE` o un periodo en estado `FINALIZADO`
- **WHEN** se intenta cambiar `codigo`, `ordenSecuencia` o `fechaInicio` en el periodo `VIGENTE`, o modificar `fechaFin` en `VIGENTE` sin `motivo`, o modificar cualquier dato del periodo `FINALIZADO`
- **THEN** el servidor rechaza con `409 Conflict` (`PERIODO_INMUTABLE`) ante mutaciones prohibidas y `400 Bad Request` (`MOTIVO_EXTENSION_REQUERIDO`) cuando falta el motivo obligatorio en `VIGENTE`.

#### Scenario: Rechazo por concurrencia optimista ante versión desactualizada
- **GIVEN** un periodo existente cuya versión actual en base de datos es `version = 2`
- **WHEN** un usuario envía `PUT /api/v1/periodos-academicos/{id}` con `version = 1`
- **THEN** el servidor rechaza la operación con `409 Conflict` y código `CONCURRENCY_CONFLICT` sin sobrescribir cambios previos.

---

### Requirement: Consulta histórica ordenada y protección contra eliminación de periodos en uso

El sistema SHALL permitir a usuarios autenticados listar periodos (`GET /api/v1/periodos-academicos`, filtro opcional `estado`), consultar por identificador y consultar el actual, ordenando siempre por `ordenSecuencia` ascendente. Asimismo, SHALL bloquear `DELETE /api/v1/periodos-academicos/{id}` con `409 PERIODO_EN_USO` si el periodo está en `VIGENTE`, `FINALIZADO` o posee referencias asociadas según `IVerificadorUsoPeriodoAcademico`.

#### Scenario: Listado histórico completo ordenado por ordenSecuencia
- **GIVEN** periodos registrados en estados `FINALIZADO` (`ordenSecuencia = 1`), `VIGENTE` (`ordenSecuencia = 2`) y `PROGRAMADO` (`ordenSecuencia = 3`)
- **WHEN** un usuario interno autenticado invoca `GET /api/v1/periodos-academicos`
- **THEN** el servidor responde `200 OK` con todos los periodos ordenados por `ordenSecuencia` ascendente (`1, 2, 3`), y permite filtrar opcionalmente por `?estado=FINALIZADO|VIGENTE|PROGRAMADO`.

#### Scenario: Bloqueo de eliminación de periodo en uso o no programado
- **GIVEN** un periodo en estado `VIGENTE`, un periodo en estado `FINALIZADO` y un periodo `PROGRAMADO` con registros asociados reportados por `IVerificadorUsoPeriodoAcademico`
- **WHEN** un usuario autorizado con 2FA y `calendario:gestionar` invoca `DELETE /api/v1/periodos-academicos/{id}` sobre cualquiera de ellos
- **THEN** el servidor rechaza la solicitud con `409 Conflict` y código `PERIODO_EN_USO` preservando el registro intacto.

#### Scenario: Eliminación exitosa de un periodo PROGRAMADO sin referencias asociadas
- **GIVEN** un periodo en estado `PROGRAMADO` sin registros asociados en el ecosistema
- **WHEN** un usuario autorizado con 2FA y `calendario:gestionar` invoca `DELETE /api/v1/periodos-academicos/{id}`
- **THEN** el servidor elimina el periodo, responde `204 No Content` y registra la acción en auditoría.

---

### Requirement: Contratos internos de lectura de periodos académicos para el ecosistema

El sistema SHALL exponer `GET /internal/v1/periodos-academicos/{id}` y `GET /internal/v1/periodos-academicos/actual` para consumo síncrono de `MS-PRG`, `MS-POS` y `MS-BEC`, devolviendo `id`, `periodoAcademicoId`, `codigo`, `nombre`, `ordenSecuencia`, `fechaInicio`, `fechaFin`, `estado` (`PROGRAMADO`, `VIGENTE`, `FINALIZADO`) y `esActual`, y respondiendo `404 Not Found` cuando el periodo o el periodo vigente no exista.

#### Scenario: Consulta interna por identificador desde MS-PRG
- **GIVEN** un `PeriodoAcademico` existente en `MS-PLT` (en estado `PROGRAMADO`, `VIGENTE` o `FINALIZADO`)
- **WHEN** un microservicio invoca `GET /internal/v1/periodos-academicos/{id}`
- **THEN** el servidor responde `200 OK` con `id`, `periodoAcademicoId`, `codigo`, `nombre`, `ordenSecuencia`, `fechaInicio`, `fechaFin`, `estado` y `esActual`
- **AND** responde `404 Not Found` si el `id` no existe.

#### Scenario: Consulta interna del periodo actual vigente desde MS-POS y MS-BEC
- **GIVEN** que existe exactamente un periodo con `esActual = true` y `estado = VIGENTE`
- **WHEN** un microservicio invoca `GET /internal/v1/periodos-academicos/actual`
- **THEN** el servidor responde `200 OK` con el periodo vigente (`esActual = true`, `estado = "VIGENTE"`)
- **AND** si no existe ningún periodo vigente registrado, responde `404 Not Found`.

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

### Requirement: Máquina de estados de periodos académicos, contratos internos fail-closed y verificación de uso
El agregado `PeriodoAcademico` SHALL centralizar sus transiciones en `MaquinaEstadosPeriodoAcademico` + `TransicionarEstado(...)` (con prueba de arquitectura), `OpcionesSeguridadPlataforma.ExigirAutenticacionContratosInternos` SHALL ser `true` por defecto (*fail-closed*), y los errores de calendario e identidad interna SHALL emitirse en español sin exponer `Keycloak`, `RN-PLT-XX`, `MS-PLT` ni UUIDs crudos.

#### Scenario: Transiciones de periodo académico centralizadas y auditadas
- **WHEN** un periodo académico cambia de estado (`PROGRAMADO` a `VIGENTE` o `VIGENTE` a `FINALIZADO`)
- **THEN** toda transición pasa exclusivamente por `TransicionarEstado(...)` validada por `MaquinaEstadosPeriodoAcademico`

#### Scenario: Contrato interno protegido por defecto sin configuración explícita
- **WHEN** un servicio no autenticado invoca un endpoint interno de `MS-PLT` con la configuración de seguridad por defecto
- **THEN** el sistema rechaza la solicitud exigiendo autenticación interna válida
