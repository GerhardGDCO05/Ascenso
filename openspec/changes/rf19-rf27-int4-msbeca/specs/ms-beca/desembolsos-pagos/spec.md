# Spec Delta

## MODIFIED Requirements

### Requirement: Códigos operativos de desembolsos

`EstadoDesembolso` SHALL usar literalmente los siete códigos de la Tabla 3.3 del DDD: `PROGRAMADO`, `EN_PROCESO`, `PAGADO_CONFIRMADO`, `FALLIDO`, `DEVUELTO`, `SUSPENDIDO` y `CANCELADO`. Los demás enums SHALL usar los códigos locales publicados en la API y la documentación, y su compatibilidad con los consumidores SHALL validarse antes de cerrar el contrato.

#### Scenario: Códigos propios todavía no publicados

- **WHEN** se serializan `MetodoPago`, `EstadoPlanDesembolso`, `EstadoDatosPago`, `TipoIncidenciaDesembolso` o `EstadoIncidencia`
- **THEN** se usan `TRANSFERENCIA_BANCARIA` para el método; `PROGRAMADO`, `SUSPENDIDO`, `COMPLETADO`, `CANCELADO` para el plan; `ACTIVO`, `REEMPLAZADO` para los datos; `FALLO_BANCARIO`, `DEVOLUCION_BANCARIA` para el tipo de incidencia; y `ABIERTA`, `RESUELTA` para la incidencia
- **AND** sus contratos externos permanecen pendientes de revisión

#### Scenario: Códigos locales publicados pendientes de aceptación

- **WHEN** se serializan los ocho enums de desembolsos en la API o la documentación del contrato
- **THEN** se usan los códigos publicados: `MENSUAL`/`SEMESTRAL`, `BECARIO`/`INSTITUCION`, `TRANSFERENCIA_BANCARIA`, `PROGRAMADO`/`SUSPENDIDO`/`COMPLETADO`/`CANCELADO`, `ACTIVO`/`REEMPLAZADO`, los siete códigos de `EstadoDesembolso`, `FALLO_BANCARIO`/`DEVOLUCION_BANCARIA` y `ABIERTA`/`RESUELTA`
- **AND** la revisión y aceptación de esos códigos por los consumidores permanece registrada como deuda de contrato hasta recibir su validación

### Requirement: Consumo OTP vinculado a la operación

La confirmación de una cuota y el cambio de datos bancarios SHALL consumir un OTP de `MS-PLT` vinculado a `usuarioId`, `operacion`, `recursoTipo`, `recursoId` y `huellaPayload`, con clave idempotente de la autorización. `MS-BEC` SHALL bloquear la fila de `Beca` antes de confirmar y solo registrar el cambio con recibo conciliable; un OTP expirado o bloqueado SHALL impedirlo y un `401`/`403` S2S será dependencia no disponible.

#### Scenario: Revocación obtiene primero el bloqueo

- **WHEN** una transacción de revocación bloquea y revoca la beca antes de la confirmación concurrente
- **THEN** la confirmación espera el bloqueo y, al recibir el estado revocado, no consume el OTP ni marca la cuota como pagada

#### Scenario: OTP rechazado

- **WHEN** `MS-PLT` devuelve `OTP_EXPIRADO`, `OTP_BLOQUEADO`, `OTP_INVALIDO`, `OTP_YA_CONSUMIDO` u `OTP_IDEMPOTENCIA_CONFLICTO` para la cuota o la cuenta bancaria
- **THEN** la operación se rechaza y no cambia el estado local

#### Scenario: Respuesta OTP ambigua

- **WHEN** `MS-PLT` responde `200` sin `consumido: true` explícito, sin recibo conciliable o con JSON inválido
- **THEN** `MS-BEC` falla cerrado como dependencia no disponible
- **AND** no confirma el desembolso ni modifica la cuenta bancaria

#### Scenario: Replay idempotente del consumo OTP

- **GIVEN** un consumo OTP ya aceptado con una clave de idempotencia y una huella de vinculación
- **WHEN** `MS-BEC` reintenta la misma solicitud con la misma clave y huella
- **THEN** `MS-PLT` devuelve el mismo recibo y `MS-BEC` no registra un segundo consumo ni un segundo efecto local

