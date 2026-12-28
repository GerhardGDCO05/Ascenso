# Fundación servicio Specification

## Purpose

Establece una base ejecutable, segura y observable para el microservicio `MS-BEC`, de modo que los equipos puedan desplegarlo localmente, integrarlo con los demás microservicios y construir sobre él los flujos de otorgamiento, desembolsos y seguimiento académico sin duplicar infraestructura transversal.

## Requirements

### Requirement: Arranque y verificación de salud del servicio

El microservicio SHALL iniciar como una API .NET contenedorizada y exponer endpoints de salud separados para *liveness* y *readiness*. La verificación de *readiness* SHALL comprobar la conectividad con PostgreSQL y RabbitMQ, y SHALL fallar mientras una dependencia obligatoria no esté disponible.

#### Scenario: Servicio sano

- **WHEN** la API arranca con PostgreSQL y RabbitMQ disponibles y las migraciones aplicadas
- **THEN** el endpoint de *liveness* responde `200 Healthy`
- **AND** el endpoint de *readiness* responde `200 Healthy`

#### Scenario: Dependencia obligatoria caída

- **WHEN** PostgreSQL o RabbitMQ no están disponibles
- **THEN** el endpoint de *readiness* responde `503 Unhealthy` indicando la dependencia afectada
- **AND** el servicio no recibe tráfico del API Gateway

### Requirement: Aislamiento de la arquitectura hexagonal

La solución SHALL mantener cuatro capas con dependencias unidireccionales: `Domain` no SHALL referenciar Entity Framework Core, ASP.NET Core, MassTransit, Firebase ni Keycloak; `Application` SHALL depender solo de `Domain`; `Infrastructure` SHALL implementar los puertos definidos en `Domain` y `Application`; y `API` SHALL ser el único punto de composición y exposición HTTP.

#### Scenario: Verificación automática de dependencias

- **WHEN** se ejecutan las pruebas de arquitectura en el pipeline
- **THEN** cualquier referencia de `Domain` hacia un framework de infraestructura hace fallar la compilación o la prueba
- **AND** cualquier dependencia de `Application` hacia `Infrastructure` o `API` hace fallar la prueba

### Requirement: Persistencia aislada y migraciones reproducibles

El servicio SHALL persistir sus datos exclusivamente en la base PostgreSQL `ascenso_becas`, sin claves foráneas físicas hacia bases de otros microservicios. Toda entidad mutable SHALL registrar identificadores `UUIDv7`, marcas de tiempo UTC con `DateTimeOffset`, auditoría de creación/modificación y un token de concurrencia optimista. Las migraciones SHALL poder aplicarse desde cero y de forma idempotente en un entorno limpio.

#### Scenario: Base de datos vacía

- **WHEN** se ejecuta la migración inicial sobre una base `ascenso_becas` vacía
- **THEN** se crean las tablas del esquema `becas`, los índices y las tablas de Outbox/Inbox y Hangfire
- **AND** una segunda ejecución no produce errores ni duplica estructuras

#### Scenario: Conflicto de concurrencia optimista

- **WHEN** dos operaciones intentan modificar la misma fila con la misma versión
- **THEN** la segunda operación recibe `409 CONCURRENCY_CONFLICT`
- **AND** no se sobrescriben los cambios de la primera

### Requirement: Seguridad perimetral con Keycloak

Los endpoints públicos SHALL validar el JWT de Keycloak incluyendo vigencia, emisor, audiencia, firma y segundo factor cuando el rol lo exija. Los internos bajo `/internal/v1/...` SHALL exigir un Service Token, estar fuera del API Gateway público y rechazar peticiones sin autorización o con alcance insuficiente. `MS-BEC` SHALL consumir los claims `roles`, `postulante_id`, `programa_ids`, `acr` y `amr` con el mapeo acordado con `MS-PLT` e identidad y la audiencia propia de su cliente.

#### Scenario: Token válido con 2FA completado

- **WHEN** un coordinador con rol `COORDINADOR_PROGRAMA` presenta un JWT válido con el segundo factor completado y el programa en `programa_ids`
- **THEN** la API autoriza la operación conforme a su rol y alcance de programa

#### Scenario: Token sin segundo factor

- **WHEN** un usuario con rol que exige 2FA presenta un JWT sin el claim de segundo factor
- **THEN** la API responde `401 SEGUNDO_FACTOR_REQUERIDO`

#### Scenario: Claims multivaluados o ausentes

