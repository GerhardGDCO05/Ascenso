# Diseño Técnico: Integración MS-PLT ↔ MS-BEC (OTP Transaccional y Eventos Académicos)

## Context

Ver `proposal.md` para el problema de negocio y el alcance. Este diseño detalla cómo implementar en `Apps/services/ms-plt/` los dos bloques de integración pendientes con `MS-BEC` respetando la Arquitectura Hexagonal, Clean Architecture, DDD táctico (`ascenso-ingenieria-ddd`), las reglas de `openspec/config.yaml` y las pruebas de arquitectura existentes (`DependenciasEntreCapasTests`, `EncapsulamientoTests`).

### Estado actual verificado en el repositorio
- **`MS-PLT` (`Apps/services/ms-plt/`):**
  - Persistencia en PostgreSQL bajo esquema `plataforma` (`PlataformaDbContext`), con MassTransit EF Core Outbox/Inbox (`inbox_state`, `outbox_message`, `outbox_state`) y 6 migraciones ya aplicadas.
  - Seguridad HTTP: `AddJwtBearer` (`MapInboundClaims = false`, `NameClaimType = "sub"`, `RoleClaimType = "roles"`), políticas PBAC en `PoliticasPermisosPlataforma` y `OpcionesSeguridadPlataforma.ExigirAutenticacionContratosInternos` (default `true`). Hoy `PeriodosAcademicosInternosController` valida autenticación interna comprobando `User.Identity?.IsAuthenticated == true` y devolviendo `401 NO_AUTENTICADO`.
  - Comunicaciones (`RF-31`): `Notificacion`, `PlazoVigilado`, `ConfiguracionRecordatorio`, `RegistroRecordatorio`, `IServicioCorreoElectronico` (`ServicioCorreoSmtp` / `ServicioCorreoSinOperacion`), `IResolvedorDestinatarioCorreo` (`ResolvedorDestinatarioCorreoEf`) y `EnviarRecordatoriosPreventivosJob`.
  - Mensajería: `PublicadorEventosPlataformaMassTransit` + consumidores de comité (`MensajesEventosComite.cs` con `[MessageUrn]`).
- **`MS-BEC` (`Apps/services/ms-becas/`):**
  - `OtpClient.cs` consume `POST internal/v1/otp/consumir` enviando `Authorization: Bearer <service-token>`, `X-Correlation-Id`, `Idempotency-Key: otp-{autorizacionOtpId:N}` y JSON `{ autorizacionOtpId, usuarioId, operacion, recursoTipo, recursoId, huellaPayload, codigo }`. Espera `200 OK` con `{ consumido: true, ... }` (o `204`) y lee `codigo`/`code` en respuestas `4xx`.
  - `TokenServicioDelegatingHandler.cs` invalida el *Service Token* en caché si recibe `401 Unauthorized`.
  - `RegistroMensajeria.cs` + `EventosSalida.cs` publican `EventoIntegracion<T>` sobre los intercambios `Ascenso.Becas:ReporteAcademicoEntregado`, `Ascenso.Becas:AlertaReporteAcademicoTardio`, `Ascenso.Becas:EvaluacionPermanenciaRegistrada` y `Ascenso.Becas:ConsecuenciaPermanenciaAplicada`.
- **`MS-AUD` (`Apps/services/ms-aud/`):**
  - Consume los eventos de `MS-BEC` mediante clases locales con `[MessageUrn("Ascenso.Becas.Application.IntegracionEventos:EventoIntegracion[[Ascenso.Becas.Application.IntegracionEventos:<Payload>]]")]`, `ConfigureConsumeTopology = false` y `Bind("Ascenso.Becas:<Payload>")`.
  - **Hallazgo crítico:** `MS-AUD` aún **no** tiene consumidor de `EventoSeguridadOTP` y su consumidor `DecisionAuditableConsumidor` solo acepta los 9 códigos de `CodigoTipoAccionAuditoria` (rechazando cualquier otro valor hacia `ms-aud.registro-auditoria_error`).

## Goals / Non-Goals

