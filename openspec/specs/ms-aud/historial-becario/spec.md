# ms-aud/historial-becario Specification

## Purpose

Proyectar los hechos que publica `MS-BEC` en un historial inmutable y permitir que cada becario consulte su propia línea de tiempo (`RF-28`, `HU-28A`).

## Requirements

### Requirement: Proyección del historial desde MS-BEC

`MS-AUD` SHALL consumir `HechoHistorialBecario` del intercambio `Ascenso.Becas:HechoHistorialBecario` y guardar cada hecho en `audit.evento_historial_becario` con su `occurredAt` como fecha del hecho, una sola vez por `eventId`.

#### Scenario: Hecho nuevo

- **GIVEN** `MS-BEC` publica un `HechoHistorialBecario` válido con su propio tipo de mensaje
- **WHEN** `MS-AUD` lo recibe
- **THEN** se guarda un hecho con el postulante, la beca, la cadena, el periodo, los estados, el motivo controlado y la fecha `occurredAt`

#### Scenario: Reentrega del mismo hecho

- **GIVEN** un hecho ya proyectado
- **WHEN** llega de nuevo con el mismo `eventId`
- **THEN** la entrega se confirma sin crear otra fila

#### Scenario: Hecho incompleto

- **GIVEN** un `HechoHistorialBecario` sin `estadoNuevo` o sin un identificador obligatorio
- **WHEN** `MS-AUD` lo recibe
- **THEN** no se guarda, no se reintenta y pasa a la cola de error `ms-aud.historial-becario_error`

### Requirement: Historial inmutable

El historial del becario SHALL ser append-only: el motor de base de datos SHALL rechazar cualquier `UPDATE`, `DELETE` o `TRUNCATE` sobre `audit.evento_historial_becario`.

#### Scenario: Intento de alterar un hecho

- **GIVEN** un hecho guardado
- **WHEN** se ejecuta un `UPDATE` o `DELETE` directo sobre la tabla
- **THEN** PostgreSQL rechaza la operación

### Requirement: Línea de tiempo propia del becario

Un usuario autenticado con el permiso `historial:leer_propio` (asignado por defecto a `BECARIO`) y el claim `postulante_id` SHALL consultar su historial paginado, ordenado de forma descendente por fecha del hecho, mostrando el estado de cada hecho. El postulante consultado SHALL ser siempre el del token y la vista SHALL ser de solo lectura.

#### Scenario: Consulta del historial propio

- **GIVEN** un becario autenticado con varios hechos registrados
- **WHEN** consulta `GET /api/v1/historial/mi-historial`
- **THEN** recibe solo sus hechos, del más reciente al más antiguo, aunque envíe otro identificador en la URL

#### Scenario: Usuario sin rol de becario o sin postulante

- **GIVEN** un usuario sin el permiso `historial:leer_propio`, o sin el claim `postulante_id`
- **WHEN** consulta su historial
- **THEN** el acceso es denegado con `403`, y sin autenticación con `401`

#### Scenario: Intento de modificar el historial

- **GIVEN** un becario autenticado
- **WHEN** envía `DELETE` sobre su historial
- **THEN** la API responde `405`

### Requirement: Ficha completa de la persona

Un usuario con el permiso `historial:leer` (asignado por defecto a `COORDINADOR_PROGRAMA`, `ADMIN_FINANCIERO` y `DIRECCION`) SHALL consultar la ficha de cualquier postulante o becario con todas sus becas en cualquier programa y periodo, el último estado de cada beca y sus hechos paginados, opcionalmente filtrados por un periodo académico histórico.

#### Scenario: Consulta de la ficha

- **GIVEN** una persona con becas en distintos programas y periodos
- **WHEN** un coordinador consulta su ficha
- **THEN** recibe todas sus becas con su último estado y sus hechos del más reciente al más antiguo

#### Scenario: Selección de un periodo histórico

- **GIVEN** una persona con hechos en varios periodos
- **WHEN** el coordinador selecciona un periodo académico
- **THEN** los hechos se limitan a ese periodo y la ficha conserva todas las becas

#### Scenario: Usuario sin permiso

- **GIVEN** un becario con solo `historial:leer_propio`
- **WHEN** intenta consultar la ficha de otra persona
- **THEN** el acceso es denegado con `403`

### Requirement: Alerta de doble beneficio activo

La ficha SHALL incluir una alerta de conflicto por cada periodo académico en el que la persona tenga dos o más becas cuyo último estado sea `ACTIVA`.

#### Scenario: Dos becas activas en el mismo periodo

- **GIVEN** una persona con dos becas `ACTIVA` en el mismo periodo
- **WHEN** se consulta su ficha
- **THEN** la ficha indica conflicto de doble beneficio con el periodo, las becas y los programas involucrados

#### Scenario: Sin conflicto

