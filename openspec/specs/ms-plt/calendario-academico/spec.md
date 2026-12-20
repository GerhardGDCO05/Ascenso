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