#### Scenario: Error S2S no se interpreta como rechazo OTP

- **GIVEN** que `MS-PLT` responde `401` o `403` sin cuerpo por autenticación o autorización del servicio interno
- **WHEN** `MS-BEC` consume un OTP
- **THEN** `MS-BEC` falla cerrado como `503 DEPENDENCIA_NO_DISPONIBLE`
- **AND** no lo mapea a `OTP_INVALIDO`, `OTP_BLOQUEADO` ni a un rechazo de negocio

### Requirement: Saldo pendiente al cerrar una beca

La suspensión SHALL conservar el saldo pendiente de la beca para su transferencia entre bolsas de `MS-PRG`; la revocación o conclusión SHALL liberar únicamente ese saldo y conservar el monto ya pagado. Los movimientos en `MS-PRG` SHALL confirmarse con clave idempotente e intención durable antes del commit local; un fallo remoto SHALL impedir la transición local.

#### Scenario: Suspensión y revocación después de un pago

- **WHEN** se suspende una beca que ya pagó 100 y conserva 1400 pendientes
- **THEN** la beca mantiene ambos saldos y bloquea nuevas confirmaciones
- **AND** al revocarla libera los 1400 pendientes sin reducir los 100 pagados

#### Scenario: Reintento idempotente del movimiento de cierre

- **GIVEN** una intención durable de suspensión, reanudación o revocación pendiente tras una caída
- **WHEN** se reintenta con la misma clave de idempotencia
- **THEN** `MS-PRG` recibe un único movimiento y devuelve el mismo acuse
- **AND** la transición local se confirma una sola vez

### Requirement: Generación automática con configuración completa

Al activarse una beca o crearse su sucesora por renovación, `MS-BEC` SHALL generar un único calendario por beca y periodo con el monto aprobado y cuotas derivadas de la frecuencia, destinatario, fechas y cuotas del plan oficial de `MS-PRG`, contrastando `fechaInicio`, `fechaFin` y cada `fechaProgramada` con el periodo institucional de `MS-PLT`. Si falta cualquier dato o contrato, SHALL fallar cerrado sin inventar cuotas y detectar becas activas sin calendario para reconciliación idempotente.

#### Scenario: Configuración de pagos ausente

- **WHEN** una beca se activa sin frecuencia, destinatario, fechas o plan oficial confirmados
- **THEN** no se inventan cuotas ni se genera un calendario parcial
- **AND** la beca queda identificable para reconciliación posterior

#### Scenario: Plan contrario al periodo institucional

- **GIVEN** un plan de `MS-PRG` con fechas fuera del periodo académico informado por `MS-PLT` o con identidades distintas
- **WHEN** se intenta generar el calendario
- **THEN** `MS-BEC` rechaza el plan y no crea cuotas
- **AND** no activa la beca sin un plan válido

#### Scenario: Reconciliación de beca activa sin calendario

- **GIVEN** una beca activa sin `CalendarioDesembolso` y un plan oficial completo disponible
- **WHEN** el job de reconciliación se ejecuta una o más veces
- **THEN** `MS-BEC` crea un único calendario idempotente con las cuotas oficiales
- **AND** una segunda ejecución no duplica el calendario ni sus cuotas

### Requirement: Coordinación local del ciclo de vida de la beca

`MS-BEC` SHALL bloquear la fila de `Beca` antes de suspender, reanudar o revocar y persistir la beca, las cuotas y los eventos Outbox en una misma transacción local. Suspender y reanudar SHALL confirmar antes del commit un movimiento idempotente de `MS-PRG` con intención durable; revocar SHALL consumir OTP `REVOCAR_BECA`, recurso `BECA`, y confirmar la liberación del saldo pendiente y cupo. Un rechazo OTP o fallo remoto SHALL dejar beca y cuotas sin cambios.

#### Scenario: Consulta de las condiciones para reanudar