- **GIVEN** una persona con una beca `ACTIVA` y otra `CONCLUIDA` en el mismo periodo
- **WHEN** se consulta su ficha
- **THEN** la ficha no muestra alerta

### Requirement: Búsqueda por programa o periodo

Un usuario con `historial:leer` SHALL buscar las becas de un programa y/o periodo académico con su último estado, paginadas. Una búsqueda sin programa ni periodo SHALL rechazarse con `400 CONSULTA_INVALIDA`.

#### Scenario: Búsqueda por programa

- **GIVEN** becas de varios programas
- **WHEN** finanzas busca por un programa
- **THEN** recibe solo las becas de ese programa con su último estado

#### Scenario: Búsqueda sin filtros

- **GIVEN** un usuario autorizado
- **WHEN** busca sin programa ni periodo
- **THEN** la consulta es rechazada con `400 CONSULTA_INVALIDA`

### Requirement: Constancia de la consulta administrativa

Cada consulta de la ficha o búsqueda SHALL registrarse antes de responder en `audit.registro_acceso_consulta` con el usuario del token, sus roles, la persona consultada y los filtros. La constancia SHALL ser inmutable en el motor de base de datos.

#### Scenario: Registro de la consulta

- **GIVEN** un coordinador autenticado
- **WHEN** consulta la ficha de una persona
- **THEN** queda una constancia con su identificador, sus roles, la persona consultada y la fecha

#### Scenario: Intento de borrar constancias

- **GIVEN** constancias registradas
- **WHEN** se ejecuta `DELETE` o `TRUNCATE` sobre la tabla
- **THEN** PostgreSQL rechaza la operación

### Requirement: Hitos de pausa en la línea de tiempo

`MS-AUD` SHALL proyectar `PausaBecaSolicitada`, `PausaBecaAprobada` y `BecaReactivadaTrasPausa` de `MS-BEC` como hechos con tipo de entidad `PAUSA_APLAZAMIENTO`, asociados al becario por el último hecho de la beca, una sola vez por `eventId`, sin texto libre y sin cambiar el estado vigente de la beca.

#### Scenario: Ciclo de una pausa

- **GIVEN** una beca con hechos en el historial
- **WHEN** `MS-BEC` publica la solicitud, la aprobación y la reactivación de su pausa
- **THEN** la línea de tiempo del becario muestra `SOLICITADA`, `APROBADA_ACTIVA` y `REACTIVADA` con el identificador de la pausa

#### Scenario: Reentrega del hito

- **GIVEN** un hito de pausa ya proyectado
- **WHEN** RabbitMQ lo entrega de nuevo con el mismo `eventId`
- **THEN** no se agrega otra fila

#### Scenario: Hito antes que los hechos de su beca

- **GIVEN** una beca sin hechos en el historial
- **WHEN** llega un hito de pausa
- **THEN** no se proyecta y la entrega se reintenta

#### Scenario: Estado vigente de la beca

- **GIVEN** una beca suspendida por una pausa aprobada
- **WHEN** la Fundación consulta la ficha del becario
- **THEN** el estado vigente de la beca es `SUSPENDIDA` y los hitos de pausa aparecen solo en la línea de tiempo

### Requirement: Hitos de seguimiento académico en la línea de tiempo

`MS-AUD` SHALL proyectar `ReporteAcademicoEntregado`, `EvaluacionPermanenciaRegistrada` y `ConsecuenciaPermanenciaAplicada` de `MS-BEC` como hechos con tipo de entidad `REPORTE_ACADEMICO` o `EVALUACION_PERMANENCIA`, asociados al becario por el último hecho de la beca, una sola vez por `eventId`, sin calificaciones ni texto libre y sin cambiar el estado vigente de la beca.

#### Scenario: Seguimiento de un periodo

- **GIVEN** una beca con hechos en el historial
- **WHEN** `MS-BEC` publica la entrega tardía del reporte, una evaluación que no cumple y la consecuencia aplicada
- **THEN** la línea de tiempo muestra `ENTREGADO` con motivo `ENTREGA_TARDIA`, `NO_CUMPLE_CONDICIONES` y `CONSECUENCIA_APLICADA`

#### Scenario: Reentrega del hito

- **GIVEN** un hito académico ya proyectado
- **WHEN** RabbitMQ lo entrega de nuevo con el mismo `eventId`
- **THEN** no se agrega otra fila

#### Scenario: Hito antes que los hechos de su beca

- **GIVEN** una beca sin hechos en el historial
- **WHEN** llega un hito académico
- **THEN** no se proyecta y la entrega se reintenta

#### Scenario: Llamado de atención

- **GIVEN** una beca `ACTIVA`
- **WHEN** se aplica un llamado de atención por permanencia
- **THEN** el hito aparece en la línea de tiempo y el estado vigente de la beca sigue `ACTIVA`