- **GIVEN** un token con `roles` o `programa_ids` en formato de valores repetidos, lista separada o arreglo JSON, o sin `postulante_id` para un becario
- **WHEN** la API evalúa la autorización de una operación de becario o coordinador
- **THEN** interpreta los claims multivaluados de forma equivalente y rechaza con `403 PERMISO_DENEGADO` cuando falta la identidad o el alcance requerido
- **AND** no concede acceso por un claim ausente o de audiencia distinta

#### Scenario: Llamada interna sin token de servicio

- **WHEN** un cliente intenta invocar `/internal/v1/...` sin un Service Token válido
- **THEN** la API responde `401` y no ejecuta la operación

### Requirement: Idempotencia de comandos y llamadas internas

Todo comando HTTP que cree o modifique estado SHALL aceptar `Idempotency-Key`: con el mismo payload SHALL devolver el resultado original sin duplicar efectos y con payload distinto SHALL responder `409 IDEMPOTENCY_KEY_REUTILIZADA`. Las llamadas salientes SHALL tener un máximo de 3 segundos y política *fail-closed*. Un cliente cuyo contrato externo no esté confirmado SHALL fallar cerrado con `503 DEPENDENCIA_NO_DISPONIBLE` sin mutar el estado local ni consumir OTP.

#### Scenario: Reintento con la misma clave

- **WHEN** un cliente reenvía una solicitud con la misma `Idempotency-Key` y el mismo payload
- **THEN** el servicio devuelve la misma respuesta que la primera ejecución
- **AND** no crea un segundo agregado ni publica un segundo evento

#### Scenario: Timeout de un servicio dependiente

- **WHEN** `MS-POS` o `MS-PRG` no responde dentro de 3 segundos durante una validación bloqueante
- **THEN** la operación se rechaza con `503 DEPENDENCIA_NO_DISPONIBLE`
- **AND** no se persiste un estado parcial

#### Scenario: Compuerta de contrato en falso

- **GIVEN** una operación que depende de un cliente cuya bandera de contrato confirmado está en `false`
- **WHEN** se invoca el comando productivo correspondiente
- **THEN** `MS-BEC` responde `503 DEPENDENCIA_NO_DISPONIBLE`
- **AND** no consume OTP, no escribe movimientos locales ni inventa datos oficiales del servicio externo

### Requirement: Publicación confiable de eventos informativos

Los eventos informativos de MS-BEC hacia `MS-AUD` y `MS-PLT` SHALL registrarse en la transacción local y publicarse de forma asíncrona con garantía *at-least-once*. El sobre SHALL incluir `eventId`, `occurredAt`, `correlationId`, `producer`, `aggregateId` y `aggregateVersion`, sin datos personales sensibles. La deduplicación por `eventId` corresponde al consumidor destinatario.

#### Scenario: Caída de RabbitMQ tras confirmar la transacción

- **WHEN** la transacción local confirma un cambio de estado pero RabbitMQ no está disponible
- **THEN** el evento permanece en Outbox y se publica cuando el broker se recupera
- **AND** el cambio de estado no se revierte

#### Scenario: Entrega duplicada de un evento

- **WHEN** el mismo `eventId` se recibe dos veces
- **THEN** el consumidor destinatario deduplica por `eventId`
- **AND** la segunda entrega se confirma sin repetir efectos de negocio

#### Scenario: Catálogo actualizado en MS-PRG

- **WHEN** MS-PRG actualiza programa, arancel o convenio
- **THEN** MS-BEC no consume eventos de catálogo ni mantiene tablas espejo
- **AND** sus nuevas emisiones consultan la configuración vigente por REST interno

### Requirement: Acción controlada en hitos de comunicación

Los hitos que pueden originar una notificación en `MS-PLT` SHALL incluir el
código controlado `accionEsperada` en el sobre. `NINGUNA` identifica un aviso
informativo. El texto, destinatario, canal y deduplicación del aviso pertenecen
a `MS-PLT`.

#### Scenario: Hito de notificación sin datos personales

- **WHEN** MS-BEC publica un hito de oferta, activación, compromiso, desembolso, suspensión, reanudación, reporte, renovación o pausa
- **THEN** el sobre conserva `eventId` y `correlationId` del hecho de dominio e incluye `accionEsperada`
- **AND** el mensaje no contiene correo, cuenta bancaria ni texto libre del motivo

### Requirement: Trabajos en segundo plano persistentes

Los temporizadores críticos SHALL ejecutarse en Hangfire con almacenamiento en PostgreSQL y cola `critical`, de modo que sobrevivan a reinicios. Antes de ejecutar una acción, cada job SHALL releer el estado actual de la base de datos y SHALL ser idempotente.

