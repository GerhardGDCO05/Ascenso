# API de desembolsos de MS-BEC

Todos los comandos `POST` exigen `Idempotency-Key`; las consultas `GET` no usan
esa cabecera. Todos los endpoints exigen un token con rol
`ADMIN_FINANCIERO` o `COORDINADOR_PROGRAMA`, segundo factor de Keycloak y alcance
sobre el programa de la beca. Las consultas exigen las mismas autorizaciones.
Los errores usan `application/problem+json` con `code` y `correlationId`.

| Operación | Ruta | Respuesta correcta |
| :--- | :--- | :--- |
| Programar calendario | `POST /api/v1/becas/{becaId}/calendarios-desembolso` | `201` |
| Consultar calendarios | `GET /api/v1/becas/{becaId}/calendarios-desembolso` | `200` |
| Actualizar datos de pago | `POST /api/v1/becas/{becaId}/datos-pago` | `201` |
| Consultar cuotas | `GET /api/v1/becas/calendarios-desembolso/{calendarioId}/cuotas` | `200` |
| Registrar ejecución | `POST /api/v1/becas/calendarios-desembolso/{calendarioId}/cuotas/{numeroCuota}/ejecucion` | `200` |
| Registrar incidencia | `POST /api/v1/becas/calendarios-desembolso/{calendarioId}/cuotas/{numeroCuota}/incidencias` | `201` |
| Resolver incidencia | `POST /api/v1/becas/calendarios-desembolso/{calendarioId}/cuotas/{numeroCuota}/incidencias/{incidenciaId}/resolver` | `200` |
| Reintentar cuota | `POST /api/v1/becas/calendarios-desembolso/{calendarioId}/cuotas/{numeroCuota}/reintentar` | `200` |
| Confirmar cuota | `POST /api/v1/becas/calendarios-desembolso/{calendarioId}/cuotas/{numeroCuota}/confirmar` | `200` con movimiento confirmado; `503` si la compuerta está deshabilitada o falta un acuse verificable |

El cambio de datos de pago recibe `codigoOtp` en el cuerpo y
`X-Autorizacion-OTP-Id` con el UUID de la autorización en el encabezado. La
confirmación acepta la misma cabecera y un cuerpo con `codigoOtp`. El caso de
uso comprueba primero que el contrato del movimiento contable esté habilitado;
el cliente HTTP permanece deshabilitado por defecto antes de consumir el OTP o
modificar datos locales. Una autorización ausente o inválida produce `400`.
Con la compuerta financiera deshabilitada, la ruta devuelve
`503 DEPENDENCIA_NO_DISPONIBLE`.

### Entorno integrado con MS-PRG

Para solicitar el OTP de confirmación, usar `CONFIRMAR_DESEMBOLSO`, recurso
`DESEMBOLSO` e ID del intento vigente de la cuota. La huella es SHA-256 en
hexadecimal mayúsculo del texto UTF-8 `id|montoEjecutado|referenciaBancaria`.
El ID va en minúsculas sin guiones, el monto usa punto decimal sin ceros
fraccionarios finales (`1000.00` → `1000`, `10.50` → `10.5`) y la referencia
es la guardada al ejecutar. Tras un reintento se usa el ID nuevo.

El `compose.yaml` conserva WireMock y las compuertas deshabilitadas por
defecto. Para ejecutar MS-BEC contra el servicio real de MS-PRG, después de
validar el realm y los permisos S2S, se inicia el perfil integrado con:

```bash
BECAS_PROGRAMAS_BASE_URL=http://ms-prg:8080 \
BECAS_PROGRAMAS_USA_SERVICE_TOKEN=true \
BECAS_PROGRAMAS_MOVIMIENTOS_CONTRATO_CONFIRMADO=true \
docker compose --profile ms-prg --profile api up -d ms-prg api
```

La configuración del entorno integrado exige que el token de `ms-bec-internal`
contenga la audiencia `ascenso-api` y los permisos `programas:asignar_cupos` y
`programas:leer`. El valor predeterminado continúa siendo `false`; no se
habilita la integración productiva por cambiar la configuración local.

Al registrar una ejecución destinada al becario, MS-BEC toma el número de la
cuenta activa cifrada que tiene persistida. Para `INSTITUCION`, exige el
snapshot cifrado de la [cuenta oficial de MS-PRG](cuenta-institucional.md).
El campo de entrada `cuentaDestinoCifrada` es opcional por compatibilidad.
Puede omitirse, ser `null` o contener una cadena vacía. MS-BEC ignora cualquier
valor enviado por el operador, incluso si tiene formato de cuenta cifrada. Si esa fuente no está disponible, falla cerrado
sin registrar la ejecución. La aceptación de una oferta también exige un plan
oficial de cuotas, frecuencia, destinatario y fechas cuando está disponible; si
el plan aún no está publicado, la beca puede activarse sin inventar cuotas y
queda identificable para la reconciliación posterior. Un plan presente pero
inválido o contradictorio bloquea la activación. El calendario se crea en la
misma transacción local y nunca se inventan cuotas.
Un job recurrente busca becas activas sin calendario y reintenta crearlo de
forma idempotente desde el mismo plan oficial cuando la configuración llegue.
La reconciliación consulta por páginas ordenadas por `becaId`; un error de
configuración o de una dependencia deja esa beca pendiente y no interrumpe el
resto del lote. El tamaño de página se controla con
`Hangfire:Trabajos:LimiteCalendariosPorReconciliacion` (500 por defecto).