- **GIVEN** una suspensión vigente y el aviso que dirige a «Mis becas»
- **WHEN** el titular consulta el detalle autorizado de su beca
- **THEN** recibe el motivo, los requisitos para reanudar, el inicio y la fecha de revisión o la marca indefinida con `Cache-Control: no-store`
- **AND** los textos de subsanación no se publican en el bus ni son accesibles a otro becario
- **AND** una vez reanudada la beca, el detalle deja de mostrar la suspensión como vigente

#### Scenario: Recuperación de un movimiento de suspensión o reanudación

- **GIVEN** una intención durable cuyo acuse no se recibió
- **WHEN** se reintenta el comando o se ejecuta el conciliador
- **THEN** se consulta la clave en MS-PRG y se valida el acuse y la huella antes del commit local
- **AND** solo una ausencia confirmada permite volver a registrar el movimiento con la misma clave y cuerpo
- **AND** una intención ya resuelta no vuelve a suspender ni a reanudar la beca

#### Scenario: Revocación gana la carrera a una confirmación

- **WHEN** una revocación bloquea la beca antes de que una confirmación de cuota obtenga el mismo bloqueo
- **THEN** la confirmación espera y, al ver la beca revocada, no consume su OTP ni registra el pago

#### Scenario: Fallo del movimiento de suspensión

- **GIVEN** una beca `ACTIVA` y un fallo de `MS-PRG` al registrar el movimiento de suspensión
- **WHEN** coordinación intenta suspender la beca
- **THEN** la beca permanece `ACTIVA` y sus cuotas no pasan a `SUSPENDIDO`
- **AND** la intención durable conserva la clave para reintento

#### Scenario: Revocación sin acuse financiero

- **GIVEN** una revocación con OTP consumido cuyo movimiento de liberación no obtiene acuse coincidente de `MS-PRG`
- **WHEN** se intenta confirmar la revocación
- **THEN** la beca no pasa a `REVOCADA` ni se cancelan cuotas en la transacción local
- **AND** el intento no reintenta automáticamente el código OTP

#### Scenario: Recuperación de una revocación con consumo incierto

- **GIVEN** una intención persistida antes de enviar el OTP de revocación y una respuesta perdida de MS-PLT
- **WHEN** el conciliador procesa el intento sin recibo
- **THEN** consulta el consumo por clave sin reenviar el código y exige recibo con autorización, clave y huella coincidentes para continuar
- **AND** conserva la intención si el resultado es ambiguo y la descarta si se confirma expiración o bloqueo de esa autorización sin consumo

#### Scenario: Liberación aceptada con respuesta perdida

- **GIVEN** el recibo OTP validado y una liberación de saldo y cupo registrada por MS-PRG sin acuse local
- **WHEN** se recupera la intención bajo bloqueo de la beca
- **THEN** se valida el acuse por clave antes de repetir el registro y solo se reenvía el movimiento idéntico ante ausencia confirmada
- **AND** la revocación, cancelación de cuotas futuras, historial y Outbox se confirman juntos con la identidad original y sin alterar los pagos confirmados

## ADDED Requirements

### Requirement: Movimiento contable idempotente de confirmación de desembolso

Al confirmar una cuota, `MS-BEC` SHALL registrar antes del commit local el movimiento `DESEMBOLSO_CONFIRMADO` en `MS-PRG` con `Idempotency-Key` estable, `becaId`, `periodoAcademicoId`, `referenciaId`, tipo y monto. SHALL aceptar solo un acuse `200` coincidente con movimiento, identidad, clave y `estado = REGISTRADO`; un fallo, respuesta ambigua o ausencia de contrato SHALL impedir el pago local y no consumir el OTP cuando la compuerta precede al consumo.

#### Scenario: Confirmación con movimiento aceptado

- **GIVEN** una cuota `EN_PROCESO`, contrato financiero habilitado, intención durable y recibo OTP validado
- **WHEN** `MS-BEC` registra el movimiento en `MS-PRG` y recibe el acuse coincidente
- **THEN** confirma la cuota localmente con el descuento de saldo comprometido y el aumento de desembolsado
- **AND** encola `DesembolsoConfirmadoConOTP` en la misma transacción local