#### Scenario: Reinicio del contenedor durante un temporizador

- **WHEN** el servicio se reinicia mientras existe una oferta pendiente de expiración
- **THEN** Hangfire conserva el job programado y lo ejecuta después del reinicio
- **AND** el job no expira una oferta que ya fue aceptada, rechazada o anulada

### Requirement: Observabilidad y protección de datos en trazas

Cada solicitud SHALL propagar un `correlationId` y registrarlo en logs estructurados, trazas y eventos de integración. Los logs y trazas NO SHALL contener números de cuenta, códigos OTP, documentos de identidad ni datos socioeconómicos. El servicio SHALL exponer métricas de latencia, errores, jobs y estado del Outbox.

#### Scenario: Petición con correlationId entrante

- **WHEN** una petición llega con el encabezado `X-Correlation-Id`
- **THEN** todos los logs y eventos generados durante la petición conservan ese identificador

#### Scenario: Intento de registrar datos sensibles

- **WHEN** una operación incluye un código OTP o un número de cuenta
- **THEN** los logs y trazas los enmascaran o los omiten por completo

### Requirement: Almacenamiento local, emulador y cloud aislado

MS-BEC SHALL usar almacenamiento local por defecto y permitir seleccionar explícitamente Firebase Storage Emulator con bucket y host configurados, sin credenciales cloud. El modo cloud SHALL requerir configuración explícita de bucket e identidad externa; el repositorio y CI no SHALL conectar con proyectos reales.

#### Scenario: Desarrollo local sin conexión cloud

- **WHEN** el servicio arranca con la configuración local predeterminada
- **THEN** los archivos se guardan localmente sin credenciales cloud
- **AND** no se solicita acceso a Firebase ni a Google Cloud

#### Scenario: Desarrollo local con Firebase Storage Emulator

- **WHEN** el entorno selecciona Firebase, configura el bucket y el host del emulador, y no configura credenciales cloud
- **THEN** MS-BEC usa Firebase Storage Emulator para subir y eliminar objetos sin autenticación cloud
- **AND** conserva referencias `gs://` y devuelve una URL del emulador para la lectura autorizada
- **AND** no intenta firmar URLs cloud ni conectarse a Firebase real

#### Scenario: El emulador no está configurado

- **WHEN** el entorno selecciona Firebase sin configurar un host de emulador
- **THEN** MS-BEC sigue el modo cloud y exige una identidad utilizable
- **AND** no cambia automáticamente a almacenamiento local ni a un emulador implícito

#### Scenario: Cloud Storage seleccionado sin identidad

- **WHEN** el entorno selecciona Cloud Storage sin una identidad utilizable
- **THEN** MS-BEC informa el error de configuración y no cambia automáticamente de proveedor

#### Scenario: Proyecto sin acceso a Cloud Storage

- **WHEN** Cloud Storage está seleccionado pero el proyecto no tiene acceso al bucket
- **THEN** MS-BEC informa el error del proveedor y no cambia automáticamente al almacenamiento local

#### Scenario: Cloud Storage seleccionado con credenciales cloud

- **WHEN** el entorno selecciona Firebase con bucket e identidad cloud, y sin host de emulador
- **THEN** MS-BEC usa IAM para operar sobre el bucket
- **AND** devuelve URLs de lectura firmadas con vigencia máxima de 15 minutos después de autorizar la consulta

### Requirement: Acceso privado a Firebase Storage

El bucket SHALL rechazar operaciones directas de clientes Firebase; las operaciones del backend SHALL usar una identidad IAM autorizada y permisos mínimos.

#### Scenario: Cliente sin autorización intenta acceder al bucket

- **WHEN** un cliente Firebase intenta leer o escribir directamente un objeto
- **THEN** las reglas de Storage rechazan la operación

#### Scenario: Backend con identidad autorizada accede al objeto

- **WHEN** MS-BEC ejecuta una operación mediante su identidad IAM autorizada
- **THEN** Storage procesa la operación sin hacer público el bucket

### Requirement: Compuertas de configuración para contratos externos no aceptados

Las banderas `Clientes:Programas:*ContratoConfirmado` y `Clientes:Plataforma:PeriodoPorIdContratoConfirmado` SHALL permanecer en `false` por defecto en todos los entornos hasta que exista aceptación formal y verificación externa del contrato. Las integraciones sin bandera actual, como política de pausa y OTP, SHALL aplicar una compuerta equivalente de fallo cerrado. Ninguna prueba local, documentación o despliegue local SHALL activar esas banderas por sí solo.

