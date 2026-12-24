# Spec Delta: ms-plt/otp-transaccional

## Purpose

Proveer el ciclo de vida completo de autorizaciones OTP transaccionales en `MS-PLT` (`RN-PLT-03`) para emitir códigos de un solo uso por correo electrónico, consumirlos atómicamente con idempotencia y recibo verificable desde `MS-BEC`, aplicar bloqueos temporales con reporte de seguridad y permitir conciliación sin reenviar el código.

## ADDED Requirements

### Requirement: Emisión pública de autorización OTP vinculada a operación crítica

El sistema SHALL exponer `POST /api/v1/otp/solicitar` protegido con JWT autenticado, tomando `usuarioId` solo del claim `sub`. SHALL aceptar únicamente `CONFIRMAR_DESEMBOLSO`, `REVOCAR_BECA` y `MODIFICAR_DATOS_PAGO`, generar un código criptográfico de 6 dígitos (5 min UTC), persistir solo su hash salteado sin texto plano ni logs, enviarlo al correo resuelto (`email` o respaldo en usuarios) y responder `201 Created`.

#### Scenario: Solicitud válida de OTP con correo en el token
- **GIVEN** un usuario autenticado cuyo token incluye el claim `sub` y un claim `email` válido y no posee bloqueo vigente
- **WHEN** envía `POST /api/v1/otp/solicitar` con operación `CONFIRMAR_DESEMBOLSO`, `recursoTipo`, `recursoId` y `huellaPayload`
- **THEN** el sistema responde `201 Created` con `autorizacionOtpId` y `fechaExpiracionUtc` exactamente 5 minutos después del instante UTC actual
- **AND** envía el código numérico de 6 dígitos al correo del claim `email`
- **AND** almacena únicamente el hash con salt y la huella de vinculación, sin registrar el código en texto plano en base de datos ni en logs

#### Scenario: Solicitud válida con resolución de correo de respaldo en usuarios
- **GIVEN** un usuario autenticado cuyo token incluye el claim `sub` pero omite el claim `email`, y existe un usuario activo asociado en plataforma con correo registrado
- **WHEN** envía `POST /api/v1/otp/solicitar` con operación `REVOCAR_BECA` y datos de recurso válidos
- **THEN** el sistema resuelve el correo desde el registro de usuarios de plataforma, envía el código y responde `201 Created`

#### Scenario: Operación no permitida o datos obligatorios inválidos
- **GIVEN** un usuario autenticado sin bloqueo vigente
- **WHEN** envía `POST /api/v1/otp/solicitar` con una operación fuera del catálogo permitido o sin `recursoTipo`, `recursoId` o `huellaPayload`
- **THEN** el sistema rechaza la solicitud con `400 Bad Request` y no crea autorización ni envía correo

#### Scenario: Usuario sin correo resoluble
- **GIVEN** un usuario autenticado sin claim `email` y sin correo registrado en plataforma
- **WHEN** envía `POST /api/v1/otp/solicitar`
- **THEN** el sistema rechaza la solicitud con `422 Unprocessable Entity` (`OTP_CORREO_NO_DISPONIBLE`) y no persiste una autorización utilizable

#### Scenario: Solicitud sin autenticación
- **GIVEN** una solicitud anónima sin token JWT válido
- **WHEN** invoca `POST /api/v1/otp/solicitar`
- **THEN** el sistema responde `401 Unauthorized`

### Requirement: Bloqueo preventivo de emisión durante ventana de 15 minutos

Mientras exista un bloqueo temporal vigente de 15 minutos para un usuario derivado de intentos fallidos previos (`RN-PLT-03`), el sistema SHALL rechazar cualquier nueva emisión en `POST /api/v1/otp/solicitar` con `403 Forbidden` y código de error `OTP_BLOQUEADO`.

#### Scenario: Emisión rechazada durante bloqueo vigente
- **GIVEN** un usuario con una autorización previa bloqueada cuyo `bloqueadoHasta` es posterior al instante UTC actual
- **WHEN** solicita un nuevo OTP en `POST /api/v1/otp/solicitar`
- **THEN** el sistema responde `403 Forbidden` con `ProblemDetails` y propiedad `codigo = "OTP_BLOQUEADO"`
- **AND** no crea ninguna autorización ni envía correo

#### Scenario: Emisión permitida al vencer la ventana de bloqueo
- **GIVEN** un usuario cuyo bloqueo previo de 15 minutos ya expiró respecto al instante UTC actual
- **WHEN** solicita un nuevo OTP válido en `POST /api/v1/otp/solicitar`
- **THEN** el sistema genera la nueva autorización y responde `201 Created`

### Requirement: Consumo interno atómico e idempotente con recibo verificable

