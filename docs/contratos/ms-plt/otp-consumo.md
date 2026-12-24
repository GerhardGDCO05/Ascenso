# Contrato de OTP Transaccional — `MS-PLT` (`RN-PLT-03`)

Este documento establece el contrato estable de **emisión pública**, **consumo interno atómico e idempotente**, **conciliación de solo lectura** y **evento de seguridad** provisto por `MS-PLT` para las operaciones críticas consumidas por `MS-BEC` (`RF-20` confirmación de desembolsos, `RF-22` revocación definitiva y modificación de datos de pago) y auditables por `MS-AUD`.

---

## 1. Reglas de negocio e invariantes (`RN-PLT-03`)

- **Operaciones críticas permitidas (`operacion`):**
  - `CONFIRMAR_DESEMBOLSO`
  - `REVOCAR_BECA`
  - `MODIFICAR_DATOS_PAGO`
- **Código OTP:** 6 dígitos numéricos generados criptográficamente (`RandomNumberGenerator`), almacenado exclusivamente como hash salteado (`PBKDF2-SHA256`, nunca en texto plano ni en logs/excepciones).
- **Vigencia:** exactamente **5 minutos UTC** desde `fechaGeneracion`.
- **Intentos y bloqueo:** máximo **3 intentos fallidos**. Al 3.er fallo consecutivo, la autorización pasa a estado `BLOQUEADA` con `bloqueadoHasta = ahoraUtc + 15 minutos`, impidiendo nuevas emisiones y consumos para ese usuario hasta que venza la ventana de 15 minutos.
- **Vinculación criptográfica (`huellaVinculacion`):** SHA-256 hexadecimal en minúsculas (64 caracteres) sobre la tupla canónica:
  ```text
  {autorizacionOtpId:D}|{usuarioId:D}|{OPERACION}|{RECURSO_TIPO_UPPER}|{recursoId:D}|{HUELLA_PAYLOAD_NORMALIZADA}
  ```
  donde `RECURSO_TIPO_UPPER` y `HUELLA_PAYLOAD_NORMALIZADA` se normalizan con `.Trim().ToUpperInvariant()` (paridad con `CalculadorHuellaVinculacionOtp.cs`).
- **Regla anti-invalidación de Service Token:** `POST /internal/v1/otp/consumir` **jamás** devuelve `401 Unauthorized` por errores de validación OTP (código incorrecto, vinculación distinta, expiración o bloqueo). `401` se reserva estrictamente para fallos de autenticación S2S.

---

## 2. Política de autenticación interna S2S

Los endpoints bajo `/internal/v1/otp/...` usan la política `ServicioInterno` sobre el esquema JWT Bearer de `MS-PLT`:

- Cuando `Seguridad:ExigirAutenticacionContratosInternos` es `true` (valor por defecto en producción), se exige `Authorization: Bearer <service-token>` válido (`401` desde el middleware de ASP.NET Core, cuerpo vacío por defecto).
- Opcionalmente, `Seguridad:ClientesInternosPermitidos` restringe los valores aceptados en el claim `client_id` o `azp` (ej. `["ms-bec-internal"]`); si está vacío acepta cualquier token Bearer interno autenticado por el realm; si no coincide responde `403` desde el middleware de ASP.NET Core (cuerpo vacío por defecto).
- No exige scopes nuevos en Keycloak (`deploy/keycloak/ascenso-realm.json` permanece compatible sin cambios).

---

## 3. Endpoints HTTP

### 3.1 Emisión pública — `POST /api/v1/otp/solicitar`

- **Autenticación:** JWT de usuario (`[Authorize]`). El `usuarioId` se extrae **exclusivamente** del claim `sub` (nunca del cuerpo).
- **Resolución de correo:** lee el claim `email` (`ClaimTypes.Email`); si falta, consulta el usuario activo en `plataforma.usuarios` + `plataforma.personas`. Si no existe correo disponible responde `422 OTP_CORREO_NO_DISPONIBLE` sin crear una autorización huérfana.
- **Solicitud (`application/json`):**
  ```json
  {
    "operacion": "CONFIRMAR_DESEMBOLSO",
    "recursoTipo": "DESEMBOLSO",
    "recursoId": "01950000-0000-7000-8000-000000000010",
    "huellaPayload": "SHA256-DEL-PAYLOAD-CRITICO"
  }
  ```
- **Respuesta `201 Created` (`application/json`):**
  ```json
  {
    "autorizacionOtpId": "01950000-0000-7000-8000-000000009001",
    "fechaExpiracionUtc": "2026-12-20T14:05:00Z"
  }
  ```
