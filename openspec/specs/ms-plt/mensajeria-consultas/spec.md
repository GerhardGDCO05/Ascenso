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

### Requirement: Bandeja filtrable de consultas con PBAC, 2FA y alcance por programa

El sistema SHALL exponer `GET /api/v1/equipo/consultas` y `GET /api/v1/equipo/consultas/{consultaId}` exigiendo autenticación con 2FA activo (`401 SEGUNDO_FACTOR_REQUERIDO`) y permisos PBAC oficiales (`mensajeria:atender_postulaciones` o `mensajeria:atender_becas`). El sistema SHALL filtrar la visibilidad según los tipos autorizados y el claim `programa_ids`, ordenando por `FechaUltimoMensaje DESC` con nombre del remitente opcional y enlace directo a la entidad asociada.

#### Scenario: Coordinador con 2FA filtra la bandeja por estado y programa dentro de su alcance
- **GIVEN** un `COORDINADOR_PROGRAMA` autenticado con 2FA, permisos `mensajeria:atender_postulaciones` y `mensajeria:atender_becas`, y alcance `programa_ids = [P1]`
- **WHEN** consulta `GET /api/v1/equipo/consultas?estado=ABIERTA&programaId=P1`
- **THEN** el servidor responde `200 OK` con únicamente las consultas en estado `ABIERTA` del programa `P1`, ordenadas por `FechaUltimoMensaje DESC`
- **AND** cada elemento incluye `urlEntidadAsociada` hacia la postulación o beca correspondiente y el nombre del solicitante si está registrado.

#### Scenario: Administrador Financiero con permiso de becas solo visualiza consultas de BECA
- **GIVEN** un `ADMIN_FINANCIERO` autenticado con 2FA y únicamente el permiso `mensajeria:atender_becas` (sin `mensajeria:atender_postulaciones`)
- **WHEN** consulta `GET /api/v1/equipo/consultas`
- **THEN** el servidor retorna únicamente consultas con `tipoReferencia = "BECA"`
- **AND** si intenta abrir una consulta de tipo `POSTULACION` (`GET /api/v1/equipo/consultas/{id}`), responde `403 Forbidden` con código `ACCESO_CONSULTA_DENEGADO`.

#### Scenario: Miembro de comité evaluador o coordinador fuera de alcance es rechazado con 403 y sin 2FA con 401
- **GIVEN** un `MIEMBRO_COMITE` sin permisos de mensajería, un coordinador intentando acceder a una consulta de un programa fuera de su `programa_ids`, o un operador autorizado sin evidencia de 2FA en el JWT
- **WHEN** invocan `GET /api/v1/equipo/consultas`, `GET /api/v1/equipo/consultas/{id}`, `POST /api/v1/equipo/consultas/{id}/respuestas`, `POST /api/v1/equipo/consultas/{id}/cerrar` o los métodos de equipo en `/hubs/consultas`
- **THEN** el evaluador y el coordinador fuera de alcance reciben `403 Forbidden` (`ACCESO_CONSULTA_DENEGADO` en detalle/acción o denegación de política)
- **AND** el operador sin 2FA recibe `401 Unauthorized` con código `SEGUNDO_FACTOR_REQUERIDO` (o `HubException("SEGUNDO_FACTOR_REQUERIDO")` en SignalR).

### Requirement: Respuesta del equipo en tiempo real y transición automática a RESPONDIDA

Cuando un operador autorizado con 2FA y alcance válido envía una respuesta válida sobre una `Consulta` en estado `ABIERTA` o `RESPONDIDA`, el sistema SHALL persistir el `MensajeConsulta` inmutable con marca de tiempo UTC del servidor (`TimeProvider`), asignar `CoordinadorAsignadoId` si estaba vacío, transicionar a `RESPONDIDA` incrementando `Version` en la misma transacción y difundir en tiempo real por SignalR al grupo `consulta:{consultaId}`.

#### Scenario: Respuesta válida del equipo en consulta ABIERTA actualiza a RESPONDIDA y difunde en tiempo real
- **GIVEN** una `Consulta` en estado `ABIERTA` con el postulante titular y un segundo operador suscritos al grupo SignalR `consulta:{consultaId}`
- **WHEN** un operador autorizado con 2FA envía una respuesta válida por REST (`POST /api/v1/equipo/consultas/{id}/respuestas`) o por SignalR (`ResponderComoEquipo`)
- **THEN** el servidor persiste el mensaje inmutable y cambia el estado de la consulta a `RESPONDIDA` en la misma transacción antes de emitir por SignalR
- **AND** tanto el postulante como el segundo operador reciben en tiempo real `EstadoConsultaActualizado` (`ABIERTA → RESPONDIDA`) y `MensajeRecibido`.