**Goals:**
- Implementar Bloque A (OTP Transaccional `RN-PLT-03`) con dominio puro en español, hash criptográfico salteado, bloqueo pesimista `FOR UPDATE` sin subconsultas, recibo de consumo idempotente, conciliación `GET` sin exposición de secretos y publicación *fire-and-forget* de `EventoSeguridadOTP`.
- Implementar Bloque B (Eventos Académicos de `MS-BEC`) con compatibilidad 100 % de URN/exchange con `MS-BEC`, deduplicación transaccional por `eventId`, generalización retrocompatible de `PlazoVigilado` y consumidores con patrón lector tolerante.
- Reutilizar infraestructura existente de `MS-PLT` (`PlataformaDbContext`, `IUnitOfWork`, `IServicioCorreoElectronico`, `IResolvedorDestinatarioCorreo`, `ManejadorExcepcionesDominio`, `PlataformaWebApplicationFactory`) sin incorporar nuevos paquetes NuGet (`--locked-mode`).
- Permitir ejecución incremental en **2 olas** dentro de la rama `feature/ms-plt-integracion-becas` (Ola 1: OTP; Ola 2: Eventos Académicos + contratos + compuerta final).

**Non-Goals:**
- Modificar `Apps/services/ms-becas/`, `Apps/services/ms-aud/`, `frontend/`, `compose.yaml` ni `deploy/keycloak/`.
- Implementar el consumidor de `EventoSeguridadOTP` dentro de `MS-AUD` o nuevos mappers/scopes en Keycloak.
- Implementar transacciones distribuidas (2PC) entre `MS-BEC` y `MS-PLT`, o el evento especulativo `PlazoBecaVigilado` que `MS-BEC` aún no publica.

## Decisions

### D1. Modelo de Dominio OTP (`Domain/SeguridadOtp/`)
- **Decisión:** Crear el módulo `Domain/SeguridadOtp/` con:
  - Agregado raíz `AutorizacionOTP : AggregateRoot` (hereda de `EntidadAuditable`, UUIDv7, **cero setters públicos**, máquina de estados centralizada en método privado `TransicionarEstado(EstadoOtp nuevoEstado, DateTimeOffset ahoraUtc, Guid actorId)`).
  - Enumeraciones en español mapeadas a `VARCHAR` MAYÚSCULAS:
    - `TipoOperacionOtp`: `ConfirmarDesembolso` (`CONFIRMAR_DESEMBOLSO`), `RevocarBeca` (`REVOCAR_BECA`), `ModificarDatosPago` (`MODIFICAR_DATOS_PAGO`).
    - `EstadoOtp`: `Pendiente` (`PENDIENTE`), `Consumida` (`CONSUMIDA`), `Expirada` (`EXPIRADA`), `Bloqueada` (`BLOQUEADA`).
    - `CanalOtp`: `CorreoElectronico` (`CORREO_ELECTRONICO`).
  - Servicio de dominio puro y sin estado `CalculadorHuellaVinculacionOtp` que calcula la huella canónica SHA-256 (hexadecimal minúsculas, 64 caracteres) sobre:
    `"{autorizacionOtpId:D}|{usuarioId:D}|{operacionCodigo}|{recursoTipoNormalizado}|{recursoId:D}|{huellaPayloadLimpio}"`.
  - Excepciones heredando exclusivamente de `DomainException` (ya traducida por `ManejadorExcepcionesDominio` a `ProblemDetails` con `codigo`):
    - `OtpBloqueadoException` → `403`, `OTP_BLOQUEADO`
    - `OtpInvalidoException` → `422`, `OTP_INVALIDO`
    - `OtpNoEncontradoException` → `404`, `OTP_NO_ENCONTRADO`
    - `OtpExpiradoException` → `410`, `OTP_EXPIRADO`
    - `OtpYaConsumidoException` → `409`, `OTP_YA_CONSUMIDO`
    - `OtpIdempotenciaConflictoException` → `409`, `OTP_IDEMPOTENCIA_CONFLICTO`
    - `OtpConsumoNoEncontradoException` → `404`, `OTP_CONSUMO_NO_ENCONTRADO`
    - `OtpCorreoNoDisponibleException` → `422`, `OTP_CORREO_NO_DISPONIBLE`
- **Alternativa descartada:** Reutilizar excepciones genéricas o devolver DTOs con banderas de error desde el controlador. Se descartó porque `ManejadorExcepcionesDominio` ya garantiza `ProblemDetails` homogéneo con propiedad `codigo` compatible con `OtpClient.LeerError`.

