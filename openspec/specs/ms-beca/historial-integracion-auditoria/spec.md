# ms-beca/historial-integracion-auditoria Specification

## Purpose

Definir los criterios de verificación extremo a extremo entre `MS-BEC` y `MS-AUD` para cerrar **RF-18 (Historial de becas por persona)**: entrega real vía Outbox/RabbitMQ sin mensajes en colas de error, idempotencia por `eventId`, reconstrucción de la ficha e historial por persona, programa y periodo en `MS-AUD` y registro de constancias de acceso.

## Requirements

### Requirement: Proyección E2E de eventos de MS-BEC hacia MS-AUD sin errores

Los eventos `HechoHistorialBecario`, `DecisionAuditable`, `HechoReportable` y los hitos de comunicación publicados por `MS-BEC` mediante Outbox durante RF-15 a RF-27 SHALL ser consumidos y proyectados por `MS-AUD` vía RabbitMQ sin mensajes en `ms-aud.historial-becario_error`, `ms-aud.registro-auditoria_error` ni `ms-aud.reporte-institucional_error`.

#### Scenario: Ciclo completo RF-15, RF-16 y RF-17 proyectado en MS-AUD

- **GIVEN** los servicios `ms-becas` (`api`) y `ms-aud` ejecutándose contra el mismo broker RabbitMQ y Keycloak
- **WHEN** se ejecutan emisión de oferta (`RF-15`), aceptación o rechazo (`RF-16`) y carga/aprobación de compromiso (`RF-17`) en `MS-BEC`
- **THEN** cada transición se proyecta en `audit.evento_historial_becario` de `MS-AUD` con su `postulanteEstudianteId`, `becaId`, `cadenaBecaId`, `programaBecaId`, `periodoAcademicoId` y `estadoNuevo`
- **AND** las colas de error `ms-aud.historial-becario_error`, `ms-aud.registro-auditoria_error` y `ms-aud.reporte-institucional_error` registran `0` mensajes

#### Scenario: Transiciones de RF-19 a RF-27 proyectadas en MS-AUD

- **GIVEN** los servicios `ms-becas` y `ms-aud` conectados al mismo RabbitMQ real
- **WHEN** se ejecutan confirmaciones de pago, suspensión, reanudación, revocación, seguimiento académico, renovación, conclusión y pausa
- **THEN** cada transición se proyecta con su `eventId`, identidad de la beca y estado resultante en la tabla de `MS-AUD` que corresponda
- **AND** las tres colas de error de `MS-AUD` permanecen sin mensajes para todos esos eventos

### Requirement: Idempotencia E2E por eventId ante reentrega de HechoHistorialBecario

Ante la reentrega en RabbitMQ de un mensaje ya proyectado con el mismo `eventId`, `MS-AUD` SHALL confirmar el mensaje sin insertar filas duplicadas en `audit.evento_historial_becario`, `audit.registro_auditoria` ni `audit.reporte_institucional` y sin enviarlo a la cola de error. La idempotencia SHALL verificarse para todos los tipos de evento emitidos por `MS-BEC`.

#### Scenario: Reentrega del mismo eventId no duplica filas en el historial

- **GIVEN** un `HechoHistorialBecario` emitido por `MS-BEC` y ya proyectado en `audit.evento_historial_becario`
- **WHEN** el mismo sobre con el mismo `eventId` se reenvía al intercambio `Ascenso.Becas:HechoHistorialBecario`
- **THEN** `MS-AUD` procesa y confirma el mensaje manteniendo exactamente una única fila para ese `eventId`
- **AND** la cola `ms-aud.historial-becario_error` permanece en `0` mensajes

#### Scenario: Reentrega de decisión, hecho reportable y notificación

- **GIVEN** un `DecisionAuditable`, un `HechoReportable` y un hito de comunicación ya procesados por sus consumidores reales
- **WHEN** cada sobre se reenvía con su mismo `eventId`
- **THEN** `MS-AUD` y `MS-PLT` confirman los duplicados sin filas, correos o plazos adicionales
- **AND** las colas de error no reciben los duplicados

### Requirement: Consultas de RF-18 operativas en MS-AUD con constancia de acceso

Tras proyectar los hechos emitidos por `MS-BEC` durante RF-15 a RF-27, `MS-AUD` SHALL responder con los datos consistentes del historial en `GET /api/v1/historial/becarios/{postulanteId}`, `GET /api/v1/historial/becarios?programaId=&periodoId=` y `GET /api/v1/historial/mi-historial`, registrando la constancia inmutable de cada consulta administrativa en `audit.registro_acceso_consulta`.

#### Scenario: Consulta administrativa de ficha por persona y búsqueda por programa/periodo

- **GIVEN** hechos de otorgamiento, compromiso, desembolsos y ciclo de vida ya proyectados desde `MS-BEC`
- **WHEN** un usuario autorizado con permiso `historial:leer` consulta `GET /api/v1/historial/becarios/{postulanteId}` y `GET /api/v1/historial/becarios?programaId=&periodoId=`
- **THEN** la ficha retorna las becas de la persona agrupadas por `cadenaBecaId` con su último estado y hechos ordenados cronológicamente en orden descendente
- **AND** la búsqueda por programa y periodo retorna el estado vigente de las becas coincidentes
- **AND** ambas consultas quedan registradas en `audit.registro_acceso_consulta`

