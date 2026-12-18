# ms-plt/mensajeria-consultas Specification

## Purpose
TBD - created by archiving change rf32-1-int1-msplt. Update Purpose after archive.

## Requirements

### Requirement: Creación de consulta contextual vinculada a postulación o beca

El sistema SHALL permitir a un postulante o becario autenticado crear una `Consulta` asociada obligatoriamente a una entidad de tipo `POSTULACION` o `BECA` (`TipoReferenciaConsulta`), con `ReferenciaId`, `ProgramaId`, `Asunto` (no vacío, máximo 200 caracteres) y un `MensajeConsulta` inicial no vacío (máximo configurable, por defecto 2000 caracteres). La consulta SHALL iniciarse en estado `ABIERTA` y persistir la fecha de envío en UTC generada exclusivamente por el servidor (`TimeProvider`).

#### Scenario: Creación exitosa de una consulta sobre una postulación propia
- **GIVEN** un postulante autenticado que es titular de una postulación existente en un programa determinado
- **WHEN** envía `POST /api/v1/consultas` con `tipoReferencia = "POSTULACION"`, su `referenciaId`, `programaId`, un `asunto` válido y un `mensajeInicial` válido
- **THEN** el servidor persiste la `Consulta` en estado `ABIERTA` (con `postulacionId = referenciaId`, `becaId = null`, `version = 1`) junto con su primer `MensajeConsulta` inmutable en una única transacción
- **AND** responde `201 Created` con el detalle de la consulta y el mensaje inicial
- **AND** publica asíncronamente el evento `ConsultaCreada` sin PII socioeconómica para habilitar el aviso en segundo plano al equipo responsable.

#### Scenario: Creación exitosa de una consulta sobre una beca propia
- **GIVEN** un becario autenticado que es titular de una beca existente
- **WHEN** envía `POST /api/v1/consultas` con `tipoReferencia = "BECA"`, su `referenciaId`, `programaId`, `asunto` y `mensajeInicial` válidos
- **THEN** el servidor persiste la `Consulta` en estado `ABIERTA` (con `becaId = referenciaId`, `postulacionId = null`) y su `MensajeConsulta` inicial
- **AND** responde `201 Created`.

#### Scenario: Rechazo cuando el usuario no es titular de la postulación o beca referenciada
- **GIVEN** un usuario autenticado que intenta crear una consulta referenciando una `POSTULACION` o `BECA` perteneciente a otra persona (cuando el verificador de titularidad determina `esTitular = false`)
- **WHEN** envía `POST /api/v1/consultas`
- **THEN** el servidor rechaza la operación con `403 Forbidden` y código `ACCESO_CONSULTA_DENEGADO`
- **AND** no crea ningún registro ni emite eventos.

#### Scenario: Rechazo cuando la postulación o beca referenciada no existe o el servicio dueño no responde
- **GIVEN** un usuario autenticado que envía `POST /api/v1/consultas` con un `referenciaId` inexistente o cuando el servicio externo habilitado no responde
- **WHEN** se consulta al verificador de titularidad
- **THEN** si no existe, responde `404 Not Found` con código `REFERENCIA_CONSULTA_NO_ENCONTRADA`
- **AND** si el servicio externo falla o excede el timeout, responde fail-closed `503 Service Unavailable` con código `SERVICIO_REFERENCIAS_NO_DISPONIBLE`.

### Requirement: Control estricto de titularidad en REST y SignalR

El sistema SHALL validar en todos los endpoints REST de lectura/escritura y en el Hub de SignalR (`/hubs/consultas`) que el usuario autenticado sea el titular (`Consulta.UsuarioSolicitanteId == usuarioActual.UsuarioId`). Cualquier intento de acceso sobre una consulta de terceros SHALL ser rechazado con `403 Forbidden` (código `ACCESO_CONSULTA_DENEGADO`) en REST o `HubException` con código `ACCESO_CONSULTA_DENEGADO` en SignalR.

#### Scenario: Usuario distinto al titular intenta consultar o enviar mensaje por REST
- **GIVEN** una `Consulta` existente creada por el postulante A
- **WHEN** el postulante B autenticado invoca `GET /api/v1/consultas/{id}`, `GET /api/v1/consultas/{id}/mensajes` o `POST /api/v1/consultas/{id}/mensajes`
- **THEN** el servidor rechaza la petición con `403 Forbidden` y código `ACCESO_CONSULTA_DENEGADO`.

#### Scenario: Usuario distinto al titular intenta suscribirse o enviar mensaje por SignalR
- **GIVEN** una `Consulta` existente creada por el postulante A
- **WHEN** el postulante B autenticado se conecta a `/hubs/consultas` e invoca `UnirseAConsulta(consultaId)` o `EnviarMensaje(consultaId, contenido)`
- **THEN** el Hub rechaza la invocación lanzando `HubException` con código `ACCESO_CONSULTA_DENEGADO`
- **AND** no agrega al usuario al grupo de la consulta ni persiste ningún mensaje.

#### Scenario: Solicitud sin autenticación
- **GIVEN** un cliente sin token JWT válido
- **WHEN** invoca cualquier endpoint de `/api/v1/consultas` o intenta conectarse a `/hubs/consultas`
- **THEN** el servidor responde `401 Unauthorized`.

### Requirement: Envío de mensajes inmutables, persistencia previa y distribución en tiempo real

