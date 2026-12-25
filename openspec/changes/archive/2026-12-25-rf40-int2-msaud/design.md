# Design

## Context

`MS-AUD` (`Apps/services/ms-aud/`) opera como el bounded context de lectura (CQRS), auditoría inmutable y reportería de Plataforma ASCENSO en `.NET 10`, EF Core sobre PostgreSQL (esquema `audit`) y MassTransit sobre RabbitMQ. Actualmente cuenta con:
- Cinco consumidores MassTransit independientes (`DecisionAuditableConsumidor`, `HechoHistorialBecarioConsumidor`, `PausaBecaConsumidor`, `SeguimientoAcademicoConsumidor` y `HechoReportableConsumidor`) con sus colas y contratos ya enlazados en `Infrastructure/DependencyInjection.cs` y `NombresMensajeria.cs`.
- Pool de lectura aislado `FabricaContextoReportes` (`ApplicationName = "ms-aud-reporteria"`, `default_transaction_read_only=on`, `statement_timeout`, `QueryTrackingBehavior.NoTracking`).
- Infraestructura de segundo factor (`Requiere2FARequirement`, `Requiere2FAHandler`, `AutorizacionResultadoHandler`) en `Api/Seguridad/SegundoFactor.cs` que responde `401` `application/problem+json` con `codigo: "SEGUNDO_FACTOR_REQUERIDO"`.
- Reglas de arquitectura verificadas por `ArchitectureTests`: `DomainIndependenceTests` exige cero dependencias de infraestructura en `Domain` y **cero propiedades con setter público** (`p.SetMethod?.IsPublic == true`, lo cual prohíbe tanto `public set` como `public init` en toda clase que herede de `EntidadAuditable`, `EntidadInmutable` o `ValueObject`); `DependenciasEntreCapasTests` verifica la regla de dependencia hexagonal estricta.
- `Ascenso.Auditoria.Domain` y `Ascenso.Auditoria.Application` no referencian paquetes NuGet externos (`packages.lock.json` bloqueado bajo `--locked-mode` en CI), mientras que `Ascenso.Auditoria.Api` (`Microsoft.NET.Sdk.Web`) incluye ASP.NET Core SignalR y CORS nativamente.

Este diseño resuelve el Backend completo de `RF-40` (`HU 40.1`) de forma 100 % aditiva y aislada en `Apps/services/ms-aud/`, dejando fijados los contratos REST y SignalR para el Cambio 2 (`frontend/`).

## Goals / Non-Goals

**Goals:**
- Mantener proyecciones CQRS materializadas y deduplicadas en esquema `audit` (5 tablas, 1 migración nueva) para responder `GET /api/v1/indicadores/direccion` en tiempo real sin agregaciones pesadas ni bloqueo a `CorteReporteInstitucional`.
- Ingerir los 5 flujos de eventos existentes en `MS-AUD` desde una cola dedicada (`ms-aud.indicadores-direccion`) con idempotencia transaccional (`C8`), serialización segura por `(programaBecaId, periodoAcademicoId)`, cumplimiento determinista de `DEC-03` y seguimiento exacto de becarios en riesgo de incumplimiento.
- Exponer `GET /api/v1/indicadores/direccion` (solo lectura vía `FabricaContextoReportes`) y `/hubs/indicadores-direccion` protegidos por la política dedicada `PoliticaIndicadoresDireccion` (`reportes:leer_institucional` + `Requiere2FARequirement`, `RN-PLT-01`), cumpliendo `RN-AUD-02` (cero PII).
- Difundir notificaciones push ligeras (`IndicadoresDireccionActualizados`) exclusivamente post-commit y *best-effort* respetando Arquitectura Hexagonal sin romper `ReporteriaAisladaTests`.
- Probar las 3 capas (Dominio, Aplicación e Integración contra PostgreSQL real vía Testcontainers y `FabricaApiAuditoria`) sin agregar paquetes NuGet.

**Non-Goals:**
- Modificar `ReportesController`, `CorteReporteInstitucional`, `ActualizadorCorteInstitucional` ni la política existente de `RF-34` (`PermisosReportes.LeerInstitucional`).
- Modificar los 5 consumidores existentes, sus constructores o sus colas.
- Editar migraciones EF Core previas, `Directory.Packages.props` o `packages.lock.json`.
- Modificar otros microservicios (`ms-pos`, `ms-prg`, `ms-becas`, `ms-plt`), `compose.yaml`, `deploy/keycloak/` o `frontend/`.
- Resolver nombres legibles de programas o periodos mediante llamadas síncronas desde `MS-AUD` (el frontend resolverá etiquetas de catálogo por su lado; `MS-AUD` devuelve UUIDs puros y métricas agregadas).
- Introducir un backplane distribuido Redis para SignalR (fuera de alcance del entorno actual; se documenta como evolución en riesgos).

## Decisions

### 1. Aislamiento estricto y reutilización mínima (`FabricaContextoReportes`)