- **Errores (`application/problem+json` con propiedad `codigo` en rechazos de dominio y validación; `401` proviene del middleware de ASP.NET Core con cuerpo vacío por defecto):**
  | HTTP | `codigo` | Condición |
  | :--- | :--- | :--- |
  | `400` | `SOLICITUD_INVALIDA` / códigos por regla (`OPERACION_OTP_REQUERIDA`, `OPERACION_OTP_INVALIDA`, `RECURSO_TIPO_REQUERIDO`, `RECURSO_TIPO_LONGITUD_EXCEDIDA`, `RECURSO_ID_REQUERIDO`, `HUELLA_PAYLOAD_REQUERIDA`, `HUELLA_PAYLOAD_LONGITUD_EXCEDIDA`) | Operación fuera de catálogo o campos obligatorios faltantes/inválidos. |
  | `401` | *(cuerpo vacío por defecto)* | Falta token JWT de usuario válido (emitido por middleware de autenticación ASP.NET Core). |
  | `403` | `OTP_BLOQUEADO` | El usuario tiene una ventana de bloqueo vigente de 15 minutos (`application/problem+json`). |
  | `422` | `OTP_CORREO_NO_DISPONIBLE` | No se encontró correo electrónico utilizable en el token ni en plataforma (`application/problem+json`). |

---

### 3.2 Consumo interno atómico e idempotente — `POST /internal/v1/otp/consumir`

Compatible 100 % con `OtpClient.cs` de `MS-BEC`. Ejecuta bloqueo pesimista PostgreSQL (`SELECT ... FOR UPDATE`) y garantiza unicidad por `clave_idempotencia`.

- **Autenticación:** Política S2S `ServicioInterno` (`Authorization: Bearer <service-token>`).
- **Encabezados obligatorios:**
  - `Idempotency-Key`: clave de idempotencia del consumo (ej. `otp-{autorizacionOtpId:N}`, máx. 128 caracteres).
  - `X-Correlation-Id`: identificador de correlación de la operación (GUID o texto de trazabilidad).
- **Solicitud (`application/json`):**
  ```json
  {
    "autorizacionOtpId": "01950000-0000-7000-8000-000000009001",
    "usuarioId": "01950000-0000-7000-8000-000000000099",
    "operacion": "CONFIRMAR_DESEMBOLSO",
    "recursoTipo": "DESEMBOLSO",
    "recursoId": "01950000-0000-7000-8000-000000000010",
    "huellaPayload": "SHA256-DEL-PAYLOAD-CRITICO",
    "codigo": "482910"
  }
  ```
- **Respuesta `200 OK` (`application/json`):**
  ```json
  {
    "consumido": true,
    "reciboConsumoId": "01950000-0000-7000-8000-000000009555",
    "autorizacionOtpId": "01950000-0000-7000-8000-000000009001",
    "claveIdempotencia": "otp-01950000000070008000000000009001",
    "huellaVinculacion": "64-hex-chars-sha256",
    "fechaConsumoUtc": "2026-12-20T14:01:12Z"
  }
  ```
  - Un reintento con la **misma `Idempotency-Key`** y la **misma `huellaVinculacion`** responde `200 OK` con exactamente el mismo `reciboConsumoId` y `fechaConsumoUtc`.
- **Errores (`application/problem+json` con propiedad `codigo` en rechazos de dominio y validación; `401`/`403` de autenticación/autorización S2S provienen del middleware de ASP.NET Core con cuerpo vacío por defecto):**
  | HTTP | `codigo` | Condición |
  | :--- | :--- | :--- |
  | `400` | `SOLICITUD_INVALIDA` / códigos por regla (`AUTORIZACION_OTP_ID_REQUERIDA`, `USUARIO_ID_REQUERIDO`, `OPERACION_OTP_REQUERIDA`, `OPERACION_OTP_INVALIDA`, `RECURSO_TIPO_REQUERIDO`, `RECURSO_TIPO_LONGITUD_EXCEDIDA`, `RECURSO_ID_REQUERIDO`, `HUELLA_PAYLOAD_REQUERIDA`, `HUELLA_PAYLOAD_LONGITUD_EXCEDIDA`, `CODIGO_OTP_REQUERIDO`, `CODIGO_OTP_LONGITUD_EXCEDIDA`, `CLAVE_IDEMPOTENCIA_REQUERIDA`, `CLAVE_IDEMPOTENCIA_LONGITUD_EXCEDIDA`, `CORRELATION_ID_REQUERIDO`, `CORRELATION_ID_LONGITUD_EXCEDIDA`) | Faltan `Idempotency-Key`, `X-Correlation-Id` o campos inválidos del cuerpo. |
  | `401` | *(cuerpo vacío por defecto)* | Falta o es inválido el token S2S (middleware de ASP.NET Core; nunca por fallo OTP). |
  | `403` | *(cuerpo vacío por defecto)* | `client_id`/`azp` fuera de `ClientesInternosPermitidos` (middleware de autorización S2S de ASP.NET Core). |
  | `403` | `OTP_BLOQUEADO` | 3.er fallo consecutivo (dispara bloqueo 15 min + `EventoSeguridadOTP`) o usuario con bloqueo vigente (`application/problem+json`). |
  | `404` | `OTP_NO_ENCONTRADO` | `autorizacionOtpId` no existe (`application/problem+json`). |
  | `409` | `OTP_IDEMPOTENCIA_CONFLICTO` | `Idempotency-Key` reutilizada con distinta `huellaVinculacion` (`application/problem+json`). |
  | `409` | `OTP_YA_CONSUMIDO` | El OTP ya fue consumido previamente con otra `Idempotency-Key` (`application/problem+json`). |
  | `410` | `OTP_EXPIRADO` | La vigencia de 5 minutos UTC fue superada (`application/problem+json`). |
  | `422` | `OTP_INVALIDO` | Código incorrecto o tupla de vinculación distinta en intentos 1–2 (nunca `401`; `application/problem+json`). |