### D2. Generación Criptográfica, Hashing con Salt y Resolución de Correo
- **Decisión:** Definir el puerto `IProveedorCodigoOtp` en `Application/SeguridadOtp/Interfaces/` con implementación productiva `ProveedorCodigoOtpCriptografico` en `Infrastructure/Adapters/Seguridad/`:
  - Generación de 6 dígitos con `RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture)`.
  - Hash seguro con salt aleatorio de 16 bytes usando PBKDF2-SHA256 (`Rfc2898DeriveBytes.Pbkdf2`, ≥ 100 000 iteraciones, formato versionado `v1$<iteraciones>$<saltBase64>$<hashBase64>`) y verificación en tiempo constante (`CryptographicOperations.FixedTimeEquals`).
  - Nunca se persiste el código en texto plano ni se escribe en logs o excepciones.
- **Resolución de correo en `POST /api/v1/otp/solicitar`:**
  - `usuarioId` se lee siempre desde `IUsuarioActual.UsuarioId` (claim `sub`), jamás del body.
  - Extender `IUsuarioActual` de forma aditiva (con implementación por defecto `string? CorreoElectronico => null;` para no romper dobles existentes) e implementarlo en `UsuarioActualJwt` leyendo claim `email` (o `ClaimTypes.Email`).
  - Si `CorreoElectronico` no viene en el JWT, hacer fallback a `IResolvedorDestinatarioCorreo.ResolverPorUsuarioIdAsync(usuarioId, ct)` contra `plataforma.usuarios` + `plataforma.personas` (verificando usuario activo). Si tampoco existe correo utilizable, rechazar con `422 OTP_CORREO_NO_DISPONIBLE` sin persistir una autorización huérfana.
  - El correo se envía a través de `IServicioCorreoElectronico.EnviarAsync(...)`. Si el envío falla, la transacción no confirma una autorización inservible (o falla limpiamente propagando error sin exponer el código).
- **Alternativa descartada:** Usar SHA-256 simple sin salt para códigos de 6 dígitos (vulnerable a fuerza bruta trivial sobre espacio de 10⁶). PBKDF2-SHA256 con salt único por OTP está disponible nativamente en .NET 10 sin paquetes adicionales.

### D3. Autenticación Interna S2S en `/internal/v1/otp/...`
- **Decisión:** Reutilizar el esquema JWT Bearer de `Program.cs` y agregar en `PoliticasPermisosPlataforma` la política dedicada `ServicioInterno` (y en `OpcionesSeguridadPlataforma` una lista opcional `ClientesInternosPermitidos`, vacía por defecto).
  - Cuando `ExigirAutenticacionContratosInternos == true` (default productivo), la política exige `User.Identity.IsAuthenticated == true` (respondiendo `401 NO_AUTENTICADO` si falta el Bearer token) y, si `ClientesInternosPermitidos` tiene entradas configuradas (ej. `ms-bec-internal`), valida que el claim `client_id` o `azp` pertenezca a la lista (`403 PERMISO_DENEGADO` si no coincide).
  - Esto mantiene compatibilidad total con el token real emitido hoy por Keycloak para `ms-bec-internal` (`deploy/keycloak/ascenso-realm.json` incluye `client_id: "ms-bec-internal"` y scopes `becas.internal.read`, `postulaciones.internal.*`, `ascenso-permissions`, sin exigir scopes nuevos ni editar `deploy/keycloak/`).
  - **Regla estricta:** Los controladores internos OTP **jamás** devuelven `401` por errores de validación OTP; los fallos de código o vinculación en intentos 1–2 siempre devuelven `422 OTP_INVALIDO`.
- **Alternativa descartada:** Exigir un scope nuevo (`plataforma.internal.write`) o permiso PBAC nuevo en el token S2S. Se descartó porque obligaría a modificar `deploy/keycloak/ascenso-realm.json`, explícitamente fuera de alcance.