- Todo el código nuevo vive bajo carpetas dedicadas `Indicadores/` en `Domain`, `Application`, `Infrastructure` y `Api`, con cambios aditivos puntuales únicamente en `AuditoriaDbContext.cs`, `DependencyInjection.cs`, `NombresMensajeria.cs`, `ConfiguracionSeguridad.cs` y `Program.cs`.
- Las consultas de `RF-40` (`IndicadoresDireccionLectura`) reutilizan exclusivamente `FabricaContextoReportes` (pool de solo lectura `ms-aud-reporteria`, `default_transaction_read_only=on`, `statement_timeout`, `AsNoTracking`) **sin** pasar por `CorteReporteInstitucional` ni su `SemaphoreSlim`, evitando cualquier acoplamiento o contención con el caché de `RF-34`.

### 2. Modelo de dominio puro y 5 tablas en esquema `audit` (1 migración nueva)

Todas las entidades en `Ascenso.Auditoria.Domain/Indicadores/` son C# puro sin referencias externas y respetan `DomainIndependenceTests`: **prohibido `public set` y `public init`**; únicamente `{ get; private set; }` o `{ get; }` con constructor privado sin parámetros para EF Core y fábricas/métodos de dominio expresivos. Se utiliza el autor técnico `IndicadorDireccion.SistemaId = new Guid("00000000-0000-0000-0000-000000000040")` (análogo a `HechoReporteInstitucional.SistemaId`). Las excepciones de validación del módulo heredan de `DomainException` (`IndicadorDireccionInvalidoException`, HTTP `400`, código `INDICADOR_DIRECCION_INVALIDO`).

#### Tabla 1: `audit.evento_procesado_indicador` (`EventoProcesadoIndicador`)
- **Rol:** *Idempotent Inbox* (`C8`) insertado dentro de la misma transacción `UnitOfWork` que muta los read models.
- **Columnas:**
  - `evento_origen_id` (`uuid`, **PK**, `ValueGeneratedNever`)
  - `tipo_evento` (`varchar(80)`, `NOT NULL`)
  - `fecha_procesamiento_utc` (`timestamptz`, `NOT NULL`)
- **Propiedades C#:** `{ get; }` inmutables.

#### Tabla 2: `audit.indicador_direccion` (`IndicadorDireccion : EntidadAuditable`)
- **Rol:** Agregado de proyección operativa por `(programa_beca_id, periodo_academico_id)` con concurrencia optimista `version` (`IsConcurrencyToken()`).
- **Columnas:**
  - `id` (`uuid`, **PK**, UUIDv7, `ValueGeneratedNever`)
  - `programa_beca_id` (`uuid`, `NOT NULL`)
  - `periodo_academico_id` (`uuid`, `NOT NULL`)
  - `postulantes_recibidos` (`integer`, `NOT NULL`, default `0`)
  - `postulantes_activos_ciclo` (`integer`, `NOT NULL`, default `0`)
  - `becas_activadas` (`integer`, `NOT NULL`, default `0`)
  - `tasa_aprobacion_porcentaje` (`numeric(5,2)`, `NOT NULL`, default `0.00`)
  - `becarios_en_riesgo_incumplimiento` (`integer`, `NOT NULL`, default `0`)
  - `ultima_actualizacion_tiempo_real` (`timestamptz`, `NOT NULL`)
  - Auditoría heredada de `EntidadAuditable`: `fecha_creacion`, `usuario_creacion_id`, `fecha_ultima_modificacion`, `usuario_modificacion_id`, `version` (`IsConcurrencyToken()`).
- **Índices y restricciones:**
  - `ux_indicador_direccion_programa_periodo`: `UNIQUE (programa_beca_id, periodo_academico_id)`.
  - `ix_indicador_direccion_periodo_programa`: `INDEX (periodo_academico_id, programa_beca_id)`.
  - `CHECK` constraints (orden alfabético seguro, columnas `NOT NULL`):
    - `ck_indicador_direccion_becarios_riesgo_no_negativo`: `becarios_en_riesgo_incumplimiento >= 0`
    - `ck_indicador_direccion_becas_activadas_no_negativo`: `becas_activadas >= 0`
    - `ck_indicador_direccion_postulantes_activos_no_negativo`: `postulantes_activos_ciclo >= 0`
    - `ck_indicador_direccion_postulantes_recibidos_no_negativo`: `postulantes_recibidos >= 0`
    - `ck_indicador_direccion_tasa_rango`: `tasa_aprobacion_porcentaje BETWEEN 0 AND 100`
- **Fórmula determinista en dominio:**
  - `tasa_aprobacion_porcentaje = postulantes_recibidos == 0 ? 0m : Math.Clamp(decimal.Round((decimal)becas_activadas * 100m / postulantes_recibidos, 2, MidpointRounding.AwayFromZero), 0m, 100m)`.
  - Toda mutación actualiza `ultima_actualizacion_tiempo_real = max(actual, fechaEventoUtc)` y llama a `ActualizarAuditoria(SistemaId, fechaProcesamientoUtc)` incrementando `version`.

