# Renovación y conclusión Specification

## Purpose

Definir la elegibilidad, solicitud, evaluación, sucesora, reserva, conclusión por vencimiento y liberación de cupo de la renovación de becas en `MS-BEC` para RF-26.

## ADDED Requirements

### Requirement: Elegibilidad de la renovación con fuentes oficiales

`MS-BEC` SHALL admitir una solicitud de renovación solo para una beca `ACTIVA` dentro de la ventana oficial activa de `MS-PRG`, con el periodo actual de `MS-PLT` coincidente con el periodo origen, una evaluación de permanencia aprobada, confirmada y favorable, y disponibilidad presupuestaria explícita de `MS-PRG`. Fuera de ventana, sin cumplimiento o sin disponibilidad, SHALL rechazar sin crear solicitud ni beca sucesora.

#### Scenario: Cambio del periodo siguiente

- **GIVEN** una solicitud para un periodo que ya no coincide con el siguiente informado por MS-PRG
- **WHEN** se intenta aprobar sin una intención previa
- **THEN** se rechaza antes de reservar y se conserva la solicitud sin crear sucesora

#### Scenario: Solicitud elegible dentro de la ventana

- **GIVEN** una beca `ACTIVA` con reporte y evaluación confirmada favorable, ventana oficial abierta y presupuesto disponible
- **WHEN** el becario solicita la renovación para el periodo siguiente con un monto positivo
- **THEN** `MS-BEC` valida la elegibilidad y continúa con la solicitud
- **AND** no crea todavía una beca sucesora

#### Scenario: Solicitud fuera de la ventana oficial

- **GIVEN** una beca `ACTIVA` con evaluación favorable y presupuesto disponible, pero fuera de `ventanaRenovacionInicio..ventanaRenovacionFin`
- **WHEN** se intenta solicitar la renovación
- **THEN** `MS-BEC` rechaza la solicitud con conflicto
- **AND** no persiste solicitud ni beca sucesora

#### Scenario: Presupuesto sin disponibilidad explícita

- **GIVEN** que `MS-PRG` devuelve `tieneDisponibilidad = false`, omite el campo o no confirma el monto consultado
- **WHEN** se evalúa la elegibilidad de la renovación
- **THEN** `MS-BEC` rechaza o falla cerrado sin crear la solicitud
- **AND** no interpreta la ausencia del campo como disponibilidad

#### Scenario: Evaluación académica no confirmada

- **GIVEN** una beca sin evaluación de permanencia confirmada o con `cumpleCondiciones = false`
- **WHEN** se solicita la renovación
- **THEN** `MS-BEC` rechaza la solicitud sin crear la beca sucesora

### Requirement: Solicitud y evaluación transaccionales

Los comandos `SolicitarRenovacion` y `EvaluarRenovacion` SHALL ejecutarse con bloqueo de la beca y transacción local. La solicitud SHALL impedir duplicados por beca y periodo y marcar la beca con renovación en curso sin crear sucesora. La aprobación SHALL preparar una intención durable antes de los efectos remotos; el rechazo SHALL liberar la reserva existente y no crear sucesora.

#### Scenario: Solicitud duplicada para la misma beca y periodo

- **GIVEN** una solicitud de renovación ya existente para la beca y el periodo solicitado
- **WHEN** se envía una segunda solicitud igual
- **THEN** `MS-BEC` rechaza con conflicto
- **AND** conserva una sola solicitud y ninguna beca sucesora adicional

#### Scenario: Rechazo de la renovación con reserva liberada

- **GIVEN** una solicitud en curso que ya tiene una reserva asociada
- **WHEN** coordinación rechaza la renovación con motivo
- **THEN** `MS-BEC` libera la reserva en `MS-PRG`, rechaza la solicitud y cierra la renovación en curso
- **AND** no crea una beca sucesora

#### Scenario: Reintento tras ACK remoto perdido

- **GIVEN** una aprobación que registró la reserva o confirmación en `MS-PRG` pero falló antes del commit local
- **WHEN** el comando o job de reconciliación se reintenta con la misma decisión
- **THEN** `MS-BEC` reutiliza las referencias y claves estables de cada fase
- **AND** crea como máximo una beca sucesora

### Requirement: Aprobación con beca sucesora y snapshots nuevos