### D4. Persistencia, Bloqueo Pesimista (`FOR UPDATE`) e Idempotencia de Consumo y Conciliación
- **Decisión:** Nueva tabla `plataforma.autorizaciones_otp`:
  - Columnas: `id` (PK `uuid`), `usuario_id` (`uuid`), `operacion` (`varchar(40)`), `recurso_tipo` (`varchar(40)`), `recurso_id` (`uuid`), `huella_payload` (`varchar(128)`), `huella_vinculacion` (`varchar(64)`), `codigo_hash` (`varchar(256)`), `canal` (`varchar(40)`), `estado` (`varchar(20)`), `fecha_generacion` (`timestamptz`), `fecha_expiracion` (`timestamptz`), `fecha_consumo` (`timestamptz` null), `intentos_fallidos` (`int`), `max_intentos` (`int`), `bloqueado_hasta` (`timestamptz` null), `ip_solicitud` (`varchar(64)` null), `recibo_consumo_id` (`uuid` null), `clave_idempotencia` (`varchar(128)` null), más columnas de auditoría (`fecha_creacion`, `usuario_creacion_id`, `fecha_ultima_modificacion`, `usuario_modificacion_id`, `version`).
  - Índices:
    - `ux_autorizaciones_otp_clave_idempotencia` (único parcial `WHERE clave_idempotencia IS NOT NULL`).
    - `ix_autorizaciones_otp_usuario_bloqueo` sobre `(usuario_id, bloqueado_hasta)` para validar el bloqueo de 15 minutos en `O(log n)`.
  - Restricciones `CHECK` con guardas `IS NOT NULL` explícitas (`ascenso-ingenieria-ddd` §5.3):
    - `ck_autorizaciones_otp_estado`: `estado IN ('PENDIENTE', 'CONSUMIDA', 'EXPIRADA', 'BLOQUEADA')`.
    - `ck_autorizaciones_otp_operacion`: `operacion IN ('CONFIRMAR_DESEMBOLSO', 'REVOCAR_BECA', 'MODIFICAR_DATOS_PAGO')`.
    - `ck_autorizaciones_otp_intentos`: `intentos_fallidos >= 0 AND max_intentos > 0`.
    - `ck_autorizaciones_otp_consumo_completo`: `(estado <> 'CONSUMIDA') OR (recibo_consumo_id IS NOT NULL AND clave_idempotencia IS NOT NULL AND fecha_consumo IS NOT NULL)`.
    - `ck_autorizaciones_otp_bloqueo_fecha`: `(estado <> 'BLOQUEADA') OR (bloqueado_hasta IS NOT NULL)`.
- **Algoritmo atómico en `ConsumirOtpCommandHandler` (dentro de `IUnitOfWork.EjecutarEnTransaccionAsync`):**
  1. Validar encabezados `Idempotency-Key` y `X-Correlation-Id` y cuerpo con `FluentValidation` (`400`).
  2. Calcular `huellaVinculacionSolicitada` con `CalculadorHuellaVinculacionOtp`.
  3. Buscar si `claveIdempotencia` ya existe en `plataforma.autorizaciones_otp`:
     - Si existe y `HuellaVinculacion == huellaVinculacionSolicitada` → retornar `200 OK` con el **mismo `reciboConsumoId`**.
     - Si existe y `HuellaVinculacion != huellaVinculacionSolicitada` → lanzar `409 OTP_IDEMPOTENCIA_CONFLICTO`.
  4. Adquirir lock pesimista sobre la fila de `AutorizacionOTP` mediante `FromSqlInterpolated($"SELECT * FROM plataforma.autorizaciones_otp WHERE id = {autorizacionOtpId} FOR UPDATE").ToListAsync(ct)` (**sin** encadenar `.Where()` ni `.OrderBy()` encima para evitar subconsultas EF Core) y tomar `SingleOrDefault()`.
  5. Si no existe → lanzar `404 OTP_NO_ENCONTRADO`.
  6. Reevaluar idempotencia sobre la fila bloqueada (cubre carrera concurrente con la misma `Idempotency-Key` sobre el mismo OTP): si `Estado == Consumida` y `ClaveIdempotencia == claveIdempotencia` → comparar `HuellaVinculacion` (`200 OK` mismo recibo o `409 OTP_IDEMPOTENCIA_CONFLICTO`).
  7. Si `Estado == Consumida` (otra clave) → lanzar `409 OTP_YA_CONSUMIDO`.
  8. Si `Estado == Bloqueada` o existe bloqueo vigente del usuario (`bloqueado_hasta > ahoraUtc`) → disparar publicación *fire-and-forget* de `EventoSeguridadOTP` y lanzar `403 OTP_BLOQUEADO`.
  9. Si `Estado == Expirada` o `ahoraUtc > FechaExpiracion` → marcar `Expirada`, persistir (`GuardarCambiosAsync`) y lanzar `410 OTP_EXPIRADO`.
  10. Validar coincidencia exacta de `HuellaVinculacion` y verificación en tiempo constante del código contra `CodigoHash`:
      - Si falla: invocar `autorizacion.RegistrarIntentoFallido(ahoraUtc, actorSistema)` y persistir dentro de la transacción. Si alcanzó el 3.er fallo (`Estado == Bloqueada`, `bloqueado_hasta = ahoraUtc + 15 min`), confirmar transacción, publicar *fire-and-forget* `EventoSeguridadOTP` y lanzar `403 OTP_BLOQUEADO`; en intentos 1–2 confirmar incremento de intentos y lanzar `422 OTP_INVALIDO`.
      - Si es válido: invocar `autorizacion.Consumir(reciboConsumoId, claveIdempotencia, ahoraUtc, actorSistema)`, confirmar transacción (si ocurre colisión concurrente de índice único `ux_autorizaciones_otp_clave_idempotencia` por carrera entre dos OTP distintos con misma clave, traducir a `409 OTP_IDEMPOTENCIA_CONFLICTO`) y devolver `200 OK` con `{ consumido: true, reciboConsumoId, autorizacionOtpId, claveIdempotencia, huellaVinculacion, fechaConsumoUtc }`.