Al enviar un mensaje válido en una consulta en estado `ABIERTA` o `RESPONDIDA`, el sistema SHALL persistir el `MensajeConsulta` en PostgreSQL con `FechaEnvio` UTC del servidor **antes** de emitir el evento en tiempo real (`MensajeRecibido`) al grupo de SignalR `consulta:{consultaId}` y publicar asíncronamente `MensajeConsultaEnviado` para el aviso en segundo plano cuando el equipo responsable no esté conectado. Los mensajes SHALL ser inmutables (sin operaciones de edición ni eliminación).

#### Scenario: Envío de mensaje válido en consulta ABIERTA con entrega en tiempo real
- **GIVEN** una `Consulta` en estado `ABIERTA` cuyo titular está suscrito al grupo SignalR `consulta:{consultaId}`
- **WHEN** el titular envía un mensaje válido mediante `POST /api/v1/consultas/{id}/mensajes` o mediante `ConsultasHub.EnviarMensaje`
- **THEN** el mensaje se persiste primero en PostgreSQL con `FechaEnvio` UTC generada por `TimeProvider`, se actualiza `Consulta.FechaUltimoMensaje` y se incrementa `Consulta.Version`
- **AND** el Hub emite el evento `MensajeRecibido` a los suscriptores del grupo `consulta:{consultaId}` en orden cronológico
- **AND** se publica asíncronamente el evento `MensajeConsultaEnviado` indicando si existía personal del equipo conectado al hilo, sin bloquear la respuesta al titular.

#### Scenario: Fallo del aviso asíncrono en segundo plano no bloquea ni revierte el envío
- **GIVEN** una `Consulta` válida del titular y un fallo transitorio en el bus de mensajería para el aviso en segundo plano
- **WHEN** el titular envía un mensaje válido
- **THEN** el mensaje queda persistido en PostgreSQL y la operación responde exitosamente (`201 Created`) registrando el fallo en el log sin bloquear al usuario.

### Requirement: Transición automática de estado y bloqueo en consultas cerradas

El sistema SHALL transicionar automáticamente una `Consulta` de estado `RESPONDIDA` a `ABIERTA` cuando el titular envía un nuevo mensaje, emitiendo también la notificación en tiempo real `EstadoConsultaActualizado`. Una `Consulta` en estado `CERRADA` SHALL permanecer en modo solo lectura terminal y rechazar cualquier intento de envío.

#### Scenario: Mensaje del titular reabre el seguimiento desde RESPONDIDA hacia ABIERTA
- **GIVEN** una `Consulta` perteneciente al titular en estado `RESPONDIDA`
- **WHEN** el titular envía un mensaje válido
- **THEN** el estado de la consulta cambia automáticamente de `RESPONDIDA` a `ABIERTA` en la misma transacción en que se persiste el mensaje
- **AND** se emite `EstadoConsultaActualizado` y `MensajeRecibido` al grupo SignalR de la consulta.

#### Scenario: Bloqueo de envío cuando la consulta está en estado CERRADA
- **GIVEN** una `Consulta` perteneciente al titular en estado `CERRADA`
- **WHEN** el titular intenta enviar un mensaje por REST (`POST /api/v1/consultas/{id}/mensajes`) o por SignalR (`EnviarMensaje`)
- **THEN** el servidor rechaza la operación con `409 Conflict` y código `CONSULTA_CERRADA` (o `HubException` con `CONSULTA_CERRADA` en SignalR)
- **AND** no persiste ningún mensaje ni emite eventos en tiempo real ni de integración.

### Requirement: Validación estricta de contenido y sincronización incremental tras reconexión

El sistema SHALL rechazar cualquier mensaje vacío, solo espacios en blanco o que exceda la longitud máxima parametrizada (`LongitudMaximaMensaje`, por defecto 2000 caracteres) con `400 Bad Request` (`MENSAJE_CONSULTA_INVALIDO`) sin persistir datos ni emitir eventos. Además, SHALL proveer consultas paginadas de los hilos propios y un endpoint de sincronización incremental de mensajes posteriores a un punto conocido para recuperarse sin pérdidas tras desconexiones temporales.

#### Scenario: Rechazo de mensaje vacío o que excede la longitud máxima
- **GIVEN** una `Consulta` en estado `ABIERTA` del titular
- **WHEN** el titular envía un mensaje vacío (`""`, `"   "`) o con longitud mayor al límite configurado (`2001` caracteres)
- **THEN** el servidor responde `400 Bad Request` con código `MENSAJE_CONSULTA_INVALIDO`
- **AND** no persiste el mensaje ni emite eventos en tiempo real.

#### Scenario: Reconexión y sincronización de mensajes faltantes sin perder historial
- **GIVEN** una `Consulta` del titular con múltiples mensajes enviados en instantes sucesivos mientras el cliente estuvo desconectado
- **WHEN** el cliente consulta `GET /api/v1/consultas/{id}/mensajes?despuesDeMensajeId={ultimoMensajeConocidoId}` o `?despuesDeFechaUtc={ultimaFechaUtc}`
- **THEN** el servidor devuelve exclusivamente los mensajes posteriores al punto indicado en orden cronológico estricto (`FechaEnvio ASC, Id ASC`) sin duplicados ni omisiones.

#### Scenario: Listado paginado de mis consultas
- **GIVEN** un postulante o becario con varias consultas registradas
- **WHEN** solicita `GET /api/v1/consultas/mias?pagina=1&tamanoPagina=10` (con filtros opcionales `estado` y `tipoReferencia`)
- **THEN** el servidor devuelve únicamente las consultas donde `UsuarioSolicitanteId == usuarioActual.UsuarioId`, ordenadas por `FechaUltimoMensaje DESC`, con metadatos de paginación (`elementos`, `pagina`, `tamanoPagina`, `totalRegistros`, `totalPaginas`).