#### Tabla 3: `audit.indicador_direccion_presupuesto` (`IndicadorDireccionPresupuesto : EntidadAuditable`)
- **Rol:** Proyección financiera normalizada por moneda vinculada por FK a `audit.indicador_direccion`, evitando mezclar monedas o duplicar conteos operativos.
- **Columnas:**
  - `id` (`uuid`, **PK**, UUIDv7, `ValueGeneratedNever`)
  - `indicador_direccion_id` (`uuid`, `NOT NULL`, **FK** → `audit.indicador_direccion(id)` `ON DELETE CASCADE`)
  - `programa_beca_id` (`uuid`, `NOT NULL`)
  - `periodo_academico_id` (`uuid`, `NOT NULL`)
  - `moneda` (`char(3)`, `NOT NULL`, código ISO 4217 en MAYÚSCULAS)
  - `presupuesto_gestionado` (`numeric(18,2)`, `NOT NULL`, default `0.00`)
  - `presupuesto_ejecutado` (`numeric(18,2)`, `NOT NULL`, default `0.00`)
  - `presupuesto_comprometido` (`numeric(18,2)`, `NOT NULL`, default `0.00`)
  - `presupuesto_disponible` (`numeric(18,2)`, `NOT NULL`, default `0.00`)
  - `ultima_actualizacion_tiempo_real` (`timestamptz`, `NOT NULL`)
  - Auditoría heredada de `EntidadAuditable`: `fecha_creacion`, `usuario_creacion_id`, `fecha_ultima_modificacion`, `usuario_modificacion_id`, `version` (`IsConcurrencyToken()`).
- **Índices y restricciones:**
  - `ux_indicador_direccion_presupuesto_programa_periodo_moneda`: `UNIQUE (programa_beca_id, periodo_academico_id, moneda)`.
  - `ix_indicador_direccion_presupuesto_indicador_moneda`: `INDEX (indicador_direccion_id, moneda)`.
  - `CHECK` constraints:
    - `ck_indicador_presupuesto_comprometido_no_negativo`: `presupuesto_comprometido >= 0`
    - `ck_indicador_presupuesto_disponible_no_negativo`: `presupuesto_disponible >= 0`
    - `ck_indicador_presupuesto_ejecutado_no_negativo`: `presupuesto_ejecutado >= 0`
    - `ck_indicador_presupuesto_gestionado_no_negativo`: `presupuesto_gestionado >= 0`
    - `ck_indicador_presupuesto_moneda_iso`: `moneda ~ '^[A-Z]{3}$'`
- **Fórmulas y compromisos explícitos:**
  - `PRESUPUESTO_ASIGNADO` suma `decimal.Round(monto, 2)` a `presupuesto_gestionado`.
  - `DESEMBOLSO_CONFIRMADO` suma `decimal.Round(monto, 2)` a `presupuesto_ejecutado`.
  - `DESEMBOLSO_REVERTIDO` resta `decimal.Round(monto, 2)` de `presupuesto_ejecutado` con piso `0.00m` (`Math.Max(0m, ...)`).
  - `presupuesto_disponible = Math.Max(0m, decimal.Round(presupuesto_gestionado - presupuesto_ejecutado - presupuesto_comprometido, 2))`.
  - **Compromiso temporal documentado:** `presupuesto_comprometido` se inicializa en `0.00m` y participa en el cálculo de `presupuesto_disponible` listo para cuando `MS-PRG`/`MS-BEC` publiquen eventos dedicados de reserva/liberación de fondos en `HechoReportable` (sin alterar contratos ni tablas en este cambio).
  - `FONDO_DONANTE_ASIGNADO` y `RESULTADO_ACADEMICO_REGISTRADO` (propios de `HU-33A`) no modifican montos gestionados ni conteos operativos de `RF-40` (evitan doble conteo frente a `PRESUPUESTO_ASIGNADO`), registrándose únicamente en el inbox sin emitir push SignalR.

#### Tabla 4: `audit.estado_beca_indicador` (`EstadoBecaIndicador`)
- **Rol:** Estado proyectado por `beca_id` para garantizar anti-doble-conteo de activación, cumplimiento de `DEC-03`, persistencia de riesgo en `SUSPENDIDA` y ordenamiento temporal de eventos fuera de orden.
- **Columnas:**
  - `beca_id` (`uuid`, **PK**, `ValueGeneratedNever`)
  - `programa_beca_id` (`uuid`, `NOT NULL`)
  - `periodo_academico_id` (`uuid`, `NOT NULL`)
  - `postulante_estudiante_id` (`uuid`, `NULL` — opcional hasta enriquecerse con `HechoHistorialBecario`, nunca PII)
  - `estado_beca` (`varchar(40)`, `NOT NULL`, MAYÚSCULAS)
  - `fue_activada` (`boolean`, `NOT NULL`)
  - `en_riesgo_incumplimiento` (`boolean`, `NOT NULL`)
  - `ultimo_motivo_riesgo` (`varchar(80)`, `NULL` — código controlado, nunca texto libre con PII)
  - `fecha_ultimo_estado_beca_utc` (`timestamptz`, `NULL`)
  - `fecha_ultima_senial_riesgo_utc` (`timestamptz`, `NULL`)