### Programación manual y límite de RF-19

La programación manual utiliza el mismo plan oficial de MS-PRG que la automática.
El máximo solicitado debe coincidir con el monto aprobado de la oferta o, para
una sucesora, con el compromiso de su periodo. Se comparan frecuencia,
destinatario, fechas y cada cuota por número, fecha y monto.

- Un máximo inferior al aprobado, un calendario duplicado o una discrepancia
  con el plan devuelve `409 CONFLICTO_OPERACION`.
- Un máximo superior al aprobado, cuotas que superan el máximo solicitado o
  una ejecución que excede el saldo disponible devuelve `422 EXCEDE_OFERTA`.
  El saldo descuenta los pagos vigentes en proceso y confirmados.
- Si falta el plan oficial o falla la validación del periodo de MS-PLT,
  la programación manual devuelve `503`. No se guardan calendario ni eventos.

En el plan inicial y en la renovación, MS-PLT debe devolver `id` y
`periodoAcademicoId` iguales al ID solicitado. El periodo institucional debe
tener inicio anterior al fin y contener todas las fechas del plan. Se admiten
periodos no actuales y planes de un solo día dentro de un periodo válido.

Suspensión, reanudación y revocación usan un puerto de movimiento contable con
claves de idempotencia estables. El cliente productivo falla cerrado mientras
`Clientes:Programas:MovimientosPresupuestoContratoConfirmado` sea `false`
(valor predeterminado). Para suspensión y reanudación, incluida la pausa y
la suspensión por consecuencia académica, MS-BEC conserva una
intención en una conexión independiente antes de llamar a MS-PRG y la elimina
en el mismo commit que la transición local. Un job reintenta las intenciones
pendientes con la misma clave tras una caída. Para suspensión y reanudación
manuales consulta el movimiento por clave antes de repetir el POST. Si existe,
valida el acuse y la huella del cuerpo. Solo repite el registro ante ausencia
confirmada. Una intención de una versión ya resuelta no inicia otro ciclo.
Mientras la coordinación esté pendiente se bloquean las ejecuciones y reintentos.

