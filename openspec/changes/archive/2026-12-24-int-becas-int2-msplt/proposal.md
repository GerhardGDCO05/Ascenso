# Propuesta: Integración MS-PLT ↔ MS-BEC (OTP Transaccional y Eventos Académicos)

## Why

`MS-BEC` ya implementa en su código el cliente HTTP `OtpClient` para operaciones críticas (`RF-20` confirmación de desembolsos, `RF-22` revocación definitiva y modificación de datos de pago) y publica vía Outbox transaccional los 4 eventos de seguimiento académico (`RF-24` / `RF-25`), pero `MS-PLT` aún carece de la contraparte productiva para emitir, consumir y conciliar autorizaciones OTP (`RN-PLT-03`) y para consumir de forma idempotente esos eventos académicos cerrando plazos vigilados (`RN-PLT-06`) y alertando a coordinadores y beneficiarios (`RN-BEC-05`). Integrar ambos bloques ahora en una sola propuesta coherente y ejecutable en dos olas desbloquea de extremo a extremo el ciclo financiero y académico entre `MS-PLT` y `MS-BEC` sin alterar ningún otro microservicio ni la infraestructura compartida.

## What Changes

### Bloque A — OTP Transaccional (`RN-PLT-03`)
- **Dominio y Persistencia (`AutorizacionOTP`):** Incorporar el agregado raíz `AutorizacionOTP` en `Ascenso.Plataforma.Domain` con ciclo de vida (`PENDIENTE`, `CONSUMIDA`, `EXPIRADA`, `BLOQUEADA`), vinculación criptográfica canónica (`huella_vinculacion` SHA-256 sobre `(autorizacionOtpId, usuarioId, operacion, recursoTipo, recursoId, huellaPayload)`), almacenamiento exclusivo de hash seguro con salt (nunca código en texto plano ni en logs), límite de 3 intentos fallidos, vigencia de 5 minutos UTC y bloqueo de 15 minutos UTC, persistido en `plataforma.autorizaciones_otp` mediante una migración EF Core nueva.
- **Emisión pública (`POST /api/v1/otp/solicitar`):** Endpoint protegido con JWT de usuario autenticado (`usuarioId` extraído siempre del claim `sub`, nunca del cuerpo), validación de las operaciones críticas permitidas (`CONFIRMAR_DESEMBOLSO`, `REVOCAR_BECA`, `MODIFICAR_DATOS_PAGO`), rechazo `403 Forbidden` (`OTP_BLOQUEADO`) si el usuario tiene bloqueo activo de 15 minutos, generación de código numérico criptográfico de 6 dígitos (`RandomNumberGenerator`), resolución de correo desde el claim `email` del JWT con respaldo en `plataforma.usuarios`, envío vía `IServicioCorreoElectronico` y respuesta `201 Created` con `{ autorizacionOtpId, fechaExpiracionUtc }`.
- **Consumo atómico e idempotente (`POST /internal/v1/otp/consumir`):** Endpoint interno protegido con política S2S de `MS-PLT`, exigiendo `Idempotency-Key` y `X-Correlation-Id`, compatible 100 % con `OtpClient.cs` de `MS-BEC`. Ejecuta bloqueo pesimista PostgreSQL (`FOR UPDATE` sin subconsultas), garantía de unicidad sobre `clave_idempotencia` y validación de `huellaVinculacion`:
  - `200 OK` retrocompatible con `OtpClient.cs` devolviendo recibo verificable `{ consumido: true, reciboConsumoId, autorizacionOtpId, claveIdempotencia, huellaVinculacion, fechaConsumoUtc }` (repetible de forma idempotente con el mismo `reciboConsumoId` ante misma clave y misma huella).
  - `409 Conflict` (`OTP_IDEMPOTENCIA_CONFLICTO`) cuando se reutiliza `Idempotency-Key` con distinta `huellaVinculacion`, y `409 Conflict` (`OTP_YA_CONSUMIDO`) cuando el OTP ya fue consumido con otra clave.
  - `422 Unprocessable Entity` (`OTP_INVALIDO`) en fallos de código o vinculación en intentos 1–2 (**nunca `401`**, para no invalidar el *Service Token* en `TokenServicioDelegatingHandler` de `MS-BEC`).
  - `403 Forbidden` (`OTP_BLOQUEADO`) al 3.er fallo consecutivo o bloqueo vigente de 15 minutos, acompañado de publicación *fire-and-forget* de `EventoSeguridadOTP` compatible con `MS-AUD`.
  - `404 Not Found` (`OTP_NO_ENCONTRADO`) para OTP inexistente y `410 Gone` (`OTP_EXPIRADO`) para OTP vencido (> 5 minutos).
- **Consulta de conciliación (`GET /internal/v1/otp/consumos/{claveIdempotencia}`):** Endpoint interno S2S de solo lectura que nunca recibe ni devuelve el código OTP ni su hash y responde `200 OK` con `{ estado, reciboConsumoId, autorizacionOtpId, claveIdempotencia, huellaVinculacion, fechaConsumoUtc }` (`CONSUMIDO | PENDIENTE | EXPIRADO | BLOQUEADO`) o `404 Not Found`.