- **Índices:** `ix_estado_beca_indicador_programa_periodo` sobre `(programa_beca_id, periodo_academico_id)`.
- **Máquina de estados y reglas de dominio:**
  1. **Activación (`HechoReportable(BECA_ACTIVADA)` o `HechoHistorialBecario(tipoEntidad == "BECA", estadoNuevo == "ACTIVA")`):**
     - Solo si `fue_activada` cambia `false -> true` se devuelve delta `+1` para `becas_activadas`.
     - Si `fecha_ultimo_estado_beca_utc == null || fechaEventoUtc >= fecha_ultimo_estado_beca_utc`, actualiza `estado_beca = "ACTIVA"` y `fecha_ultimo_estado_beca_utc = fechaEventoUtc` (un evento de activación tardío no revierte un estado terminal posterior, pero sí consolida `fue_activada = true` si faltaba).
  2. **Cierres `DEC-03` (`fue_activada == false`):**
     - Si llega `HechoHistorialBecario(tipoEntidad == "BECA", estadoNuevo == "OTORGADA")` crea o actualiza el registro con `fue_activada = false`.
     - Si llega `REVOCADA` / cierre de oferta (`OFERTA_RECHAZADA`, `OFERTA_EXPIRADA`, `OFERTA_ANULADA`) o `HechoReportable(BECA_FINALIZADA)` con `fue_activada == false`, se actualiza `estado_beca` pero **se excluye totalmente** de `becas_activadas` y de `becarios_en_riesgo_incumplimiento` (deltas `0`).
  3. **Estado `SUSPENDIDA` (`HechoHistorialBecario(tipoEntidad == "BECA", estadoNuevo == "SUSPENDIDA")`):**
     - Actualiza `estado_beca = "SUSPENDIDA"` (si `fechaEventoUtc >= fecha_ultimo_estado_beca_utc`), **conservando intacto** `en_riesgo_incumplimiento` (delta de riesgo `0`).
  4. **Señales de riesgo académico (`ReporteAcademicoEntregado(entregaTardia == true)`, `EvaluacionPermanenciaRegistrada(cumpleCondiciones == false)`, `ConsecuenciaPermanenciaAplicada`):**
     - Ignoradas si la beca ya está en estado terminal (`REVOCADA`, `CONCLUIDA`, `RENOVADA`, `BECA_FINALIZADA`) o si `fecha_ultima_senial_riesgo_utc != null && fechaEventoUtc < fecha_ultima_senial_riesgo_utc` (señal obsoleta respecto a una evaluación/señal posterior).
     - En caso contrario, actualiza `fecha_ultima_senial_riesgo_utc = fechaEventoUtc` y `ultimo_motivo_riesgo` al código controlado (`ENTREGA_TARDIA`, `NO_CUMPLE_CONDICIONES`, `CONSECUENCIA_<CONSECUENCIA>`), y si `en_riesgo_incumplimiento` transitó `false -> true` retorna delta `+1` para `becarios_en_riesgo_incumplimiento`.
     - `ReporteAcademicoEntregado` con `entregaTardia == false` no altera el riesgo.
  5. **Regularización (`EvaluacionPermanenciaRegistrada(cumpleCondiciones == true)`):**
     - Solo si `fecha_ultima_senial_riesgo_utc == null || fechaEventoUtc >= fecha_ultima_senial_riesgo_utc`: actualiza `fecha_ultima_senial_riesgo_utc = fechaEventoUtc`; si `en_riesgo_incumplimiento` estaba en `true`, pasa a `false`, limpia `ultimo_motivo_riesgo = null` y retorna delta `-1` para `becarios_en_riesgo_incumplimiento`. Si `fechaEventoUtc < fecha_ultima_senial_riesgo_utc`, se ignora por llegar fuera de orden.
  6. **Estados terminales (`REVOCADA`, `CONCLUIDA`, `RENOVADA` en `HechoHistorialBecario(tipoEntidad == "BECA")`, o `HechoReportable(BECA_FINALIZADA)`):**
     - Si `fecha_ultimo_estado_beca_utc == null || fechaEventoUtc >= fecha_ultimo_estado_beca_utc`, actualiza `estado_beca` y `fecha_ultimo_estado_beca_utc`.
     - Si `en_riesgo_incumplimiento` estaba en `true`, pasa a `false`, limpia `ultimo_motivo_riesgo = null` y retorna delta `-1` para `becarios_en_riesgo_incumplimiento`.
  7. **Hechos de historial con `tipoEntidad != "BECA"`:**
     - Se registran en el inbox sin alterar el estado vigente de la beca ni emitir notificación push (misma invariante que `SeguimientoAcademicoConsumidor`).