- **Conciliación `GET /internal/v1/otp/consumos/{claveIdempotencia}` (`.AsNoTracking()`):**
  - Consulta 1: buscar por `clave_idempotencia == claveIdempotencia`.
  - Consulta 2 (respaldo de conciliación para estados no consumidos o consumidos por otra clave): si no hubo coincidencia exacta y `claveIdempotencia` tiene formato canónico `otp-{guid}` (32 dígitos hexadecimales o GUID con guiones, el formato emitido por `OtpClient.cs`), buscar por `id == parsedGuid`.
  - Mapeo de `estado` de salida: `CONSUMIDA` → `"CONSUMIDO"`, `BLOQUEADA` → `"BLOQUEADO"`, `EXPIRADA` o (`PENDIENTE` con `ahoraUtc > FechaExpiracion`) → `"EXPIRADO"`, `PENDIENTE` vigente → `"PENDIENTE"`. Devuelve `claveIdempotencia` real persistida (si ya fue consumido) o la solicitada (si no fue consumido), `reciboConsumoId`, `autorizacionOtpId`, `huellaVinculacion` y `fechaConsumoUtc` (`null` si no fue consumido). Si no existe registro → `404 OTP_CONSUMO_NO_ENCONTRADO`.

### D5. Publicación *fire-and-forget* de `EventoSeguridadOTP` Compatible con `MS-AUD`
- **Decisión:** Definir contrato cerrado `EventoSeguridadOtpMensaje` con `[MessageUrn("Ascenso.Plataforma:EventoSeguridadOTP")]` y exchange explícito `SetEntityName("Ascenso.Plataforma:EventoSeguridadOTP")` usando el mismo sobre JSON canónico de `MS-BEC`/`MS-AUD` (`eventId`, `occurredAt`, `correlationId`, `producer: "ms-plt"`, `aggregateId`, `aggregateVersion`, `payload`):
  - `payload` (cero secretos, cero código OTP ni hash): `{ autorizacionOtpId, usuarioId, operacion, recursoTipo, recursoId, motivoEvento: "OTP_BLOQUEADO_INTENTOS_FALLIDOS" | "OTP_INTENTO_BAJO_BLOQUEO_VIGENTE", intentosFallidos, bloqueadoHastaUtc, ipSolicitud }`.
  - Exponer puerto específico o método aditivo en `IPublicadorEventosPlataforma` (`PublicarEventoSeguridadOtpAsync`) con implementación MassTransit y *no-op* cuando `Mensajeria:Habilitada = false`.
  - Invocar siempre envuelto en `try/catch` en el handler de consumo para garantizar semántica *fire-and-forget* (si RabbitMQ no está disponible, se registra error estructurado y se responde igual `403 OTP_BLOQUEADO`).
- **Alternativa descartada:** Publicar en `Ascenso.Auditoria:DecisionAuditable` con un `tipoAccion` inventado. Se descartó porque el código real de `MS-AUD` (`CodigoTipoAccionAuditoria.cs`) rechaza cualquier valor distinto a los 9 tipos de decisión de negocio y enviaría cada evento a `ms-aud.registro-auditoria_error`.