#### Scenario: Arranque con configuración predeterminada

- **GIVEN** un entorno que no sobrescribe las banderas de contratos externos
- **WHEN** el servicio arranca y se invoca una operación dependiente de un contrato no aceptado
- **THEN** la bandera correspondiente está en `false` y la operación responde `503 DEPENDENCIA_NO_DISPONIBLE`
- **AND** las operaciones que tienen comportamiento desacoplado explícito, como la aceptación sin plan de desembolsos, conservan su flujo documentado

#### Scenario: Activación indebida de bandera sin evidencia

- **GIVEN** una propuesta de cambio que fija una bandera de contrato en `true`
- **WHEN** no existe registro de aceptación externa y prueba de contrato real del servicio propietario
- **THEN** la revisión rechaza la activación
- **AND** mantiene la bandera en `false` con la tarea de aceptación asociada abierta

#### Scenario: Integración OTP y política de pausa con fallo cerrado

- **GIVEN** que `MS-PLT` y `MS-PRG` aún no han aceptado la conciliación OTP ni la política de pausa con `MS-BEC`
- **WHEN** se invoca confirmación de desembolso, revocación, cambio de datos de pago o solicitud de pausa
- **THEN** la operación falla cerrado antes de consumir el OTP, persistir la pausa o cambiar la beca
- **AND** el error se distingue de un rechazo de negocio del proveedor

### Requirement: Contrato de claims y RBAC documentado y validado con MS-PLT e identidad

`MS-BEC` SHALL documentar en `docs/contratos/ms-bec/identidad-integraciones.md` las responsabilidades de `MS-PLT` y Keycloak sobre los claims `roles`, `postulante_id`, `programa_ids`, `acr` y `amr`, los seis roles internos sujetos a 2FA y los clientes y audiencias de cada microservicio. La validación SHALL incluir el enrolamiento TOTP por navegador, los usuarios futuros del entorno común y la revisión formal del equipo de plataforma; la verificación local de `MS-BEC` no SHALL sustituirla.

#### Scenario: Documentación de claims revisada por plataforma

- **GIVEN** el documento de identidad e integraciones de `MS-BEC`
- **WHEN** el responsable de identidad o `MS-PLT` revisa el mapeo de claims y roles
- **THEN** la revisión queda registrada con fecha, versión, responsable y resultado
- **AND** cualquier diferencia con el realm compartido genera una acción de corrección acordada

#### Scenario: Enrolamiento 2FA de usuarios futuros

- **GIVEN** un usuario nuevo del entorno común con un rol que exige 2FA
- **WHEN** se valida su enrolamiento TOTP por navegador y la emisión de tokens con `acr` o `amr`
- **THEN** `MS-BEC` reconoce la evidencia de segundo factor emitida por Keycloak según el mapeo acordado
- **AND** la validación conjunta con identidad queda registrada antes de cerrar la tarea

#### Scenario: Clientes y audiencias por microservicio

- **GIVEN** los clientes y audiencias configurados en el realm compartido
- **WHEN** un servicio invoca a otro con su token o Service Token
- **THEN** cada API valida la audiencia y los scopes que le corresponden
- **AND** una audiencia ajena o un cliente no confirmado se rechaza sin habilitar acceso por pruebas locales

### Requirement: Revisión formal de compuertas y contratos en la validación OpenSpec

Las tareas de cierre de `MS-BEC` SHALL incluir la revisión de las compuertas de configuración y de los contratos externos, con evidencia diferenciada de prueba local, contrato simulado y aceptación externa. Una tarea que dependa de un contrato no aceptado SHALL permanecer en `[ ]` y no SHALL declararse cerrada por compilación o suite local en verde.

#### Scenario: Tarea bloqueada por contrato sin aceptación

- **GIVEN** una tarea cuya compuerta de contrato externo sigue en `false`
- **WHEN** se ejecuta la verificación de cierre del cambio
- **THEN** la tarea permanece en `[ ]` con la dependencia externa indicada
- **AND** el resumen del cambio no declara cerrado el RF correspondiente

#### Scenario: Evidencia de aceptación completa

- **GIVEN** una aceptación externa registrada con fecha, responsable, versión y prueba de contrato real satisfactoria
- **WHEN** se evalúa la tarea de cierre correspondiente
- **THEN** la evidencia se adjunta a la tarea y se actualiza la matriz de evidencia
- **AND** solo entonces puede proponerse la activación de la bandera en un cambio explícito