#### Tabla 5: `audit.estado_postulacion_indicador` (`EstadoPostulacionIndicador`)
- **Rol:** Deduplicación determinista de `postulantes_recibidos` y `postulantes_activos_ciclo`.
- **Columnas:**
  - `clave_postulacion` (`uuid`, **PK**, `ValueGeneratedNever`)
  - `programa_beca_id` (`uuid`, `NOT NULL`)
  - `periodo_academico_id` (`uuid`, `NOT NULL`)
  - `postulante_estudiante_id` (`uuid`, `NOT NULL`)
  - `estado_actual` (`varchar(40)`, `NOT NULL`, MAYÚSCULAS)
  - `activa` (`boolean`, `NOT NULL`)
  - `fecha_ultimo_evento_utc` (`timestamptz`, `NOT NULL`)
- **Índices:** `ix_estado_postulacion_indicador_programa_periodo_postulante` sobre `(programa_beca_id, periodo_academico_id, postulante_estudiante_id)`.
- **Reglas de clave y deduplicación:**
  - `clave_postulacion`: si el sobre `EventoIntegracion<HechoReportable>` trae `aggregateId != Guid.Empty`, se usa `aggregateId` (identificador de la `Postulacion`); en su defecto, se deriva un UUID determinista (SHA-256 / RFC 4122 v5 sobre `(programaBecaId, periodoAcademicoId, postulanteEstudianteId)`).
  - Para blindar además contra eventos heterogéneos del mismo postulante en el mismo programa/periodo, se verifica por `clave_postulacion` y, al ser nuevo, se inserta con `estado_actual = "RECIBIDA"`, `activa = true`, incrementando `postulantes_recibidos` (+1) y `postulantes_activos_ciclo` (+1) una sola vez.
  - La entidad expone `ActualizarEstado(string estadoNuevo, DateTimeOffset fechaEventoUtc)` donde los estados de salida del ciclo (`RETIRADA`, `RECHAZADA`, `NO_ELEGIBLE`) transicionan `activa: true -> false` descontando `postulantes_activos_ciclo` (-1) sin alterar `postulantes_recibidos`, mientras `RECIBIDA`, `EN_VERIFICACION`, `EN_EVALUACION` y `OTORGADA` mantienen `activa = true`.

### 3. Ingesta desacoplada (MassTransit) y concurrencia segura

- **Cola dedicada:** `ms-aud.indicadores-direccion` (`NombresMensajeria.ColaIndicadoresDireccion`) servida por `IndicadoresDireccionConsumidor`, implementando:
  - `IConsumer<EventoIntegracion<HechoReportable>>`
  - `IConsumer<HechoHistorialBecarioMensaje>`
  - `IConsumer<ReporteAcademicoEntregadoMensaje>`
  - `IConsumer<EvaluacionPermanenciaRegistradaMensaje>`
  - `IConsumer<ConsecuenciaPermanenciaAplicadaMensaje>`
- **Topología y reintentos en `DependencyInjection.AgregarMensajeriaAuditoria`:**
  - `endpoint.ConfigureConsumeTopology = false;`
  - `endpoint.ConcurrentMessageLimit = 1;`
  - `endpoint.Bind(...)` explícito a los 5 exchanges existentes:
    1. `Ascenso.Auditoria:HechoReportable`
    2. `Ascenso.Becas:HechoHistorialBecario`
    3. `Ascenso.Becas:ReporteAcademicoEntregado`
    4. `Ascenso.Becas:EvaluacionPermanenciaRegistrada`
    5. `Ascenso.Becas:ConsecuenciaPermanenciaAplicada`
  - `endpoint.UseMessageRetry(...)`: ignora excepciones de contrato inválido (`HechoReporteInvalidoException`, `HechoHistorialInvalidoException`, `IndicadorDireccionInvalidoException`) y aplica reintento exponencial (`8` intentos, `1s` a `2min`, delta `5s`) para `ContextoBecaNoDisponibleException` y errores transitorios de PostgreSQL/concurrencia.
- **Resolución de contexto para eventos académicos:**
  1. Buscar primero en `audit.estado_beca_indicador` por `becaId`.
  2. Si no existe, consultar como respaldo `IContextoBecaHistorial.ObtenerAsync(becaId, ct)` (que lee `audit.evento_historial_becario`). Si encuentra contexto, materializar `EstadoBecaIndicador` con `(programaBecaId, periodoAcademicoId, postulanteEstudianteId, estadoBeca: "ACTIVA", fueActivada: false)` para registrar de inmediato la señal académica sin romper la guarda `fue_activada: false -> true` cuando llegue el evento de activación en esta cola.
  3. Si tampoco existe en `IContextoBecaHistorial`, lanzar `ContextoBecaNoDisponibleException(becaId)` para activar reintento exponencial.
