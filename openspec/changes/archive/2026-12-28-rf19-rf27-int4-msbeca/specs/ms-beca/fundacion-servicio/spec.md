# Spec Delta

## MODIFIED Requirements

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

## ADDED Requirements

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
