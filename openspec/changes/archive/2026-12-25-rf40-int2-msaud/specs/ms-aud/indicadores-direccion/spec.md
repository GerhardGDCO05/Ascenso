# Spec Delta: MS-AUD Panel de Indicadores para Dirección en Tiempo Real (RF-40 / HU 40.1)

## Purpose

Proveer a la Dirección de la Fundación un panel ejecutivo en tiempo real con indicadores clave por programa y periodo académico —postulantes activos del ciclo, tasa de aprobación, ejecución y disponibilidad presupuestaria separada por moneda y becarios en riesgo de incumplimiento— sincronizado mediante eventos sin bloquear los microservicios transaccionales y protegido con control de acceso PBAC y segundo factor (`RF-40`, `HU 40.1`, `RN-PLT-01`, `RN-AUD-02`, `DEC-03`, `C8`).

## ADDED Requirements

### Requirement: Proyección idempotente y deduplicada de indicadores por programa y periodo

`MS-AUD` SHALL proyectar los eventos de postulaciones, becas, movimientos presupuestarios y seguimiento académico en indicadores agregados por tupla `(programaBecaId, periodoAcademicoId)`, aplicando idempotencia estricta por `eventId` (`C8`) dentro de la misma transacción, evitando doble conteo de postulaciones o activaciones de beca y acotando la tasa de aprobación al rango `[0.00, 100.00]` con dos decimales.

#### Scenario: Reentrega de un mismo evento por RabbitMQ

- **GIVEN** un evento de negocio ya procesado con un `eventId` determinado
- **WHEN** el mismo evento vuelve a entregarse con el mismo `eventId`
- **THEN** el sistema lo reconoce como duplicado y no vuelve a modificar contadores, montos ni marcas de tiempo
- **AND** no emite ninguna notificación en tiempo real

#### Scenario: Activación reportada por dos eventos distintos sin doble conteo

- **GIVEN** una beca que aún no había sido contabilizada como activada
- **WHEN** llegan tanto `HechoReportable` de tipo `BECA_ACTIVADA` como `HechoHistorialBecario` con estado `ACTIVA` para la misma beca (con distintos `eventId` y en cualquier orden)
- **THEN** `becasActivadas` se incrementa una sola vez al pasar de no activada a activada
- **AND** la tasa de aprobación refleja exactamente una beca activada

#### Scenario: Deduplicación de postulantes y cálculo acotado de tasa de aprobación

- **GIVEN** dos postulaciones distintas recibidas para un mismo programa y periodo y un reenvío con distinto `eventId` correspondiente a la misma postulación
- **WHEN** se proyectan los eventos y se activa una beca en ese programa y periodo
- **THEN** `postulantesRecibidos` y `postulantesActivosCiclo` registran exactamente `2`
- **AND** `tasaAprobacionPorcentaje` resulta `50.00`

#### Scenario: Activaciones previas a postulaciones acotadas al techo de 100 por ciento

- **GIVEN** un programa y periodo con `1` postulante recibido y `2` becas activadas (por eventos históricos o fuera de orden)
- **WHEN** se recalcula la tasa de aprobación
- **THEN** `tasaAprobacionPorcentaje` queda acotada a `100.00`
- **AND** si `postulantesRecibidos` es `0`, la tasa permanece en `0.00`

#### Scenario: Exclusión de cierres de oferta sin activación (DEC-03)

- **GIVEN** una beca cuya oferta fue emitida en estado `OTORGADA` y nunca fue activada
- **WHEN** se cierra por oferta rechazada, expirada o anulada (`DEC-03`)
- **THEN** no se incrementa ni se descuenta `becasActivadas`
- **AND** no se contabiliza en `becariosEnRiesgoIncumplimiento`

### Requirement: Separación financiera por moneda sin duplicar conteos operativos

`MS-AUD` SHALL mantener los montos presupuestarios (`presupuestoGestionado`, `presupuestoEjecutado`, `presupuestoComprometido` y `presupuestoDisponible`) separados por `(programaBecaId, periodoAcademicoId, moneda)` con precisión de dos decimales, garantizando `presupuestoDisponible = max(0, presupuestoGestionado - presupuestoEjecutado - presupuestoComprometido)` y evitando mezclar monedas o duplicar conteos de postulantes, becas o becarios en riesgo.

#### Scenario: Programa con presupuestos en múltiples monedas