El sistema SHALL exponer `POST /internal/v1/otp/consumir` protegido con autenticación interna S2S, exigiendo `Idempotency-Key` y `X-Correlation-Id`. Ante un consumo válido SHALL marcar atómicamente la autorización como consumida bajo bloqueo pesimista y responder `200 OK` con `{ consumido: true, reciboConsumoId, autorizacionOtpId, claveIdempotencia, huellaVinculacion, fechaConsumoUtc }`.

#### Scenario: Consumo exitoso y generación de recibo verificable
- **GIVEN** una autorización OTP vigente en estado `PENDIENTE` y un llamador interno autenticado con `Idempotency-Key` y `X-Correlation-Id`
- **WHEN** envía `POST /internal/v1/otp/consumir` con el código correcto y la tupla exacta `(usuarioId, operacion, recursoTipo, recursoId, huellaPayload)`
- **THEN** el sistema consume la autorización y responde `200 OK` con `consumido: true`, `reciboConsumoId`, `autorizacionOtpId`, `claveIdempotencia`, `huellaVinculacion` y `fechaConsumoUtc`

#### Scenario: Reintento idempotente con misma clave y misma huella de vinculación
- **GIVEN** una autorización OTP ya consumida con una `Idempotency-Key` y una `huellaVinculacion` específicas
- **WHEN** el servicio consumidor reintenta `POST /internal/v1/otp/consumir` con la misma `Idempotency-Key` y la misma tupla vinculada
- **THEN** el sistema responde `200 OK` devolviendo exactamente el mismo `reciboConsumoId` y `fechaConsumoUtc` sin consumir nuevamente

#### Scenario: Conflicto de idempotencia por reutilización de clave con distinta huella
- **GIVEN** una `Idempotency-Key` ya registrada para un consumo OTP previo
- **WHEN** el llamador envía `POST /internal/v1/otp/consumir` con la misma `Idempotency-Key` pero con otra tupla de vinculación
- **THEN** el sistema responde `409 Conflict` con `ProblemDetails` y `codigo = "OTP_IDEMPOTENCIA_CONFLICTO"`

#### Scenario: Intento de consumir un OTP ya consumido con otra clave de idempotencia
- **GIVEN** una autorización OTP que ya fue consumida con una `Idempotency-Key` A
- **WHEN** un llamador intenta consumir la misma autorización con una `Idempotency-Key` B diferente
- **THEN** el sistema responde `409 Conflict` con `ProblemDetails` y `codigo = "OTP_YA_CONSUMIDO"`

#### Scenario: Dos solicitudes concurrentes con distintas claves sobre el mismo OTP
- **GIVEN** una autorización OTP vigente en estado `PENDIENTE`
- **WHEN** dos solicitudes concurrentes llegan simultáneamente a `POST /internal/v1/otp/consumir` con claves de idempotencia distintas
- **THEN** exactamente una obtiene `200 OK` con `reciboConsumoId` y la otra recibe `409 Conflict` (`OTP_YA_CONSUMIDO`)

### Requirement: Semántica HTTP de errores de consumo sin invalidar el token de servicio

En `POST /internal/v1/otp/consumir`, el sistema SHALL rechazar fallos de código o vinculación en intentos 1–2 con `422 Unprocessable Entity` (`OTP_INVALIDO`) y SHALL NOT responder `401` por errores OTP. SHALL responder `404` (`OTP_NO_ENCONTRADO`) si no existe, `410` (`OTP_EXPIRADO`) si venció, `400` si faltan encabezados y `401` solo ante fallo de autenticación S2S.

#### Scenario: Código incorrecto o vinculación distinta en intentos 1 y 2
- **GIVEN** una autorización OTP vigente con menos de 2 intentos fallidos previos
- **WHEN** se envía `POST /internal/v1/otp/consumir` con código incorrecto o con `usuarioId`, `operacion`, `recursoTipo`, `recursoId` o `huellaPayload` distintos a los vinculados
- **THEN** el sistema incrementa el contador de intentos fallidos y responde `422 Unprocessable Entity` con `ProblemDetails` y `codigo = "OTP_INVALIDO"`
- **AND** nunca devuelve `401 Unauthorized`

#### Scenario: Autorización OTP inexistente
- **GIVEN** un llamador interno autenticado con encabezados válidos
- **WHEN** invoca `POST /internal/v1/otp/consumir` con un `autorizacionOtpId` inexistente
- **THEN** el sistema responde `404 Not Found` con `ProblemDetails` y `codigo = "OTP_NO_ENCONTRADO"`

#### Scenario: Autorización OTP expirada
- **GIVEN** una autorización OTP cuya `fechaExpiracion` ya fue superada (> 5 minutos UTC)
- **WHEN** un llamador interno intenta consumirla con una nueva clave
- **THEN** el sistema marca la autorización como expirada y responde `410 Gone` con `ProblemDetails` y `codigo = "OTP_EXPIRADO"`