Para confirmar una cuota, MS-BEC guarda la intención antes de consumir el OTP.
Si pierde la respuesta de MS-PLT, consulta el recibo original por clave sin
reenviar el código. Un conflicto OTP conocido devuelve `409` y conserva la
intención. Un estado pendiente, expirado o bloqueado no autoriza el pago.
Si MS-PLT confirma expiración o bloqueo para la misma autorización, clave y
huella sin recibo ni fecha de consumo, MS-BEC elimina la intención sin consumo
y admite una nueva autorización cuando MS-PLT la permita. El bloqueo de
MS-PLT sigue vigente. Ante datos ambiguos o evidencia de consumo anterior,
la intención se conserva.
Tras validar el recibo, la recuperación consulta el movimiento por clave en
MS-PRG. Un acuse `REGISTRADO` con identificadores y huella coincidentes evita
otro POST. Si el movimiento no existe, se usa la misma clave y el mismo cuerpo.
El [recorrido real](evidencia-rf.md#conciliacion-rf20) cubre la confirmación.
La validación del ciclo de vida se sigue por separado en la sección 3.

## Ciclo de vida administrativo

| Operación | Ruta | Respuesta correcta |
| :--- | :--- | :--- |
| Suspender | `POST /api/v1/becas/{becaId}/suspender` | `200` con ID de suspensión |
| Reanudar | `POST /api/v1/becas/{becaId}/reanudar` | `200` con ID de suspensión levantada |
| Revocar | `POST /api/v1/becas/{becaId}/revocar` | `200` |

Las tres rutas requieren `COORDINADOR_PROGRAMA` o `DIRECCION`, 2FA de Keycloak
y alcance sobre el programa. Cada comando exige el encabezado
`Idempotency-Key`. Sus casos de uso exigen
movimiento contable confirmado. Con la compuerta desactivada o el acuse
incierto se devuelve `503` sin transición local.

En RF-21 el motivo admite de 10 a 1000 caracteres y los requisitos de
reanudación son obligatorios (máximo 1000). La justificación de ambas
operaciones admite de 10 a 2000 caracteres. La fecha de revisión debe ser
igual o posterior al inicio. Para una suspensión indefinida se envía
`esIndefinida: true` y `fechaRevision: null`.

`GET /api/v1/becas/{becaId}` devuelve `suspensionVigente` en el detalle
autorizado, con identificador, motivo, requisitos, inicio, revisión y marca
indefinida. Tras reanudar no se presenta una suspensión vigente. La respuesta
usa `Cache-Control: no-store`. El becario accede desde «Mis becas». El texto
de subsanación y la justificación interna no se transportan por RabbitMQ.

### Revocación definitiva (RF-22)

Solo se puede revocar una beca `OTORGADA`, `ACTIVA` o `SUSPENDIDA`. Si existe
una aceptación pendiente de coordinación u otra intención financiera para
la beca, el comando se rechaza con `409` antes de consumir el OTP.

1. Solicitar a [MS-PLT](../ms-plt/otp-consumo.md) la autorización
   `REVOCAR_BECA` para el recurso `BECA` y su `becaId`. La huella del cuerpo
   es SHA-256 en hexadecimal mayúsculo sobre el texto UTF-8
   `{becaId en minúsculas sin guiones}|{justificacion recortada}`.
2. Enviar el UUID en el encabezado `X-Autorizacion-OTP-Id` y los campos
   `justificacion` y `codigoOtp` en el cuerpo. La justificación admite hasta
   2000 caracteres y exige al menos 10 tras recortar espacios en los extremos.
3. MS-BEC guarda la intención y marca el intento antes de enviar el código.
   Si la respuesta es incierta, consulta
   `GET /internal/v1/otp/consumos/otp-{autorizacionOtpId sin guiones}`.
   El trabajo de conciliación también recoge intentos sin recibo. Nunca
   reenvía el código. Solo `CONSUMIDO` con recibo, fecha, autorización, clave
   y huella válidos permite continuar. `PENDIENTE` o una respuesta ambigua
   conservan la intención. Si MS-PLT confirma `EXPIRADO` o `BLOQUEADO` para
   el mismo intento sin evidencia de consumo, se descarta la intención sin
   revocar. Un conflicto de consumo `409` conserva la intención para consulta.
4. Con el recibo persistido, MS-BEC solicita a [MS-PRG](../ms-prg/movimientos-presupuesto.md)
   el movimiento `REVOCACION` con `referenciaId = becaId` y el saldo pendiente.
   Si se pierde el acuse, consulta
   `GET /internal/v1/programas/{programaBecaId}/movimientos-presupuesto/por-clave/{clave}`
   antes de repetir el registro. Un acuse `REGISTRADO` con identificadores,
   clave y huella coincidentes evita otro POST. Ante ausencia del movimiento
   (`404`) se reintenta con la misma clave `revocacion-{becaId:N}-{version}`
   y el mismo cuerpo. Un acuse incoherente impide la transición local.
5. MS-PRG libera un cupo y solo el saldo no ejecutado. MS-BEC deja la beca
   en `REVOCADA`, anula la oferta pendiente si corresponde y cancela las
   cuotas vigentes `PROGRAMADO` o `SUSPENDIDO`. Conserva los pagos confirmados
   sin generar deuda automática. El cierre es irreversible. La transición,
   los [eventos de salida](eventos.md#revocacion-definitiva-rf-22) y la
   eliminación de la intención se confirman en la misma transacción local.

Los siguientes códigos de enumeración se usan en los DTO de MS-BEC. Salvo
`EstadoDesembolso`, son decisiones locales: su compatibilidad con los
consumidores aún requiere revisión.

| Enumeración | Códigos |
| :--- | :--- |
| `FrecuenciaDesembolso` | `MENSUAL`, `SEMESTRAL` |
| `DestinatarioPago` | `BECARIO`, `INSTITUCION` |
| `MetodoPago` | `TRANSFERENCIA_BANCARIA` |
| `EstadoPlanDesembolso` | `PROGRAMADO`, `SUSPENDIDO`, `COMPLETADO`, `CANCELADO` |
| `EstadoDatosPago` | `ACTIVO`, `REEMPLAZADO` |
| `EstadoDesembolso` | `PROGRAMADO`, `EN_PROCESO`, `PAGADO_CONFIRMADO`, `FALLIDO`, `DEVUELTO`, `SUSPENDIDO`, `CANCELADO` |
| `TipoIncidenciaDesembolso` | `FALLO_BANCARIO`, `DEVOLUCION_BANCARIA` |
| `EstadoIncidencia` | `ABIERTA`, `RESUELTA` |

Estos ocho catálogos también se publican como esquemas `string` con sus
valores literales en `GET /openapi/v1.json` y
`GET /swagger/v1/swagger.json`. La revisión de compatibilidad con los
consumidores (`MS-PRG`, `MS-PLT` y `MS-AUD`) sigue registrada como deuda de
contrato; esta publicación no sustituye su aceptación formal.

## Evidencia documental y OpenAPI

La especificación publicada incluye ejemplos de programación de calendario,
ejecución y confirmación de cuota. El ejemplo de confirmación solo muestra un
marcador para `codigoOtp`; nunca se documenta ni se persiste un código real.
La prueba `DesembolsosControllerTests.OpenApiExponeRutasYCodigosDeRespuesta`
verifica las nueve rutas de desembolso, los ocho catálogos y los ejemplos de
programación/confirmación en `GET /openapi/v1.json`. La prueba
`OpenApiDocumentoTests` valida además que el documento Swagger sea parseable,
declare Bearer JWT y documente `Idempotency-Key` en cada comando `POST`.
Estas pruebas acreditan el contrato publicado por MS-BEC; no reemplazan la
aceptación E2E de MS-PRG para movimientos ni de MS-PLT para OTP.