- **GIVEN** un programa y periodo con `3` postulantes recibidos y `1` beca activada
- **WHEN** se proyectan asignaciones y desembolsos en `USD` y en `VES` para ese mismo programa y periodo
- **THEN** el desglose financiero mantiene filas independientes para `USD` y `VES` con sus respectivos saldos disponibles
- **AND** los conteos operativos (`postulantesRecibidos = 3`, `becasActivadas = 1`) se contabilizan una sola vez sin duplicarse por moneda

#### Scenario: Reversión de desembolso y piso en cero

- **GIVEN** un programa y periodo en moneda `USD` con presupuesto gestionado `1000.00` y ejecutado `400.00`
- **WHEN** se proyecta un `DESEMBOLSO_REVERTIDO` por `150.00` en `USD`
- **THEN** `presupuestoEjecutado` pasa a `250.00` y `presupuestoDisponible` pasa a `750.00`
- **AND** ningún monto presupuestario ni disponible desciende por debajo de `0.00`

### Requirement: Seguimiento determinista de becarios en riesgo de incumplimiento

`MS-AUD` SHALL mantener el conteo de `becariosEnRiesgoIncumplimiento` a partir de las señales de seguimiento académico y cambios de estado de beca, tolerando eventos fuera de orden, conservando la marca de riesgo mientras la beca permanezca en estado `SUSPENDIDA` y descontándola únicamente ante una evaluación de permanencia favorable más reciente o la transición a un estado terminal de beca.

#### Scenario: Marcado de riesgo por incumplimiento académico sin doble conteo

- **GIVEN** una beca activada sin marca previa de riesgo
- **WHEN** se proyecta una entrega tardía de reporte académico y posteriormente una evaluación de permanencia con `cumpleCondiciones = false` y una consecuencia aplicada
- **THEN** `becariosEnRiesgoIncumplimiento` se incrementa una sola vez al marcarse el riesgo inicial

#### Scenario: Conservación de riesgo en estado SUSPENDIDA

- **GIVEN** una beca activada marcada en riesgo de incumplimiento
- **WHEN** la beca transiciona a estado `SUSPENDIDA`
- **THEN** la marca de riesgo se conserva activa
- **AND** `becariosEnRiesgoIncumplimiento` no se descuenta

#### Scenario: Regularización por evaluación favorable más reciente frente a evento fuera de orden

- **GIVEN** una beca marcada en riesgo con fecha de última señal `T2`
- **WHEN** llega una `EvaluacionPermanenciaRegistrada` con `cumpleCondiciones = true` y fecha `T1 < T2`
- **THEN** la evaluación obsoleta no limpia el riesgo ni descuenta el contador
- **WHEN** llega una `EvaluacionPermanenciaRegistrada` con `cumpleCondiciones = true` y fecha `T3 >= T2`
- **THEN** la marca de riesgo pasa a inactiva y `becariosEnRiesgoIncumplimiento` se descuenta en `1`

#### Scenario: Descuento de riesgo al alcanzar estado terminal de beca

- **GIVEN** una beca marcada en riesgo de incumplimiento
- **WHEN** la beca transiciona a un estado terminal (`REVOCADA`, `CONCLUIDA`, `RENOVADA` o `BECA_FINALIZADA`)
- **THEN** la marca de riesgo se limpia y `becariosEnRiesgoIncumplimiento` se descuenta en `1`

#### Scenario: Evento académico previo al contexto de la beca

- **GIVEN** un evento de seguimiento académico que referencia una beca todavía ausente en las proyecciones de indicadores e historial
- **WHEN** el consumidor procesa el mensaje
- **THEN** la entrega se reintenta con espera exponencial hasta que el contexto de la beca esté disponible en lugar de descartarse definitivamente en el primer intento

### Requirement: Consulta REST de indicadores para Dirección con filtros, solo lectura y privacidad

Un usuario autorizado SHALL consultar el panel de indicadores de Dirección con filtros opcionales por periodo académico, programa de becas y moneda ISO 4217 de tres letras, recibiendo resumen agregado global y desglose por programa y periodo en modo de solo lectura aislado y sin exponer PII (`RN-AUD-02`).

#### Scenario: Consulta global y filtrada con datos proyectados

