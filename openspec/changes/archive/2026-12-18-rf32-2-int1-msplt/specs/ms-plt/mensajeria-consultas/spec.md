# Especificación: Bandeja de Seguimiento, Respuesta en Tiempo Real y Cierre de Consultas — Lado Fundación (`RF-32` / HU 32.2)

## ADDED Requirements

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