### Bloque B — Consumo Idempotente de Eventos Académicos de `MS-BEC` (`RN-PLT-06`, `RN-BEC-05`)
- **Topología MassTransit/RabbitMQ e Inbox de negocio por `eventId`:** Suscribir `MS-PLT` a los 4 intercambios reales de `MS-BEC` (`Ascenso.Becas:ReporteAcademicoEntregado`, `Ascenso.Becas:AlertaReporteAcademicoTardio`, `Ascenso.Becas:EvaluacionPermanenciaRegistrada` y `Ascenso.Becas:ConsecuenciaPermanenciaAplicada`) usando `[MessageUrn]` + `ConfigureConsumeTopology = false` + `Bind(...)` (mismo patrón probado en `MS-AUD`), con tabla de deduplicación por `eventId` (índice único en esquema `plataforma`) dentro de la misma transacción para garantizar idempotencia estricta aunque RabbitMQ reentregue el mensaje con distinto `MessageId` de transporte.
- **Generalización retrocompatible de `PlazoVigilado` y enums de notificación:** Extender aditivamente `TipoHitoNotificacion` y `TipoPlazoVencimiento` en `VARCHAR` MAYÚSCULAS; hacer anulables las columnas exclusivas de comité en `plataforma.plazos_vigilados` (`convocatoria_id`, `codigo_expediente`, `nombre_programa`) con restricciones `CHECK` protegidas ante `NULL` (`IS NOT NULL`); añadir columnas opcionales `beca_id` y `periodo_academico_id` para vigilar y cerrar plazos de entrega de reporte académico (`RN-PLT-06`) sin afectar ningún flujo de `RF-31`.
- **Matriz de 4 consumidores con patrón lector tolerante:**
  - `ReporteAcademicoEntregado`: marca cumplido el `PlazoVigilado` activo por `(BecaId, PeriodoAcademicoId)` y emite notificación de confirmación de recepción si existe `PostulanteEstudianteId?` opcional o `UsuarioDestinatarioId` asociado al plazo (de lo contrario registra `Warning` estructurado sin fallar la cola).
  - `AlertaReporteAcademicoTardio`: resuelve usuarios activos con rol `COORDINADOR_PROGRAMA` asignados al `ProgramaBecaId` en `plataforma.asignaciones_roles` y despacha `Notificacion` + correo de alerta (`RN-BEC-05`).
  - `EvaluacionPermanenciaRegistrada`: ante `CumpleCondiciones == false`, alerta a los coordinadores del `ProgramaBecaId?` cuando esté informado (o registra deduplicación + `Warning` si falta hoy); ante `CumpleCondiciones == true`, solo registra deduplicación.
  - `ConsecuenciaPermanenciaAplicada`: procesa de forma idempotente; para `LLAMADO_ATENCION` notifica cuando `PostulanteEstudianteId?` esté disponible; para `SUSPENSION` / `REVOCACION` aplica deduplicación por `(correlationId, becaId)` evitando avisos dobles con eventos de ciclo de vida de beca y sin inventar transiciones locales.

### Contratos Documentales y Plan en Dos Olas
- Documentar los contratos estables de `MS-PLT` en `docs/contratos/ms-plt/otp-consumo.md` y `docs/contratos/ms-plt/eventos-academicos-becas.md`.
- Organizar la implementación en `tasks.md` en **2 olas secuenciales** dentro de la misma rama (`Ola 1`: Bloque A OTP + migración + pruebas; `Ola 2`: Bloque B Eventos Académicos + migración/extensión + pruebas + contratos + compuerta final).

## Capabilities

### New Capabilities
- `ms-plt/otp-transaccional`: Ciclo de vida completo de autorizaciones OTP transaccionales (`RN-PLT-03`), incluyendo emisión pública con entrega por correo, consumo interno atómico e idempotente con recibo verificable, bloqueo temporal de 15 minutos con publicación de `EventoSeguridadOTP` y consulta interna de conciliación.
- `ms-plt/eventos-academicos-becas`: Consumo idempotente por `eventId` de los 4 eventos académicos de `MS-BEC` sobre RabbitMQ/MassTransit, cierre de plazos vigilados de reporte académico (`RN-PLT-06`) y generación tolerante de alertas y notificaciones de seguimiento y permanencia (`RN-BEC-05`).

### Modified Capabilities
<!-- Ninguna capacidad existente cambia sus requisitos observables: la generalización de PlazoVigilado y la extensión de enums son aditivas y conservan intacto el comportamiento de ms-plt/comunicacion-comite. -->

## Impact

- **Código afectado (alcance exclusivo futuro):** `Apps/services/ms-plt/` (`Ascenso.Plataforma.Domain`, `Ascenso.Plataforma.Application`, `Ascenso.Plataforma.Infrastructure`, `Ascenso.Plataforma.Api` y los 4 proyectos bajo `Apps/services/ms-plt/tests/`).
- **Base de datos:** Nuevas migraciones EF Core sobre el esquema `plataforma` (sin editar migraciones previas) para `autorizaciones_otp`, `eventos_integracion_procesados` y extensión retrocompatible de `plazos_vigilados`.
- **Contratos y documentación:** Creación de `docs/contratos/ms-plt/otp-consumo.md` y `docs/contratos/ms-plt/eventos-academicos-becas.md` y artefactos OpenSpec en `openspec/changes/int-becas-int2-msplt/`.
- **Aislamiento garantizado:** Cero cambios en `Apps/services/ms-becas/`, `Apps/services/ms-aud/`, `frontend/`, `compose.yaml`, `deploy/keycloak/` ni en `packages.lock.json` (`--locked-mode`).