#### Scenario: Encabezados internos obligatorios ausentes o llamador sin autenticación
- **GIVEN** una llamada a `POST /internal/v1/otp/consumir` sin token de servicio válido o sin `Idempotency-Key` / `X-Correlation-Id`
- **WHEN** el endpoint procesa la solicitud
- **THEN** responde `401 Unauthorized` si falla la autenticación de servicio o `400 Bad Request` si faltan los encabezados requeridos

### Requirement: Bloqueo al tercer fallo consecutivo y emisión de evento de seguridad

Al registrarse el tercer intento fallido consecutivo de una autorización OTP, o al intentarse consumir una autorización con bloqueo vigente de 15 minutos, el sistema SHALL transicionarla a estado `BLOQUEADA` con `bloqueadoHasta` a 15 minutos UTC, responder `403 Forbidden` (`OTP_BLOQUEADO`) y publicar de forma *fire-and-forget* un `EventoSeguridadOTP` hacia mensajería compatible con auditoría, sin incluir el código ni su hash.

#### Scenario: Tercer intento fallido consecutivo dispara bloqueo y evento de seguridad
- **GIVEN** una autorización OTP vigente que ya acumula 2 intentos fallidos previos
- **WHEN** recibe un tercer intento con código o vinculación inválida en `POST /internal/v1/otp/consumir`
- **THEN** el sistema la marca como `BLOQUEADA` con `bloqueadoHasta` igual a 15 minutos UTC después del instante actual
- **AND** responde `403 Forbidden` con `ProblemDetails` y `codigo = "OTP_BLOQUEADO"`
- **AND** publica en modo *fire-and-forget* `EventoSeguridadOTP` con metadatos de trazabilidad y sin exponer el código ni su hash

#### Scenario: Fallo del broker no impide responder bloqueo al llamador
- **GIVEN** una autorización OTP que alcanza el tercer fallo consecutivo mientras el broker de mensajería no está disponible
- **WHEN** se procesa el rechazo en `POST /internal/v1/otp/consumir`
- **THEN** el bloqueo queda persistido en base de datos, el fallo de publicación se registra en log estructurado y el endpoint responde `403 Forbidden` (`OTP_BLOQUEADO`) sin devolver `500`

### Requirement: Consulta interna de conciliación de consumos OTP

El sistema SHALL exponer `GET /internal/v1/otp/consumos/{claveIdempotencia}` protegido por la misma política interna S2S, sin recibir ni devolver jamás el código OTP ni su hash. El endpoint SHALL responder `200 OK` con `{ estado, reciboConsumoId, autorizacionOtpId, claveIdempotencia, huellaVinculacion, fechaConsumoUtc }` donde `estado` pertenece a `{ CONSUMIDO, PENDIENTE, EXPIRADO, BLOQUEADO }`, o `404 Not Found` cuando no exista coincidencia.

#### Scenario: Conciliación de un consumo confirmado tras pérdida de respuesta
- **GIVEN** una autorización OTP consumida exitosamente con `claveIdempotencia` y `reciboConsumoId`
- **WHEN** `MS-BEC` consulta `GET /internal/v1/otp/consumos/{claveIdempotencia}` con token de servicio válido
- **THEN** el sistema responde `200 OK` con `estado = "CONSUMIDO"`, el `reciboConsumoId` original, `autorizacionOtpId`, `claveIdempotencia`, `huellaVinculacion` y `fechaConsumoUtc`
- **AND** la respuesta no contiene código OTP ni hash

#### Scenario: Conciliación de una autorización pendiente, expirada o bloqueada
- **GIVEN** una autorización OTP existente en estado `PENDIENTE`, `EXPIRADA` o `BLOQUEADA` identificable por su clave canónica `otp-{autorizacionOtpId:N}`
- **WHEN** `MS-BEC` consulta `GET /internal/v1/otp/consumos/{claveIdempotencia}`
- **THEN** el sistema responde `200 OK` con `estado` igual a `PENDIENTE`, `EXPIRADO` o `BLOQUEADO`, `reciboConsumoId = null`, `fechaConsumoUtc = null`, `autorizacionOtpId` y `huellaVinculacion`

#### Scenario: Consulta de clave inexistente o sin autenticación de servicio
- **GIVEN** una clave de idempotencia desconocida o una llamada anónima a `GET /internal/v1/otp/consumos/{claveIdempotencia}`
- **WHEN** el endpoint procesa la solicitud
- **THEN** responde `404 Not Found` (`OTP_CONSUMO_NO_ENCONTRADO`) si no existe registro o `401 Unauthorized` si falta autenticación interna
