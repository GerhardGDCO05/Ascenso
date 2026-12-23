# ms-beca/historial-integracion-auditoria Specification

## Purpose

Definir los criterios de verificación extremo a extremo entre `MS-BEC` y `MS-AUD` para cerrar **RF-18 (Historial de becas por persona)**: entrega real vía Outbox/RabbitMQ sin mensajes en colas de error, idempotencia por `eventId`, reconstrucción de la ficha e historial por persona, programa y periodo en `MS-AUD` y registro de constancias de acceso.

## Requirements

### Requirement: Proyección E2E de eventos de MS-BEC hacia MS-AUD sin errores

Los eventos `HechoHistorialBecario`, `DecisionAuditable` y `HechoReportable` publicados por `MS-BEC` mediante Outbox durante el ciclo de otorgamiento (`RF-15`, `RF-16`, `RF-17`) SHALL ser consumidos y proyectados por `MS-AUD` a través de RabbitMQ sin generar mensajes en las colas `ms-aud.historial-becario_error`, `ms-aud.registro-auditoria_error` ni `ms-aud.reporte-institucional_error`.

#### Scenario: Ciclo completo RF-15, RF-16 y RF-17 proyectado en MS-AUD

- **GIVEN** los servicios `ms-becas` (`api`) y `ms-aud` ejecutándose contra el mismo broker RabbitMQ y Keycloak
- **WHEN** se ejecutan emisión de oferta (`RF-15`), aceptación o rechazo (`RF-16`) y carga/aprobación de compromiso (`RF-17`) en `MS-BEC`
- **THEN** cada transición se proyecta en `audit.evento_historial_becario` de `MS-AUD` con su `postulanteEstudianteId`, `becaId`, `cadenaBecaId`, `programaBecaId`, `periodoAcademicoId` y `estadoNuevo`
- **AND** las colas de error `ms-aud.historial-becario_error`, `ms-aud.registro-auditoria_error` y `ms-aud.reporte-institucional_error` registran `0` mensajes.

### Requirement: Idempotencia E2E por eventId ante reentrega de HechoHistorialBecario

Ante la reentrega en RabbitMQ de un mensaje `HechoHistorialBecario` con un `eventId` ya proyectado, `MS-AUD` SHALL confirmar el mensaje sin insertar filas duplicadas en `audit.evento_historial_becario` ni enviarlo a la cola de error.

#### Scenario: Reentrega del mismo eventId no duplica filas en el historial

- **GIVEN** un `HechoHistorialBecario` emitido por `MS-BEC` y ya proyectado en `audit.evento_historial_becario`
- **WHEN** el mismo sobre con el mismo `eventId` se reenvía al intercambio `Ascenso.Becas:HechoHistorialBecario`
- **THEN** `MS-AUD` procesa y confirma el mensaje manteniendo exactamente una única fila para ese `eventId`
- **AND** la cola `ms-aud.historial-becario_error` permanece en `0` mensajes.

### Requirement: Consultas de RF-18 operativas en MS-AUD con constancia de acceso

Tras proyectar los hechos emitidos por `MS-BEC`, `MS-AUD` SHALL responder con los datos consistentes del historial en `GET /api/v1/historial/becarios/{postulanteId}`, `GET /api/v1/historial/becarios?programaId=&periodoId=` y `GET /api/v1/historial/mi-historial`, registrando la constancia inmutable de cada consulta administrativa en `audit.registro_acceso_consulta`.

#### Scenario: Consulta administrativa de ficha por persona y búsqueda por programa/periodo

- **GIVEN** hechos de otorgamiento y compromiso de una persona ya proyectados desde `MS-BEC`
- **WHEN** un usuario autorizado con permiso `historial:leer` consulta `GET /api/v1/historial/becarios/{postulanteId}` y `GET /api/v1/historial/becarios?programaId=&periodoId=`
- **THEN** la ficha retorna las becas de la persona agrupadas por `cadenaBecaId` con su último estado y hechos ordenados cronológicamente en orden descendente
- **AND** la búsqueda por programa y periodo retorna el estado vigente de las becas coincidentes
- **AND** ambas consultas quedan registradas en `audit.registro_acceso_consulta`.

#### Scenario: Consulta del historial propio del becario

- **GIVEN** hechos proyectados para un becario autenticado con permiso `historial:leer_propio` y claim `postulante_id`
- **WHEN** consulta `GET /api/v1/historial/mi-historial`
- **THEN** `MS-AUD` responde `200 OK` con únicamente la línea de tiempo paginada de ese becario en orden descendente.