#### Scenario: Reintento tras ACK perdido sin duplicar movimiento

- **GIVEN** un movimiento remoto ya registrado en `MS-PRG` cuyo acuse se perdió antes del commit local
- **WHEN** `MS-BEC` reintenta la confirmación con la misma clave de idempotencia
- **THEN** `MS-PRG` devuelve el mismo acuse y `MS-BEC` confirma una sola vez la cuota
- **AND** no existe un segundo movimiento contable

#### Scenario: Fallo del movimiento sin pago local confirmado

- **GIVEN** que `MS-PRG` falla, responde vacío o devuelve un acuse no coincidente
- **WHEN** se intenta confirmar la cuota
- **THEN** la cuota no pasa a `PAGADO_CONFIRMADO` y no cambia el saldo de la beca
- **AND** el OTP no se consume si la compuerta financiera falla antes del consumo

#### Scenario: Contrato financiero no confirmado

- **GIVEN** que `Clientes:Programas:MovimientosPresupuestoContratoConfirmado` es `false`
- **WHEN** se invoca la confirmación de una cuota
- **THEN** `MS-BEC` responde `503 DEPENDENCIA_NO_DISPONIBLE` antes de consumir el OTP
- **AND** no modifica la cuota ni la beca

### Requirement: Conciliación de consumo OTP por clave idempotente

Tras un timeout o caída, `MS-BEC` SHALL consultar `GET /internal/v1/otp/consumos/{claveIdempotencia}` en `MS-PLT` para distinguir consumo por esta operación de rechazo o consumo ajeno. Solo estado `CONSUMIDO` con recibo, autorización y huella coincidentes SHALL permitir reanudar la operación; `PENDIENTE`, `EXPIRADO` o `BLOQUEADO` no SHALL confirmar consumo. `MS-BEC` NO SHALL persistir ni retransmitir el código OTP para conciliar.

#### Scenario: Conciliación tras timeout con consumo confirmado

- **GIVEN** una operación que envió el OTP y sufrió timeout sin respuesta
- **WHEN** `MS-BEC` consulta la clave de idempotencia y obtiene `estado = CONSUMIDO` con recibo, autorización y huella coincidentes
- **THEN** puede reanudar la operación sin reenviar el código OTP
- **AND** registra el recibo como evidencia del consumo

#### Scenario: Consulta de conciliación sin consumo

- **GIVEN** una clave de consumo cuyo estado consultado es `PENDIENTE`, `EXPIRADO` o `BLOQUEADO`
- **WHEN** `MS-BEC` evalúa la conciliación
- **THEN** no confirma el pago ni modifica el saldo
- **AND** conserva la intención ante un resultado pendiente, ausente, contradictorio o de otra operación

#### Scenario: Autorización de pago expirada o bloqueada sin consumo

- **GIVEN** que MS-BEC conserva una intención sin consumo registrado después de perder la respuesta
- **WHEN** MS-PLT confirma `EXPIRADO` o `BLOQUEADO` con la misma autorización, clave y huella, sin recibo ni fecha de consumo
- **THEN** MS-BEC retira la intención bajo bloqueo de la beca sin registrar movimiento ni reenviar el código
- **AND** permite una nueva autorización cuando MS-PLT la emita

#### Scenario: Error S2S durante la conciliación

- **GIVEN** que la consulta de conciliación recibe `401`, `403` o un error del servidor de `MS-PLT`
- **WHEN** `MS-BEC` intenta conciliar el consumo
- **THEN** falla cerrado como `503 DEPENDENCIA_NO_DISPONIBLE`
- **AND** no interpreta el error como ausencia de consumo ni confirma la operación

### Requirement: Cuenta institucional autorizada para RF-20

MS-BEC SHALL obtener la cuenta cifrada para pagos a instituciones mediante un contrato interno autorizado de MS-PRG que vincule programa, periodo y matrícula de la beca. La cuenta enviada por el operador no SHALL determinar el destino.

#### Scenario: Pago institucional con cuenta verificada