#### Scenario: Consulta del historial propio del becario

- **GIVEN** hechos proyectados para un becario autenticado con permiso `historial:leer_propio` y claim `postulante_id`
- **WHEN** consulta `GET /api/v1/historial/mi-historial`
- **THEN** `MS-AUD` responde `200 OK` con únicamente la línea de tiempo paginada de ese becario en orden descendente

### Requirement: Cobertura completa de DecisionAuditable en el ciclo de vida

`MS-BEC` SHALL emitir `DecisionAuditable` por Outbox para `OTORGAMIENTO`, `ACTIVACION`, `CIERRE_OFERTA`, `SUSPENSION`, `REANUDACION`, `REVOCACION` y `RENOVACION` con actor, motivo, resultado, recurso afectado y `correlationId`. Cada decisión SHALL usar un `eventId` estable del hecho de dominio y no SHALL publicarse si la transacción local revierte.

#### Scenario: Suspensión, reanudación y revocación con decisión auditable

- **GIVEN** una beca con transición confirmada de suspensión, reanudación o revocación
- **WHEN** `MS-BEC` confirma la transacción local
- **THEN** el Outbox contiene un `DecisionAuditable` con el tipo de decisión correcto, actor, motivo y estado resultante
- **AND** `MS-AUD` lo proyecta sin errores con el mismo `eventId`

#### Scenario: Renovación aprobada genera decisión y hechos de ciclo

- **GIVEN** una renovación aprobada que crea la beca sucesora
- **WHEN** se confirma la transacción local
- **THEN** se encola `DecisionAuditable` de tipo `RENOVACION` asociado a la solicitud y a la beca sucesora
- **AND** no se emite `RENOVACION` si la reserva o la sucesora fallan antes del commit

### Requirement: Cobertura completa de HechoReportable de negocio

`MS-BEC` SHALL emitir `HechoReportable` por Outbox para `BECA_ACTIVADA`, `BECA_FINALIZADA`, `DESEMBOLSO_CONFIRMADO` y `RESULTADO_ACADEMICO_REGISTRADO`. Los hechos SHALL incluir programa, periodo, beca o cadena y resultado agregado sin identidad civil ni notas individuales, con promedio solo en el resultado académico, y SHALL compartir el `eventId` del hecho de dominio para deduplicación.

#### Scenario: Incidencia anterior a la confirmación

- **WHEN** una cuota en EN_PROCESO pasa a FALLIDO o DEVUELTO
- **THEN** MS-BEC no publica `DESEMBOLSO_REVERTIDO` ni descuenta importe ejecutado, conforme a RN-BEC-04

#### Scenario: Desembolso confirmado reportable

- **GIVEN** una cuota confirmada en `MS-BEC`
- **WHEN** se confirma la transacción local
- **THEN** se encola `HechoReportable` con tipo `DESEMBOLSO_CONFIRMADO`
- **AND** el payload contiene monto, programa, periodo y referencias sin datos bancarios ni personales

#### Scenario: Resultado académico y cierre de beca reportables

- **GIVEN** un reporte académico entregado con promedio o una beca concluida o revocada
- **WHEN** se confirma la transacción local
- **THEN** se encola `HechoReportable` con tipo `RESULTADO_ACADEMICO_REGISTRADO` o `BECA_FINALIZADA`
- **AND** `MS-AUD` lo proyecta para reportes institucionales sin errores

#### Scenario: Rollback local no deja hechos publicados

- **GIVEN** un comando que escribe eventos de historial o reporte en el Outbox dentro de su transacción
- **WHEN** la transacción local revierte por un fallo posterior
- **THEN** ningún evento de esa operación queda disponible para despacho
- **AND** no se publica un hecho de una transición no confirmada

### Requirement: Evidencia real de integración y distinción de niveles de prueba

El cierre de la integración con `MS-AUD` SHALL exigir una ejecución E2E reproducible con `MS-BEC`, RabbitMQ y `MS-AUD` reales, con inventario de eventos publicados, proyectados y colas de error en `0`. Las pruebas locales, con dobles o con WireMock SHALL documentarse como tales y no SHALL declarar aceptado el contrato de `MS-AUD` ni habilitar banderas por sí solas.

#### Scenario: Evidencia E2E reproducible

- **GIVEN** los artefactos y servicios reales desplegados en el entorno de integración
- **WHEN** se ejecuta el recorrido de RF-15 a RF-27 y se recolectan eventos, proyecciones y colas de error
- **THEN** la evidencia registra fecha, versión, `eventId` publicados y proyectados, y `0` mensajes en colas de error
- **AND** la evidencia se adjunta a la tarea de cierre correspondiente

#### Scenario: Prueba local no se presenta como E2E

- **GIVEN** una prueba de `MS-BEC` ejecutada con WireMock o dobles
- **WHEN** se documenta el resultado de la integración
- **THEN** se etiqueta explícitamente como prueba local o de contrato simulado
- **AND** la aceptación formal de `MS-AUD` permanece pendiente hasta la ejecución real