Al aprobar la renovación con reserva confirmada y activada, `MS-BEC` SHALL pasar la beca saliente `ACTIVA → RENOVADA` y crear una única sucesora `ACTIVA` con igual `cadenaBecaId`, `becaAnteriorId`, `periodosCursados + 1`, snapshots nuevos, `nombrePrograma` y `permiteAcumulacion` oficiales y calendario propio. SHALL conservar `habilitadaParaDesembolso` salvo nueva firma exigida y no crear reportes ficticios.

#### Scenario: Aprobación crea sucesora con datos del nuevo periodo

- **GIVEN** una solicitud elegible con plan oficial del nuevo periodo y reserva `RENOVACION` activada
- **WHEN** coordinación aprueba la renovación
- **THEN** la beca saliente queda `RENOVADA` y la sucesora queda `ACTIVA` en la misma `cadenaBecaId`
- **AND** la sucesora tiene `becaAnteriorId`, nuevos snapshots, `periodosCursados` incrementado y su `CalendarioDesembolso`
- **AND** no existe un `ReporteAcademico` creado por la renovación

#### Scenario: Índice único de cadena y periodo

- **GIVEN** una beca sucesora ya creada para una cadena y un periodo
- **WHEN** se intenta crear otra beca para la misma cadena y periodo
- **THEN** la base de datos rechaza el duplicado mediante `ux_beca_cadena_periodo`
- **AND** no queda una segunda sucesora

#### Scenario: Firma requerida en el nuevo periodo

- **GIVEN** un plan oficial que exige nueva firma de compromiso
- **WHEN** se crea la beca sucesora
- **THEN** la sucesora queda inhabilitada para desembolsos hasta aprobar el nuevo compromiso
- **AND** no hereda la habilitación de la beca anterior

### Requirement: Ciclo de reserva de renovación con MS-PRG

`MS-BEC` SHALL integrar la reserva de renovación con `referenciaTipo = RENOVACION`, usando claves idempotentes estables por fase para reservar, confirmar y activar en `MS-PRG`. La aprobación SHALL registrar cada fase en su intención durable y no SHALL crear la sucesora si falla la reserva, confirmación o activación. Las consultas de ventana, periodo siguiente y plan nuevo permanecen deshabilitadas por defecto hasta su aceptación.

#### Scenario: Reserva de renovación rechazada

- **GIVEN** que `MS-PRG` rechaza la reserva de renovación por falta de cupo o presupuesto
- **WHEN** coordinación intenta aprobar la renovación
- **THEN** `MS-BEC` no crea la beca sucesora ni transiciona la beca a `RENOVADA`
- **AND** conserva la solicitud en estado evaluable según el rechazo

#### Scenario: Contrato de renovación no confirmado

- **GIVEN** que las banderas de ventana, plan, periodo siguiente o liberación de cupo permanecen en `false`
- **WHEN** se intenta la aprobación o conclusión productiva
- **THEN** `MS-BEC` falla cerrado con `503 DEPENDENCIA_NO_DISPONIBLE`
- **AND** no habilita el contrato ni inventa datos oficiales

### Requirement: Conclusión por vencimiento de la ventana

Sin solicitud al vencer la ventana oficial y sin excepción de renovación tardía vigente, `MS-BEC` SHALL transicionar la beca `ACTIVA → CONCLUIDA` y encolar `BecaConcluidaPorVencimientoRenovacion`. La conclusión SHALL ser idempotente, no renovar automáticamente y no ejecutarse si existe solicitud o aprobación en curso.

#### Scenario: Vencimiento sin solicitud

- **GIVEN** una beca `ACTIVA` sin solicitud de renovación cuyo periodo siguiente venció su ventana sin excepción tardía
- **WHEN** se ejecuta la conciliación de vencimientos
- **THEN** la beca pasa a `CONCLUIDA`
- **AND** se encola `BecaConcluidaPorVencimientoRenovacion` una sola vez

#### Scenario: Excepción de renovación tardía vigente

- **GIVEN** que el programa informa `permiteRenovacionTardiaExcepcional = true`
- **WHEN** vence la ventana sin solicitud
- **THEN** `MS-BEC` no concluye la beca automáticamente

#### Scenario: Solicitud o aprobación en curso

- **GIVEN** una beca con solicitud de renovación existente o aprobación pendiente de reconciliación
- **WHEN** se intenta concluir por vencimiento
- **THEN** `MS-BEC` no concluye la beca ni libera su cupo

#### Scenario: Ejecución repetida del job de conclusión

- **GIVEN** una beca ya concluida por vencimiento
- **WHEN** el job de conclusión se ejecuta de nuevo
- **THEN** la operación no cambia el estado ni duplica eventos