### D6. Topología MassTransit/RabbitMQ y Deduplicación Transaccional de Eventos Académicos
- **Decisión:** Adoptar el patrón verificado en `MS-AUD` (`SeguimientoAcademicoMensajes.cs` + `DependencyInjection.cs`):
  - Contratos locales en `Infrastructure/Adapters/Mensajeria/Contratos/Becas/EventosAcademicosBecasMensajes.cs` con sobre `SobreEventoBecas<TPayload>` y `[MessageUrn]` exactos de `MS-BEC`:
    | Evento | Exchange RabbitMQ | `[MessageUrn]` exacto |
    | :--- | :--- | :--- |
    | `ReporteAcademicoEntregado` | `Ascenso.Becas:ReporteAcademicoEntregado` | `Ascenso.Becas.Application.IntegracionEventos:EventoIntegracion[[Ascenso.Becas.Application.IntegracionEventos:ReporteAcademicoEntregado]]` |
    | `AlertaReporteAcademicoTardio` | `Ascenso.Becas:AlertaReporteAcademicoTardio` | `Ascenso.Becas.Application.IntegracionEventos:EventoIntegracion[[Ascenso.Becas.Application.IntegracionEventos:AlertaReporteAcademicoTardio]]` |
    | `EvaluacionPermanenciaRegistrada` | `Ascenso.Becas:EvaluacionPermanenciaRegistrada` | `Ascenso.Becas.Application.IntegracionEventos:EventoIntegracion[[Ascenso.Becas.Application.IntegracionEventos:EvaluacionPermanenciaRegistrada]]` |
    | `ConsecuenciaPermanenciaAplicada` | `Ascenso.Becas:ConsecuenciaPermanenciaAplicada` | `Ascenso.Becas.Application.IntegracionEventos:EventoIntegracion[[Ascenso.Becas.Application.IntegracionEventos:ConsecuenciaPermanenciaAplicada]]` |
  - Endpoint receptor dedicado `ms-plt.eventos-academicos-becas` con `endpoint.ConfigureConsumeTopology = false`, `endpoint.Bind(...)` a los 4 intercambios y `UseMessageRetry` exponencial (ignorando errores de payload estructuralmente nulo/inválido).
  - Tabla nueva `plataforma.eventos_integracion_procesados`:
    - `event_id` (PK `uuid`, garantía única por `eventId` del sobre de negocio, independiente del `MessageId` de transporte).
    - `tipo_evento` (`varchar(80)`), `correlation_id` (`uuid`), `beca_id` (`uuid` null), `clave_deduplicacion_correlacion` (`varchar(120)` null, ej. `CONSECUENCIA_CICLO_VIDA:{correlationId:N}:{becaId:N}`), `fecha_procesamiento_utc` (`timestamptz`).
    - Índice único `ux_eventos_integracion_procesados_correlacion` parcial `WHERE clave_deduplicacion_correlacion IS NOT NULL` (o índice de búsqueda `(correlation_id, beca_id)`), que soporta la deduplicación por `(correlationId, becaId)` en `SUSPENSION` y `REVOCACION`.
  - Inserción del registro de evento procesado dentro de la **misma transacción** que el cierre de plazo / persistencia de notificaciones; si ocurre violación única por `event_id` (reentrega o concurrencia), el handler confirma idempotentemente sin repetir efectos.
- **Alternativa descartada:** Confiar solo en `inbox_state` de MassTransit. `inbox_state` deduplica por `MessageId` de transporte de MassTransit, no por el `eventId` del sobre cuando un productor o puente reenvía el mismo hecho con distinto `MessageId`. La tabla `eventos_integracion_procesados` cubre ambos escenarios.