- **Protección de upsert en transacción (`UnitOfWork`):**
  - Dentro de `UnitOfWork.EjecutarEnTransaccionAsync(...)`:
    1. Comprobar e insertar el registro en `audit.evento_procesado_indicador` (`evento_origen_id`); si ya existe, retornar sin mutaciones ni notificación.
    2. Adquirir bloqueo transaccional determinista en PostgreSQL por tupla de programa y periodo:
       `SELECT pg_advisory_xact_lock(hashtextextended(@clave, 0))` donde `@clave = $"indicador_direccion:{programaBecaId:N}:{periodoAcademicoId:N}"`.
       Esto serializa de forma segura el upsert de `audit.indicador_direccion` y `audit.indicador_direccion_presupuesto` (tanto el primer `INSERT` como los `UPDATE` concurrentes) incluso entre múltiples réplicas de `ms-aud`, sin usar `FOR UPDATE` envuelto en subconsultas EF Core, y conservando `version` (`ConcurrencyCheck`) como segunda barrera `C1`.
    3. Materializar/actualizar `IndicadorDireccion`, `IndicadorDireccionPresupuesto` (cuando aplique), `EstadoBecaIndicador` o `EstadoPostulacionIndicador` y confirmar la transacción atómicamente.

### 4. Difusión en tiempo real post-commit y Arquitectura Hexagonal

- **Puerto en `Application`:** `INotificadorIndicadoresDireccion` (`Task NotificarActualizacionAsync(IndicadorDireccionActualizadoNotificacion notificacion, CancellationToken cancellationToken = default)`).
- **Fallback en `Infrastructure`:** `NotificadorIndicadoresDireccionNoOp` (retorna `Task.CompletedTask`), registrado en `DependencyInjection.AgregarPersistenciaAuditoria` con `services.TryAddSingleton<INotificadorIndicadoresDireccion, NotificadorIndicadoresDireccionNoOp>()`. Esto garantiza que `ReporteriaAisladaTests` (`BuildServiceProvider(true)` sobre `AgregarPersistenciaAuditoria` sin host web) resuelva `ProyectarEventoIndicadorDireccionCommandHandler` sin errores de DI.
- **Adaptador SignalR en `Api`:** `NotificadorIndicadoresDireccionSignalR` (inyecta `IHubContext<IndicadoresDireccionHub>` y `ILogger<NotificadorIndicadoresDireccionSignalR>`), registrado en `Program.cs` antes de `AgregarPersistenciaAuditoria(...)` (o reemplazando explícitamente), envuelto en `try/catch` con log `[LoggerMessage(Level = LogLevel.Warning)]` ante cualquier fallo de difusión.
- **Regla post-commit estricta:** `ProyectarEventoIndicadorDireccionCommandHandler` almacena la notificación pendiente durante la transacción solo si hubo un cambio real en los indicadores; **exclusivamente después** de que `EjecutarEnTransaccionAsync` confirma el commit, invoca `_notificador.NotificarActualizacionAsync(...)` dentro de un bloque `try/catch` (defensa en profundidad para que ningún fallo de difusión revierta ni haga fallar el consumo del mensaje). Si el evento fue duplicado, no produjo cambios o la transacción lanzó excepción, no se invoca el notificador.

### 5. Contratos exactos de API REST, SignalR, Seguridad PBAC + 2FA y CORS

#### Seguridad (`Api/Seguridad/`)
- Nuevo archivo `PoliticasIndicadoresDireccion.cs` (dejando `PermisosReportes.cs` y la política de `RF-34` intactos):
  - Constante `PoliticaIndicadoresDireccion = "PoliticaIndicadoresDireccion"`.
- En `ConfiguracionSeguridad.cs`:
  - Registrar la política `PoliticaIndicadoresDireccion` exigiendo:
    - `.RequireAuthenticatedUser()`
    - `.RequireClaim(PermisosAuditoria.ClaimPermisos, PermisosReportes.LeerInstitucional)`
    - `.AddRequirements(new Requiere2FARequirement())`
  - Resultado observado:
    - Anónimo → `401 Unauthorized`
    - Autenticado sin permiso `reportes:leer_institucional` → `403 Forbidden`
    - Autenticado con permiso `reportes:leer_institucional` pero sin 2FA (`amr`/`acr`) → `401 Unauthorized` `application/problem+json` con `title: "SEGUNDO_FACTOR_REQUERIDO"` y `codigo: "SEGUNDO_FACTOR_REQUERIDO"` (vía `AutorizacionResultadoHandler` existente).
  - En el bloque `AddJwtBearer(options => { ... })`: agregar `options.Events = new JwtBearerEvents { OnMessageReceived = ... }` para leer `access_token` desde `context.Request.Query["access_token"]` **únicamente** cuando `context.HttpContext.Request.Path.StartsWithSegments("/hubs", StringComparison.OrdinalIgnoreCase)`.