#### Scenario: Rechazo de respuesta en consulta cerrada o contenido inválido
- **GIVEN** una `Consulta` en estado `CERRADA` o una solicitud con contenido vacío / superior a `LongitudMaximaMensaje`
- **WHEN** un operador autorizado intenta responder
- **THEN** si está cerrada, el servidor responde `409 Conflict` (`CONSULTA_CERRADA`) sin persistir ni emitir eventos
- **AND** si el contenido es inválido, responde `400 Bad Request` (`MENSAJE_CONSULTA_INVALIDO`) sin persistir ni emitir eventos.

### Requirement: Cierre inmutable de consulta y modo solo lectura

Un operador autorizado con 2FA y alcance válido SHALL poder cerrar una `Consulta` en estado `ABIERTA` o `RESPONDIDA`, registrando inmutablemente `UsuarioCierreId`, `FechaCierreUtc` y opcionalmente una `NotaInternaCierre` (máximo 500 caracteres, oculta al postulante/becario). El cierre SHALL pasar el hilo a `CERRADA` (solo lectura terminal), difundir `EstadoConsultaActualizado` por SignalR y publicar `ConsultaCerrada` para auditoría.

#### Scenario: Cierre exitoso de consulta con nota interna y difusión en tiempo real
- **GIVEN** una `Consulta` en estado `ABIERTA` o `RESPONDIDA` con `Version = 2`
- **WHEN** un operador autorizado con 2FA ejecuta `POST /api/v1/equipo/consultas/{id}/cerrar` con `versionEsperada = 2` y una `notaInterna` válida (`<= 500` caracteres)
- **THEN** la consulta pasa a `CERRADA` (`Version = 3`), registra `usuarioCierreId`, `fechaCierreUtc` y `notaInternaCierre`
- **AND** los clientes conectados al grupo SignalR reciben `EstadoConsultaActualizado` con `estadoActual = "CERRADA"`
- **AND** se publica asíncronamente `ConsultaCerrada` sin exponer PII ni la nota interna
- **AND** la vista del postulante (`GET /api/v1/consultas/{id}`) no expone `notaInternaCierre` y cualquier nuevo intento de envío es rechazado con `409 CONSULTA_CERRADA`.

### Requirement: Control de concurrencia optimista entre operadores

El sistema SHALL validar el token de concurrencia optimista `Version` (`C1`) tanto mediante `versionEsperada` explícita en la solicitud como mediante el token de concurrencia en PostgreSQL al responder o cerrar una consulta. Ante una versión desactualizada o edición simultánea por dos operadores, el servidor SHALL procesar únicamente la primera transacción y rechazar la segunda con `409 Conflict` y código `CONCURRENCY_CONFLICT` sin corromper datos ni emitir eventos duplicados.

#### Scenario: Dos operadores intentan cerrar o responder simultáneamente con la misma versión
- **GIVEN** una `Consulta` en estado `ABIERTA` con `Version = 1` consultada simultáneamente por el Operador A y el Operador B
- **WHEN** el Operador A cierra la consulta con `versionEsperada = 1` (avanzando a `Version = 2`) y el Operador B intenta cerrarla o responderla con `versionEsperada = 1`
- **THEN** la operación del Operador A tiene éxito
- **AND** la operación del Operador B es rechazada con `409 Conflict` y código `CONCURRENCY_CONFLICT` (o `HubException("CONCURRENCY_CONFLICT")` en SignalR).

### Requirement: Notificación por correo en segundo plano sin PII cuando el destinatario está desconectado

Cuando un operador autorizado responde una consulta y el titular no está conectado al grupo SignalR de esa consulta, `MS-PLT` SHALL despachar en segundo plano (post-commit y sin bloquear la respuesta) un correo electrónico genérico con el enlace al portal (`urlConsulta`), sin incluir datos socioeconómicos ni texto confidencial. Si el titular está conectado al hilo, el sistema SHALL omitir el correo offline.

#### Scenario: Postulante desconectado recibe correo genérico con enlace al portal sin PII
- **GIVEN** una `Consulta` cuyo postulante titular no está conectado al grupo SignalR `consulta:{consultaId}`
- **WHEN** un operador autorizado envía una respuesta válida
- **THEN** tras confirmar la transacción en PostgreSQL, el sistema despacha el aviso offline por correo con el enlace al portal (`/consultas/{consultaId}`) y sin incluir datos socioeconómicos ni el texto de la respuesta en el cuerpo del correo
- **AND** un fallo transitorio del servicio de correo no revierte el mensaje persistido ni bloquea la respuesta al operador.

#### Scenario: Postulante conectado al hilo no dispara correo offline redundante
- **GIVEN** una `Consulta` cuyo postulante titular está actualmente conectado al grupo SignalR `consulta:{consultaId}`
- **WHEN** un operador autorizado envía una respuesta válida
- **THEN** el postulante recibe el mensaje en tiempo real por SignalR y el sistema no despacha correo offline redundante.