### Requirement: Liberación de cupo ocupado al concluir

`MS-BEC` SHALL liberar el cupo ocupado en `MS-PRG` con una operación idempotente distinta de `/reservas/{id}/liberar`, usando `Idempotency-Key` estable por beca y periodo, cuerpo con `periodoAcademicoId` y `motivo = CONCLUSION_RENOVACION`, y acuse `200` coincidente con `liberacionId`, identidades, clave y `estado = LIBERADO`. Sin acuse coincidente, SHALL no concluir localmente.

#### Scenario: Acuse de liberación válido

- **GIVEN** una beca `ACTIVA` que debe concluir y `MS-PRG` confirma la liberación del cupo ocupado
- **WHEN** `MS-BEC` recibe el acuse con identidades, clave y estado coincidentes
- **THEN** registra la confirmación y concluye la beca en la transacción local
- **AND** encola `BecaConcluidaPorVencimientoRenovacion` después de la confirmación

#### Scenario: Acuse vacío, ambiguo o de otra beca

- **GIVEN** un `204`, un `409` o un `200` sin `liberacionId`, con otra beca o con `estado` distinto de `LIBERADO`
- **WHEN** `MS-BEC` intenta concluir la beca
- **THEN** falla cerrado y no concluye localmente
- **AND** no descuenta el cupo dos veces

#### Scenario: Movimiento contable de conclusión en MS-PRG

- **GIVEN** que la liberación de cupo registra `CONCLUSION_BECA` en MS-PRG
- **WHEN** MS-BEC concluye la beca con o sin solicitud vencida
- **THEN** publica `BECA_FINALIZADA` con el mismo eventId de la conclusión y no ordena otro descuento

### Requirement: Superficie HTTP, autorización y eventos de renovación

`MS-BEC` SHALL exponer `POST /api/v1/becas/{id}/renovaciones`, `POST /api/v1/renovaciones/{id}/evaluacion`, `GET /api/v1/renovaciones/{id}` y `GET /api/v1/becas/{id}/renovaciones` con paginación estricta, autorización de propietario o alcance y 2FA para evaluación. SHALL publicar por Outbox `RenovacionBecaSolicitada`, `RenovacionBecaAprobada`, `BecaActivadaNuevoPeriodo` y `BecaConcluidaPorVencimientoRenovacion` sin PII; aprobación y activación solo cuando exista sucesora con reserva confirmada.

#### Scenario: Solicitud y consulta de renovaciones

- **GIVEN** un becario propietario autenticado y una beca elegible
- **WHEN** solicita la renovación y consulta su solicitud
- **THEN** `MS-BEC` responde `201` al crear y `200` al consultar
- **AND** encola `RenovacionBecaSolicitada` sin PII

#### Scenario: Evaluación sin 2FA o sin alcance de programa

- **GIVEN** un coordinador sin evidencia 2FA o sin el programa en `programa_ids`
- **WHEN** intenta evaluar una renovación
- **THEN** `MS-BEC` responde `401 SEGUNDO_FACTOR_REQUERIDO` o `403 PERMISO_DENEGADO`
- **AND** no modifica la solicitud ni la beca

#### Scenario: Aprobación con reserva no confirmada

- **GIVEN** una evaluación de renovación cuya reserva aún no está confirmada y activada
- **WHEN** se intenta publicar la aprobación
- **THEN** `MS-BEC` no encola `RenovacionBecaAprobada` ni `BecaActivadaNuevoPeriodo`
- **AND** no crea una beca sucesora

### Requirement: Reconciliación durable de renovaciones

Los jobs de renovación y conclusión SHALL releer el estado actual, reanudar fases remotas pendientes con claves estables y ser idempotentes tras reinicios o caídas entre servicios. SHALL existir procesos de reconciliación para aprobaciones pendientes, vencimientos y descubrimiento paginado de becas activas.

#### Scenario: Reanudación de aprobación pendiente tras reinicio

- **GIVEN** una aprobación con la fase de reserva activada registrada pero sin commit local de la sucesora
- **WHEN** el servicio se reinicia y el job de reconciliación procesa la intención
- **THEN** reanuda desde la última fase confirmada sin repetir la reserva
- **AND** crea una única sucesora al completar la transacción local

#### Scenario: Descubrimiento paginado de becas activas

- **GIVEN** más becas activas que el tamaño de página configurado
- **WHEN** se ejecuta el job de descubrimiento de conclusiones
- **THEN** procesa todas las páginas sin duplicar evaluaciones ni conclusiones