#### CORS y SignalR en `Program.cs`
- Leer orígenes de `Cors:AllowedOrigins` (`string[]`). Si está vacío y `builder.Environment.IsDevelopment()`, usar `["http://localhost:3000"]`; fuera de `Development`, mantener arreglo vacío sin fallback local.
- Registrar `AddCors` con política `"Frontend"` (`WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()` y `AllowCredentials()` cuando `allowedOrigins.Length > 0`).
- Registrar `builder.Services.AddSignalR()` y `NotificadorIndicadoresDireccionSignalR`.
- En el pipeline HTTP: `app.UseCors("Frontend");` **antes** de `app.UseAuthentication();` y `app.UseAuthorization();`.
- Mapear `app.MapHub<IndicadoresDireccionHub>(IndicadoresDireccionHub.Ruta);` (`/hubs/indicadores-direccion`).

#### Contrato REST exacto: `GET /api/v1/indicadores/direccion`
- **Controlador:** `IndicadoresDireccionController` (`Api/Controllers/v1/IndicadoresDireccionController.cs`), `[Authorize(Policy = PoliticasIndicadoresDireccion.PoliticaIndicadoresDireccion)]`.
- **Query parameters opcionales:**
  - `periodoAcademicoId?: Guid`
  - `programaBecaId?: Guid`
  - `moneda?: string` (si se provee, se recorta y normaliza a MAYÚSCULAS; si no cumple `^[A-Z]{3}$`, `ObtenerIndicadoresDireccionQueryHandler` lanza `ConsultaInvalidaException` → `ManejadorExcepciones` devuelve `400 Bad Request` `application/problem+json` con `codigo: "CONSULTA_INVALIDA"`).
- **Semántica del filtro `moneda`:** filtra las series financieras (`presupuestosPorMoneda` y `totalesFinancierosPorMoneda`) a la moneda solicitada sin alterar ni duplicar los conteos operativos de los `(programaBecaId, periodoAcademicoId)` filtrados.
- **Ordenamiento determinista:** `indicadores` ordenados por `(periodoAcademicoId, programaBecaId)`; `presupuestosPorMoneda` y `totalesFinancierosPorMoneda` ordenados alfabéticamente por `moneda` (`Ordinal`).
- **Respuesta `200 OK` (`PanelIndicadoresDireccionDto`, JSON camelCase):**

```json
{
  "resumenGlobal": {
    "postulantesRecibidos": 120,
    "postulantesActivosCiclo": 115,
    "becasActivadas": 30,
    "tasaAprobacionPorcentaje": 25.00,
    "becariosEnRiesgoIncumplimiento": 4,
    "totalesFinancierosPorMoneda": [
      {
        "moneda": "USD",
        "presupuestoGestionado": 150000.00,
        "presupuestoEjecutado": 45000.00,
        "presupuestoComprometido": 10000.00,
        "presupuestoDisponible": 95000.00,
        "porcentajeEjecutado": 30.00
      }
    ],
    "ultimaActualizacionTiempoRealUtc": "2026-12-25T16:30:00Z"
  },
  "indicadores": [
    {
      "id": "01950000-0000-7000-8000-000000000001",
      "programaBecaId": "11111111-1111-1111-1111-111111111111",
      "periodoAcademicoId": "22222222-2222-2222-2222-222222222222",
      "postulantesRecibidos": 120,
      "postulantesActivosCiclo": 115,
      "becasActivadas": 30,
      "tasaAprobacionPorcentaje": 25.00,
      "becariosEnRiesgoIncumplimiento": 4,
      "presupuestosPorMoneda": [
        {
          "moneda": "USD",
          "presupuestoGestionado": 150000.00,
          "presupuestoEjecutado": 45000.00,
          "presupuestoComprometido": 10000.00,
          "presupuestoDisponible": 95000.00,
          "porcentajeEjecutado": 30.00
        }
      ],
      "ultimaActualizacionTiempoRealUtc": "2026-12-25T16:30:00Z"
    }
  ],
  "filtrosAplicados": {
    "periodoAcademicoId": null,
    "programaBecaId": null,
    "moneda": null
  }
}
```

- **Reglas de cálculo del resumen global:**
  - `tasaAprobacionPorcentaje` global = `totalPostulantesRecibidos == 0 ? 0m : Math.Clamp(decimal.Round((decimal)totalBecasActivadas * 100m / totalPostulantesRecibidos, 2, MidpointRounding.AwayFromZero), 0m, 100m)` (agregación sobre totales, nunca promedio de promedios).
  - En cada moneda de `totalesFinancierosPorMoneda`: sumas de `presupuestoGestionado`, `presupuestoEjecutado`, `presupuestoComprometido` y `presupuestoDisponible` de las filas filtradas para esa moneda; `porcentajeEjecutado = presupuestoGestionado == 0m ? 0m : Math.Clamp(decimal.Round(presupuestoEjecutado * 100m / presupuestoGestionado, 2, MidpointRounding.AwayFromZero), 0m, 100m)`.
  - `ultimaActualizacionTiempoRealUtc` global = valor máximo entre las filas coincidentes de `indicador_direccion` y `indicador_direccion_presupuesto`, o `null` si no existen filas coincidentes.