### D7. Generalización Compatible de `PlazoVigilado`, Enums y Consumidores Tolerantes
- **Decisión:**
  - Extender `TipoPlazoVencimiento`: agregar `EntregaReporteAcademico = 2` (`"ENTREGA_REPORTE_ACADEMICO"`).
  - Extender `TipoHitoNotificacion`: agregar `ReporteAcademicoEntregado = 3` (`"REPORTE_ACADEMICO_ENTREGADO"`), `AlertaReporteAcademicoTardio = 4` (`"ALERTA_REPORTE_ACADEMICO_TARDIO"`), `EvaluacionPermanenciaIncumplimiento = 5` (`"EVALUACION_PERMANENCIA_INCUMPLIMIENTO"`), `ConsecuenciaPermanenciaAplicada = 6` (`"CONSECUENCIA_PERMANENCIA_APLICADA"`). Actualizar `Formatear*`/`Parsear*` en `ConfiguracionRecordatorioConfiguracion` y `NotificacionConfiguracion`.
  - Generalizar `PlazoVigilado` preservando 100 % la firma de `PlazoVigilado.Registrar(...)` para comité y añadiendo fábrica `PlazoVigilado.RegistrarReporteAcademico(...)`:
    - `ConvocatoriaId` → `Guid?`, `CodigoExpediente` → `string?`, `NombrePrograma` → `string?` (anulables en BD).
    - Nuevas propiedades: `BecaId` (`Guid?`, `beca_id`) y `PeriodoAcademicoId` (`Guid?`, `periodo_academico_id`).
    - `CHECK` constraints seguros ante `NULL`:
      - `ck_plazos_vigilados_datos_comite`: `(tipo_plazo <> 'EVALUACION_COMITE') OR (convocatoria_id IS NOT NULL AND codigo_expediente IS NOT NULL AND nombre_programa IS NOT NULL)`
      - `ck_plazos_vigilados_datos_academicos`: `(tipo_plazo <> 'ENTREGA_REPORTE_ACADEMICO') OR (beca_id IS NOT NULL AND periodo_academico_id IS NOT NULL)`
    - Índice parcial `ix_plazos_vigilados_beca_periodo` sobre `(tipo_plazo, beca_id, periodo_academico_id) WHERE beca_id IS NOT NULL AND periodo_academico_id IS NOT NULL`.
    - Ajustar `EnviarRecordatoriosPreventivosCommandHandler` para manejar `ConvocatoriaId` anulable filtrando exclusivamente plazos de `EvaluacionComite` con `ConvocatoriaId.HasValue`.
  - Añadir método aditivo en `Notificacion`: `Notificacion.CrearParaSeguimientoAcademico(...)` (sin alterar `CrearParaComite`) y constantes `EntidadTipoBeca = "BECA"`, `EntidadTipoReporteAcademico = "REPORTE_ACADEMICO"`, `EntidadTipoEvaluacionPermanencia = "EVALUACION_PERMANENCIA"`.
  - Resolución de coordinadores del programa: consulta dedicada `IResolvedorCoordinadoresPrograma` (implementación EF sobre `plataforma.usuarios` + `plataforma.asignaciones_roles` + `plataforma.personas`, `.AsNoTracking()`) filtrando `u.Estado == EstadoUsuario.Activo` y `u.Asignaciones.Any(a => a.CodigoRol == CatalogoRbacSistema.RolCoordinadorPrograma && a.ProgramaBecaId == programaBecaId)`, devolviendo `(UsuarioDestinatarioId, Email)` usando `KeycloakSubjectId` (si es GUID) con respaldo `Usuario.Id`.
  - Matriz de comportamiento tolerante de los 4 consumidores:
    1. `ReporteAcademicoEntregado`: marca `Cumplido = true` en todos los `PlazoVigilado` activos de tipo `ENTREGA_REPORTE_ACADEMICO` con `(BecaId, PeriodoAcademicoId)`. Resuelve destinatario desde `payload.PostulanteEstudianteId?` (opcional) o `UsuarioDestinatarioId` del plazo cerrado; si existe, crea `Notificacion` (`REPORTE_ACADEMICO_ENTREGADO`) + intenta correo; si no existe destinatario resoluble, registra log `Warning` estructurado y confirma.
    2. `AlertaReporteAcademicoTardio`: consulta coordinadores activos de `payload.ProgramaBecaId` vía `IResolvedorCoordinadoresPrograma` y para cada uno crea `Notificacion` (`ALERTA_REPORTE_ACADEMICO_TARDIO`, prioridad `Alta`) + intenta correo (reutilizando `EntregaCorreoHelper`). Si no hay coordinadores activos, registra `Warning` estructurado y confirma.
    3. `EvaluacionPermanenciaRegistrada`: si `CumpleCondiciones == true`, solo registra `eventId` en `eventos_integracion_procesados`. Si `CumpleCondiciones == false`, si `payload.ProgramaBecaId.HasValue` alerta a sus coordinadores activos (`EVALUACION_PERMANENCIA_INCUMPLIMIENTO`, prioridad `Alta`); si `ProgramaBecaId` falta hoy en `MS-BEC`, registra `eventId` + log `Warning` estructurado y confirma sin error.
    4. `ConsecuenciaPermanenciaAplicada`: normaliza `consecuenciaAplicada` en mayúsculas. Si es `LLAMADO_ATENCION`: notifica al destinatario (`CONSECUENCIA_PERMANENCIA_APLICADA`) cuando `payload.PostulanteEstudianteId.HasValue` (si falta, registra `eventId` + `Warning` estructurado). Si es `SUSPENSION` o `REVOCACION`: verifica/registra clave de deduplicación `(correlationId, becaId)` en `eventos_integracion_procesados` para no emitir avisos dobles con eventos de ciclo de vida de beca y nunca altera estado local de becas.