---

### 3.3 Consulta interna de conciliación — `GET /internal/v1/otp/consumos/{claveIdempotencia}`

Endpoint de solo lectura (`.AsNoTracking()`) para conciliar consumos tras pérdidas de respuesta o *timeouts*. Jamás recibe ni devuelve el código OTP ni su hash.

- **Autenticación:** Política S2S `ServicioInterno`.
- **Resolución:** busca por `clave_idempotencia == {claveIdempotencia}`; si no existe coincidencia exacta y la clave sigue el formato canónico `otp-{guid}` (32 hex o GUID con guiones), consulta de respaldo por `id == {guid}`.
- **Respuesta `200 OK` (`application/json`):**
  ```json
  {
    "estado": "CONSUMIDO",
    "reciboConsumoId": "01950000-0000-7000-8000-000000009555",
    "autorizacionOtpId": "01950000-0000-7000-8000-000000009001",
    "claveIdempotencia": "otp-01950000000070008000000000009001",
    "huellaVinculacion": "64-hex-chars-sha256",
    "fechaConsumoUtc": "2026-12-20T14:01:12Z"
  }
  ```
  - Valores posibles de `estado`: `CONSUMIDO`, `PENDIENTE`, `EXPIRADO`, `BLOQUEADO`.
  - Cuando no ha sido consumido, `reciboConsumoId` y `fechaConsumoUtc` son `null`.
- **Errores:**
  - `400 SOLICITUD_INVALIDA` (`application/problem+json`) cuando `{claveIdempotencia}` es una clave en blanco (ej. `%20`).
  - `401` (cuerpo vacío por defecto, middleware de autenticación S2S de ASP.NET Core).
  - `403` (cuerpo vacío por defecto, middleware de autorización S2S de ASP.NET Core cuando el cliente no está permitido).
  - `404` por *routing* cuando la ruta se invoca sin segmento `{claveIdempotencia}`.
  - `404 OTP_CONSUMO_NO_ENCONTRADO` (`application/problem+json`) cuando la clave no corresponde a ningún consumo ni autorización.

---

## 4. Evento de seguridad `EventoSeguridadOTP` (para `MS-AUD`)

Publicado en modo ***fire-and-forget*** cuando una autorización OTP alcanza el 3.er fallo consecutivo o recibe un intento bajo bloqueo vigente. Si el broker no está disponible, `MS-PLT` registra el fallo en log estructurado y responde igualmente `403 OTP_BLOQUEADO`.

- **Exchange RabbitMQ:** `Ascenso.Plataforma:EventoSeguridadOTP`
- **Message URN (`[MessageUrn]`):** `urn:message:Ascenso.Plataforma:EventoSeguridadOTP`
- **Productor:** `ms-plt`
- **Sobre JSON canónico (cero secretos, cero código OTP ni hash):**
  ```json
  {
    "eventId": "01950000-0000-7000-8000-000000009800",
    "occurredAt": "2026-12-20T14:02:30Z",
    "correlationId": "01950000-0000-7000-8000-000000009801",
    "producer": "ms-plt",
    "aggregateId": "01950000-0000-7000-8000-000000009001",
    "aggregateVersion": 4,
    "payload": {
      "autorizacionOtpId": "01950000-0000-7000-8000-000000009001",
      "usuarioId": "01950000-0000-7000-8000-000000000099",
      "operacion": "CONFIRMAR_DESEMBOLSO",
      "recursoTipo": "DESEMBOLSO",
      "recursoId": "01950000-0000-7000-8000-000000000010",
      "motivoEvento": "OTP_BLOQUEADO_INTENTOS_FALLIDOS",
      "intentosFallidos": 3,
      "bloqueadoHastaUtc": "2026-12-20T14:17:30Z",
      "ipSolicitud": "10.0.0.5"
    }
  }
  ```
- **Valores de `motivoEvento`:**
  - `OTP_BLOQUEADO_INTENTOS_FALLIDOS`
  - `OTP_INTENTO_BAJO_BLOQUEO_VIGENTE`
- **Regla de `correlationId`:** si el encabezado `X-Correlation-Id` es un GUID válido, se propaga tal cual; si no es GUID, `MS-PLT` usa `autorizacionOtpId` como respaldo en `EventoSeguridadOTP`.
- **Nota de integración para `MS-AUD`:** `MS-PLT` publica en este intercambio dedicado (sin contaminar `Ascenso.Auditoria:DecisionAuditable`) para que `MS-AUD` pueda enlazar una cola consumidora con `ConfigureConsumeTopology = false` y `Bind("Ascenso.Plataforma:EventoSeguridadOTP")` cuando habilite la ingesta de eventos de seguridad OTP.