#### Contrato SignalR exacto: `/hubs/indicadores-direccion`
- **Hub:** `IndicadoresDireccionHub` (`Api/Hubs/IndicadoresDireccionHub.cs`), `[Authorize(Policy = PoliticasIndicadoresDireccion.PoliticaIndicadoresDireccion)]`.
- **Evento push del servidor al cliente:** `IndicadoresDireccionActualizados`
- **Payload JSON (camelCase, ligero, cero PII):**

```json
{
  "programaBecaId": "11111111-1111-1111-1111-111111111111",
  "periodoAcademicoId": "22222222-2222-2222-2222-222222222222",
  "ultimaActualizacionTiempoRealUtc": "2026-12-25T16:30:00Z",
  "tipoEvento": "DESEMBOLSO_CONFIRMADO"
}
```

- **Códigos controlados de `tipoEvento`:** `POSTULACION_RECIBIDA`, `BECA_ACTIVADA`, `BECA_FINALIZADA`, `PRESUPUESTO_ASIGNADO`, `DESEMBOLSO_CONFIRMADO`, `DESEMBOLSO_REVERTIDO`, `HISTORIAL_BECA_<ESTADO_NUEVO>`, `REPORTE_ACADEMICO_TARDIO`, `EVALUACION_PERMANENCIA_NO_CUMPLE`, `EVALUACION_PERMANENCIA_CUMPLE`, `CONSECUENCIA_PERMANENCIA_APLICADA`.
- El cliente (`frontend/` en Cambio 2) reacciona a `IndicadoresDireccionActualizados` aplicando *debounce* y refrescando `GET /api/v1/indicadores/direccion` con los filtros activos del usuario.

## Risks / Trade-offs

- **Consistencia eventual frente a eventos fuera de orden:** un evento académico (`ReporteAcademicoEntregado`, `EvaluacionPermanenciaRegistrada`, `ConsecuenciaPermanenciaAplicada`) puede llegar a `ms-aud.indicadores-direccion` antes que el contexto de la beca. *Mitigación:* consulta en cascada (`audit.estado_beca_indicador` → respaldo `IContextoBecaHistorial`) + `ContextoBecaNoDisponibleException` con reintento exponencial en MassTransit y comparación temporal por `fecha_ultimo_estado_beca_utc` / `fecha_ultima_senial_riesgo_utc`.
- **Escalado horizontal de SignalR sin backplane Redis:** con múltiples réplicas de `ms-aud`, un evento consumido por la réplica A solo difunde por WebSocket a los clientes conectados a A. *Mitigación:* el estado vive 100 % en PostgreSQL (stateless); el push es una señal de refresco y, si el despliegue escala a múltiples réplicas, podrá acoplarse un backplane Redis sin alterar el contrato `INotificadorIndicadoresDireccion` ni el frontend.
- **Compromiso de presupuesto comprometido y baja de postulaciones:** mientras `MS-PRG`/`MS-POS` no publiquen eventos específicos de reserva presupuestaria ni de retiro/rechazo en `HechoReportable`, `presupuesto_comprometido` permanece en `0.00` y `postulantes_activos_ciclo` refleja las postulaciones recibidas deduplicadas. *Mitigación:* tanto las columnas como los métodos de dominio (`ActualizarEstado`, cálculo de `presupuesto_disponible`) quedan implementados y probados en dominio para habilitarlos aditivamente sin migraciones disruptivas.
- **Riesgo de regresión en `ReporteriaAisladaTests`:** `BuildServiceProvider(true)` valida el grafo DI cuando `AgregarPersistenciaAuditoria` se registra sin el host web. *Mitigación:* `TryAddSingleton<INotificadorIndicadoresDireccion, NotificadorIndicadoresDireccionNoOp>()` en `Infrastructure/DependencyInjection.cs`, sobrescrito por `NotificadorIndicadoresDireccionSignalR` en `Api/Program.cs`.
- **Riesgo de contaminación de `packages.lock.json` o `CA1861` en migraciones:** *Mitigación:* cero paquetes NuGet nuevos (SignalR y CORS nativos de `Microsoft.NET.Sdk.Web`; pruebas del hub negotiate/CORS vía `HttpClient` y difusión vía `NSubstitute`), reemplazo de `new[] { ... }` por `[...]` en la migración si los analizadores lo exigen, y verificación estricta con `dotnet build -c Release --no-restore --warnaserror` y `has-pending-model-changes`.