## Risks / Trade-offs

- **[Riesgo] `MS-AUD` aún no consume `EventoSeguridadOTP`** → **Mitigación:** Publicar en el intercambio dedicado `Ascenso.Plataforma:EventoSeguridadOTP` con sobre canónico y `[MessageUrn]` estable (sin tocar `Ascenso.Auditoria:DecisionAuditable`), en modo *fire-and-forget* resiliente a caídas del broker, dejando documentado el contrato exacto en `docs/contratos/ms-plt/otp-consumo.md` para que el equipo de `MS-AUD` enlace su cola cuando lo priorice.
- **[Riesgo] Campos opcionales aún ausentes en payloads actuales de `MS-BEC` (`postulanteEstudianteId` en reporte/consecuencia y `programaBecaId` en evaluación)** → **Mitigación:** Patrón lector tolerante con propiedades opcionales anulables + log `Warning` estructurado sin mandar mensajes a `*_error`; el cierre de `PlazoVigilado` y las alertas de entrega tardía funcionan de inmediato con los campos reales vigentes hoy en `MS-BEC`.
- **[Riesgo] Políticas S2S en entornos sin scopes dedicados de `MS-PLT` en `ascenso-realm.json`** → **Mitigación:** La política `ServicioInterno` valida autenticación Bearer por defecto (compatible con `ms-bec-internal` tal como existe hoy) y ofrece `Seguridad:ClientesInternosPermitidos` por configuración para endurecer el `client_id`/`azp` por ambiente sin alterar `deploy/keycloak/`.
- **[Riesgo] Colisión de pruebas existentes que usan `PlataformaWebApplicationFactory` sin BD** → **Mitigación:** Registrar dobles por defecto en `PlataformaWebApplicationFactory.RegistrarDoblesInfraestructuraPorDefecto` para todos los puertos nuevos (`IAutorizacionOtpRepository`, `IProveedorCodigoOtp`, `IEventoIntegracionProcesadoRepository`, `IResolvedorCoordinadoresPrograma`) asegurando 100 % verde en toda la suite de `ms-plt`.

## Migration Plan

1. **Ola 1 (Bloque A — OTP):** Generar una migración EF Core nueva (ej. `AgregarAutorizacionesOtp`) que crea `plataforma.autorizaciones_otp`, sus índices (`ux_autorizaciones_otp_clave_idempotencia`, `ix_autorizaciones_otp_usuario_bloqueo`) y sus restricciones `CHECK`, sin editar migraciones previas.
2. **Ola 2 (Bloque B — Eventos Académicos):** Generar una segunda migración EF Core nueva (ej. `AgregarEventosAcademicosYGeneralizarPlazos`) que crea `plataforma.eventos_integracion_procesados`, vuelve anulables `convocatoria_id`, `codigo_expediente` y `nombre_programa` en `plataforma.plazos_vigilados`, agrega `beca_id`, `periodo_academico_id`, índice parcial y restricciones `CHECK` compatibles con `NULL`.
3. **Rollback:** Ambas migraciones son aditivas/reversibles (`Down()` elimina las tablas/columnas nuevas y restaura las restricciones previas de `plazos_vigilados` mientras no existan filas de `ENTREGA_REPORTE_ACADEMICO`).
4. **Verificación de modelo:** Ejecutar `dotnet ef migrations has-pending-model-changes` tras cada migración y validar las migraciones reales contra PostgreSQL en Testcontainers.
