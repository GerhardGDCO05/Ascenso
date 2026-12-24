# frontend/mensajeria-consultas Specification

## Purpose
TBD - created by archiving change pantallas-mensajeria-int1-frontend. Update Purpose after archive.

## Requirements

### Requirement: Canal de Tiempo Real Seguro mediante BFF y Reconexión Resiliente
El sistema SHALL establecer un canal de mensajería en tiempo real entre el navegador y `MS-PLT` obteniendo el token de acceso únicamente a través del Route Handler BFF `GET /api/realtime/token`, con reconexión automática y sincronización REST incremental ante desconexiones.

#### Scenario: Entrega de token únicamente a sesiones autenticadas
- **WHEN** un cliente solicita `GET /api/realtime/token`
- **THEN** el servidor lee el token desde la sesión protegida mediante `getToken()` y devuelve el token con cabecera `Cache-Control: no-store` cuando la sesión es válida
- **AND** responde `401 Unauthorized` cuando no existe sesión activa o el token falló su renovación

#### Scenario: Reconexión automática y sincronización incremental de mensajes
- **WHEN** la conexión en tiempo real se interrumpe y posteriormente se restablece con una consulta seleccionada
- **THEN** el frontend vuelve a unirse al grupo de la consulta activa
- **AND** invoca `GET /api/v1/consultas/{consultaId}/mensajes` con `despuesDeFechaUtc` y `despuesDeMensajeId` para recuperar mensajes faltantes sin duplicarlos

#### Scenario: Respaldo REST cuando el canal en tiempo real no está disponible
- **WHEN** el usuario envía un mensaje o respuesta mientras el canal en tiempo real está caído
- **THEN** el frontend envía la operación mediante el proxy BFF REST correspondiente (`POST /api/v1/consultas/{id}/mensajes` o `POST /api/v1/equipo/consultas/{id}/respuestas`)
- **AND** mantiene un indicador de estado de conexión comprensible sin exponer jerga técnica

### Requirement: Navegación, Protección de Ruta y Detección de Modo en `/consultas`
El sistema MUST proteger `/consultas` para exigir sesión autenticada, mostrar el enlace **Consultas** en la barra superior según el perfil del usuario y seleccionar automáticamente entre Modo Equipo y Modo Postulante/Becario.

#### Scenario: Acceso a Consultas desde el Portal del Postulante o Becario
- **WHEN** una sesión con rol externo (`POSTULANTE` o `BECARIO`) sin permisos de atención de equipo navega a la aplicación
- **THEN** la barra superior muestra el ítem **Consultas** apuntando a `/consultas`
- **AND** la pantalla opera en Modo Postulante/Becario consumiendo los endpoints de titularidad propia

#### Scenario: Acceso a Consultas desde el Equipo de la Fundación
- **WHEN** una sesión interna cuenta con `mensajeria:atender_postulaciones` o `mensajeria:atender_becas`
- **THEN** la barra superior muestra el ítem **Consultas** apuntando a `/consultas`
- **AND** la pantalla opera en Modo Equipo consumiendo la bandeja institucional con control de permisos y segundo factor

#### Scenario: Usuario interno sin permisos de mensajería
- **WHEN** un usuario interno sin permisos de atención de mensajería ni rol externo intenta acceder a `/consultas`
- **THEN** la vista muestra un aviso claro de acceso restringido en lenguaje de negocio sin exponer nombres internos de permisos

### Requirement: Bandeja y Creación de Consultas Contextuales en Modo Postulante o Becario
El postulante o becario SHALL poder listar sus consultas filtradas por estado y tipo, crear nuevas consultas seleccionando su postulación o beca sin escribir UUIDs, enviar mensajes en tiempo real y acceder directamente desde el detalle de su postulación.

#### Scenario: Creación de nueva consulta sin identificadores UUID manuales
- **WHEN** el usuario abre el modal **Nueva consulta** (o llega desde `/mis-postulaciones/[id]` con el expediente preseleccionado)
- **THEN** selecciona el tipo (**Postulación** o **Beca**) y elige el expediente desde la lista de sus registros reales identificados por código y nombre legible
- **AND** el formulario validado con `noValidate` exige asunto (máx. 200 caracteres) y mensaje inicial (máx. 2.000 caracteres) explicando cualquier error en español

#### Scenario: Envío de mensaje sobre una consulta respondida
- **WHEN** el titular envía un nuevo mensaje en una consulta en estado **Respondida**
- **THEN** el mensaje aparece en tiempo real en la conversación y el estado visible se actualiza a **Abierta** tanto en la cabecera como en la bandeja

#### Scenario: Visualización de consulta cerrada en solo lectura
- **WHEN** el titular selecciona una consulta en estado **Cerrada**
- **THEN** la interfaz muestra un banner superior indicando que la conversación está cerrada y en modo solo lectura
- **AND** oculta o deshabilita el campo de envío de mensajes sin mostrar notas internas del equipo

### Requirement: Bandeja, Respuesta en Tiempo Real y Cierre en Modo Equipo
El equipo autorizado MUST poder filtrar la bandeja de consultas por estado, tipo y programa, navegar al expediente asociado, responder en vivo con control de concurrencia y cerrar consultas definitivamente con confirmación previa y nota interna opcional.

#### Scenario: Filtrado de bandeja y enlace contextual al expediente
- **WHEN** un operador del equipo filtra por estado, tipo (**Postulación** o **Beca**) o nombre de programa (catálogo de programas)
- **THEN** el frontend consulta `GET /api/v1/equipo/consultas` mediante el proxy BFF y muestra el nombre del solicitante, asunto, programa legible, fecha del último mensaje y estado
- **AND** el encabezado del hilo activo incluye un enlace contextual **Ver expediente** hacia `/postulaciones/{id}` o `/becas/{id}`

#### Scenario: Respuesta en vivo con control de concurrencia optimista
- **WHEN** el operador envía una respuesta sobre una consulta abierta o respondida
- **THEN** el frontend envía `versionEsperada` junto con el contenido del mensaje y actualiza la versión local al recibir confirmación o evento de actualización
- **AND** ante un conflicto de concurrencia (`409` / `CONCURRENCY_CONFLICT`) muestra una alerta humanizada con botón **Actualizar conversación**

#### Scenario: Cierre definitivo con confirmación y nota interna opcional
- **WHEN** el operador selecciona **Cerrar consulta** y confirma en el modal (con una nota interna opcional de hasta 500 caracteres)
- **THEN** el frontend envía `versionEsperada` y `notaInterna`, actualiza el estado a **Cerrada** en cabecera y bandeja y muestra un banner superior de solo lectura junto con la nota interna visible únicamente para el equipo

### Requirement: Lenguaje Ubicuo y Humanización de Errores en Mensajería
La interfaz de `/consultas` SHALL cumplir el lenguaje ubicuo del proyecto ocultando identificadores UUID, estados en mayúsculas crudas, códigos de error internos y términos técnicos de infraestructura.

#### Scenario: Presentación de errores del servidor o del canal en tiempo real
- **WHEN** ocurre un error de dominio, validación, autorización, verificación en dos pasos o concurrencia al consultar, enviar o cerrar
- **THEN** el frontend traduce el error mediante `humanizarErrorServidor` y lo renderiza con `<ProblemAlert ocultarMetadatosTecnicos />`
- **AND** no expone `SignalR`, `Hub`, `WebSocket`, `Keycloak`, `TOTP`, `MS-PLT`, `UUID` ni códigos `SNAKE_CASE` en textos visibles