- **WHEN** el contrato está habilitado con token S2S y MS-PRG acredita una cuenta vigente para la matrícula solicitada
- **THEN** MS-BEC conserva el snapshot cifrado de la fuente autorizada en el intento

#### Scenario: Fuente institucional no verificable

- **WHEN** falta el contrato, el token o una respuesta válida con identidad coincidente y cuenta cifrada
- **THEN** MS-BEC falla cerrado sin registrar la ejecución ni cambiar el saldo

### Requirement: Superficie administrativa de desembolsos y revisión de enumeraciones

Las rutas administrativas de calendarios, datos de pago, ejecución, confirmación e incidencias SHALL exigir rol `ADMIN_FINANCIERO` o `COORDINADOR_PROGRAMA`, 2FA, `Idempotency-Key` y alcance de programa, y SHALL responder `201`, `200`, `400`, `403`, `409`, `412` o `422` según el caso. Los códigos de los ocho enums SHALL estar publicados en OpenAPI y documentación; su aceptación por consumidores permanece como deuda de contrato.

#### Scenario: Acceso administrativo sin 2FA o sin alcance

- **GIVEN** un usuario con rol administrativo sin evidencia 2FA o sin el programa de la beca en `programa_ids`
- **WHEN** invoca una ruta de desembolsos
- **THEN** `MS-BEC` responde `401 SEGUNDO_FACTOR_REQUERIDO` o `403 PERMISO_DENEGADO`
- **AND** no ejecuta el comando ni modifica datos

#### Scenario: Errores de validación y negocio en desembolsos

- **GIVEN** un usuario administrativo autorizado
- **WHEN** envía una solicitud con datos inválidos, una transición no permitida o un monto superior al aprobado
- **THEN** `MS-BEC` responde `400`, `409`, `412` o `422` con `ProblemDetails` y `correlationId`
- **AND** no persiste un estado parcial

#### Scenario: Confirmación bloqueada por contrato financiero pendiente

- **GIVEN** el contrato financiero deshabilitado y un usuario autorizado con OTP
- **WHEN** invoca la confirmación de una cuota
- **THEN** `MS-BEC` responde `503 DEPENDENCIA_NO_DISPONIBLE` sin consumir el OTP ni confirmar el pago

#### Scenario: Códigos publicados pendientes de aceptación externa

- **WHEN** se revisa el contrato OpenAPI y la documentación de desembolsos
- **THEN** están publicados los códigos de los ocho enums
- **AND** se deja constancia de la revisión con consumidores como pendiente hasta recibir su aceptación

### Requirement: Reconciliación de movimientos presupuestarios y ausencia de huérfanos

`MS-BEC` SHALL conservar una intención durable para cada movimiento financiero y reintentar con la misma clave y cuerpo, sin interpretar `204`, `409`, cuerpo vacío o acuse de otra operación como confirmación. La consulta de movimientos por clave, la retención del acuse y las reglas de compensación o conciliación de movimientos huérfanos SHALL acordarse con `MS-PRG`; no existe transacción distribuida.

#### Scenario: Reintento con la misma clave y cuerpo

- **GIVEN** un movimiento financiero con intención durable y respuesta remota perdida
- **WHEN** el job de reconciliación reintenta el envío
- **THEN** envía la misma clave, el mismo cuerpo y la misma referencia de negocio
- **AND** no genera una operación financiera distinta

#### Scenario: Acuse no concluyente

- **GIVEN** que `MS-PRG` responde `204`, `409` ambiguo o un `200` con campos incompletos
- **WHEN** `MS-BEC` procesa la respuesta
- **THEN** no confirma el movimiento ni elimina la intención durable
- **AND** lo registra como discrepancia para conciliación acordada

#### Scenario: Contrato de conciliación aún no aceptado

- **GIVEN** que la consulta por clave o las reglas de compensación no han sido aceptadas por `MS-PRG`
- **WHEN** se intenta habilitar el movimiento productivo o declarar garantizada la ausencia de huérfanos
- **THEN** `MS-BEC` mantiene la compuerta en fallo cerrado
- **AND** no declara aceptado el contrato por pruebas locales con WireMock