- **GIVEN** indicadores proyectados para varios programas, periodos y monedas
- **WHEN** la Dirección consulta el panel filtrando por `periodoAcademicoId`, `programaBecaId` o `moneda`
- **THEN** recibe `200 OK` con el resumen global (conteos, tasa global acotada a `[0.00, 100.00]`, totales financieros agrupados por moneda y última actualización en tiempo real) y el desglose por `(programaBecaId, periodoAcademicoId)` con sus presupuestos por moneda
- **AND** la respuesta omite nombres, documentos de identidad, ingresos familiares y cualquier otro dato PII (`RN-AUD-02`)

#### Scenario: Filtro de moneda inválido rechazado con RFC 7807

- **GIVEN** un usuario autorizado de Dirección
- **WHEN** consulta el panel indicando una `moneda` que no corresponde a un código ISO 4217 de tres letras (por ejemplo `US` o `123`)
- **THEN** el sistema responde `400 Bad Request` en formato `application/problem+json` sin ejecutar agregaciones sobre la base de datos

#### Scenario: Consulta sin datos proyectados

- **GIVEN** filtros para los cuales no existen indicadores registrados
- **WHEN** la Dirección consulta el panel
- **THEN** recibe `200 OK` con contadores en `0`, tasa en `0.00`, colecciones vacías y `ultimaActualizacionTiempoRealUtc` en `null`

### Requirement: Control de acceso PBAC y segundo factor obligatorio en REST y canal en tiempo real

Tanto la consulta REST de indicadores de Dirección como la conexión al canal en tiempo real SHALL exigir autenticación vigente, el permiso `reportes:leer_institucional` y segundo factor verificado (`RN-PLT-01`), respondiendo `401 SEGUNDO_FACTOR_REQUERIDO` cuando falte únicamente el segundo factor, `403` cuando falte el permiso y `401` cuando no exista autenticación.

#### Scenario: Usuario con permiso pero sin segundo factor completado

- **GIVEN** un usuario autenticado con el permiso `reportes:leer_institucional` cuyo token no incluye verificación de segundo factor (`amr`/`acr`)
- **WHEN** consulta los indicadores REST o negocia la conexión al canal en tiempo real
- **THEN** recibe `401 Unauthorized` en formato `application/problem+json` con código `SEGUNDO_FACTOR_REQUERIDO`

#### Scenario: Usuario con segundo factor pero sin permiso institucional

- **GIVEN** un usuario autenticado con segundo factor pero sin el permiso `reportes:leer_institucional`
- **WHEN** consulta los indicadores REST o negocia la conexión al canal en tiempo real
- **THEN** el acceso es denegado con `403 Forbidden`

#### Scenario: Acceso anónimo denegado

- **GIVEN** una solicitud sin credenciales de autenticación
- **WHEN** invoca la consulta REST o la negociación del canal en tiempo real
- **THEN** el acceso es rechazado con `401 Unauthorized`

### Requirement: Notificación push ligera en tiempo real post-commit

Cada vez que un evento de negocio produzca cambios persistidos y confirmados en las proyecciones de indicadores de Dirección, `MS-AUD` SHALL difundir una notificación push ligera (`IndicadoresDireccionActualizados`) con `programaBecaId`, `periodoAcademicoId`, `ultimaActualizacionTiempoRealUtc` y `tipoEvento` únicamente después de confirmar la transacción, sin fallar el procesamiento del evento ante errores transitorios de difusión y respetando los orígenes CORS autorizados para el portal web.

#### Scenario: Difusión emitida únicamente tras confirmación con cambios reales

- **GIVEN** un evento válido que modifica al menos un indicador o presupuesto
- **WHEN** la transacción de persistencia se confirma exitosamente
- **THEN** se difunde una notificación `IndicadoresDireccionActualizados` con los identificadores del programa y periodo, la marca temporal UTC y el código de `tipoEvento`

#### Scenario: Sin difusión ante evento duplicado o transacción revertida

- **GIVEN** un evento duplicado por `eventId` o un error de base de datos que revierte la transacción
- **WHEN** finaliza el intento de procesamiento
- **THEN** no se emite ninguna notificación en tiempo real

#### Scenario: Tolerancia a fallos de difusión en tiempo real

- **GIVEN** una transacción confirmada correctamente para un evento de indicadores
- **WHEN** falla el adaptador de difusión en tiempo real
- **THEN** el error se registra como advertencia y el consumo del mensaje se completa sin reintentos ni envío a cola de error
