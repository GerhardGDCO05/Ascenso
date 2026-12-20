# Design

## Context

`MS-PRG` (`Apps/services/ms-prg/`) sigue una Arquitectura Hexagonal estricta en cuatro capas (`Domain`, `Application`, `Infrastructure`, `Api`) sobre .NET 10 y PostgreSQL (esquema `programas`). Actualmente expone controladores públicos (`/api/v1/programas`, `/api/v1/universidades`, `/api/v1/donantes`, `/api/v1/convocatorias`) y un único controlador interno (`/internal/v1/convocatorias`, `ConvocatoriasInternasController`).

Mientras tanto, los microservicios consumidores ya tienen implementados sus clientes HTTP síncronos contra `MS-PRG`:
- `MS-BEC` (`Apps/services/ms-becas/Ascenso.Becas.Infrastructure/Clientes/ProgramasClient.cs`): consume `condiciones`, `reservas`, `confirmar`, `activar` y `liberar`.
- `MS-POS` (`Apps/services/ms-postulaciones/Ascenso.Postulaciones.Infrastructure/Adapters/DisponibilidadRankingClient.cs` y `CatalogoAcademicoClient.cs`): consume `disponibilidad` y el catálogo/validación de universidades.

Ver `proposal.md` para la motivación y alcance completo del cambio, y los delta specs en `specs/ms-prg/` para el comportamiento observable exigido.

## Goals / Non-Goals

**Goals:**
- Exponer `ProgramasInternosController` (`internal/v1/programas`) y `UniversidadesInternasController` (`internal/v1/universidades`) con contratos JSON 1:1 compatibles con `ProgramasClient.cs`, `DisponibilidadRankingClient.cs` y `CatalogoAcademicoClient.cs`.
- Garantizar reserva atómica `C2` (`ExecuteUpdateAsync`) con `409 SIN_CUPO_O_PRESUPUESTO` y transición `CONFIRMADA -> ACTIVADA` sin doble descuento sobre `PresupuestoDisponible` ni `CuposDisponibles`.
- Garantizar idempotencia real persistida por `Idempotency-Key` en todos los `POST` de reservas, segura ante reintentos tardíos (incluso tras avanzar de estado) y ante ráfagas concurrentes.
- Extender PBAC (`ProveedorPoliticasPermiso` / `ManejadorResultadoAutorizacionConvocatorias`) a `programas:*` y `universidades:*` en sintonía con `deploy/keycloak/ascenso-realm.json`.
- Mantener 100% de compatibilidad hacia atrás con los endpoints públicos existentes (`api/v1/programas`, `api/v1/universidades`) y aislamiento estricto de `Domain` (`ArchitectureTests`).

**Non-Goals:**
- Modificar archivos dentro de `Apps/services/ms-becas/` o `Apps/services/ms-postulaciones/`.
- Implementar `POST /internal/v1/programas/{id}/movimientos-presupuesto` (asientos de desembolsos/suspensiones/revocaciones) ni el job Hangfire `ExpirarReservasPendientesJob`.
- Introducir usuarios ni secretos en `deploy/keycloak/ascenso-realm.json`.

## Decisions

### 1. Contratos HTTP y mapeo 1:1 de DTOs con consumidores

Los controladores se ubicarán en `Ascenso.Programas.Api/Controllers/internalv1/` siguiendo el patrón de `ConvocatoriasInternasController.cs` (serialización `System.Text.Json` camelCase por defecto de ASP.NET Core):

| Endpoint interno | Política PBAC | Request / Query | Response `2xx` | Errores clave |
| :--- | :--- | :--- | :--- | :--- |
| `GET internal/v1/programas/{programaBecaId:guid}/condiciones` | `programas:leer` | `?carreraId={guid}&periodoId={guid}` | `200 OK` (`CondicionesProgramaInternoDto`) | `400`, `404`, `422 CONVENIO_VENCIDO` |
| `GET internal/v1/programas/{programaBecaId:guid}/disponibilidad` | `programas:leer` | — | `200 OK` (`DisponibilidadProgramaInternaDto`) | `404` |
| `POST internal/v1/programas/{programaBecaId:guid}/reservas` | `programas:asignar_cupos` | Header `Idempotency-Key` + `ReservarPresupuestoInternoRequest` | `201 Created` / `200 OK` (`ReservaPresupuestoInternaDto`) | `400 IDEMPOTENCY_KEY_REQUERIDA`, `404`, `409 SIN_CUPO_O_PRESUPUESTO`, `409 IDEMPOTENCY_KEY_CONFLICTO` |
| `POST internal/v1/programas/{programaBecaId:guid}/reservas/{reservaId:guid}/confirmar` | `programas:asignar_cupos` | Header `Idempotency-Key` (sin body obligatorio) | `200 OK` (`ReservaPresupuestoInternaDto`) | `400`, `404`, `409 TRANSICION_ESTADO_RESERVA_INVALIDA`, `409 IDEMPOTENCY_KEY_CONFLICTO` |
| `POST internal/v1/programas/{programaBecaId:guid}/reservas/{reservaId:guid}/activar` | `programas:asignar_cupos` | Header `Idempotency-Key` (sin body obligatorio) | `200 OK` (`ReservaPresupuestoInternaDto`) | `400`, `404`, `409 TRANSICION_ESTADO_RESERVA_INVALIDA`, `409 IDEMPOTENCY_KEY_CONFLICTO` |
| `POST internal/v1/programas/{programaBecaId:guid}/reservas/{reservaId:guid}/liberar` | `programas:asignar_cupos` | Header `Idempotency-Key` (sin body obligatorio) | `200 OK` (`ReservaPresupuestoInternaDto`) | `400`, `404`, `409 TRANSICION_ESTADO_RESERVA_INVALIDA`, `409 IDEMPOTENCY_KEY_CONFLICTO` |
| `GET internal/v1/universidades/activas` | `universidades:leer` | — | `200 OK` (`IReadOnlyList<UniversidadInternaCatalogoDto>`) | `401`, `403 PERMISO_DENEGADO` |
| `GET internal/v1/universidades/{universidadAliadaId:guid}/validar` | `universidades:leer` | — | `200 OK` (`UniversidadInternaCatalogoDto`) | `400`, `404`, `401`, `403 PERMISO_DENEGADO` |

Detalles críticos de compatibilidad 1:1 verificados en el código fuente de los clientes:
1. **`condiciones` (`ProgramasClient.cs`):**
   - `ProgramasClient.ObtenerCondicionesAsync` valida que `programaBecaId`, `carreraId`, `periodoAcademicoId` y `universidadAliadaId` coincidan exactamente con los solicitados; que `costoMatricula.moneda == "USD"`, `montoReferenciaMatricula > 0`, `numeroVersion > 0`, y que `costoMatricula.fechaVigenciaDesde`/`fechaVigenciaHasta` y `convenio.fechaFin` sean `DateOnly` (no `DateTimeOffset`). Como `CostoMatriculaReferencia` en `MS-PRG` almacena `DateTimeOffset` UTC y `PeriodoAcademicoId` como `string`, el lector interno proyectará `DateOnly.FromDateTime(costo.FechaVigenciaDesde.UtcDateTime)` (y su equivalente nullable para `FechaVigenciaHasta`) y comparará `PeriodoAcademicoId` contra `periodoId.ToString("D")` de forma case-insensitive.
   - `ProgramasClient` espera `PoliticaCobertura.Modalidad` (`TOTAL`, `PARCIAL`, `MONTO_FIJO`) y `CondicionesPermanencia.ConsecuenciaIncumplimiento` (`LLAMADO_ATENCION`, `SUSPENSION`, `REVOCACION`), que coinciden exactamente con `CodigoEnum.ACodigo()` en `MS-PRG`.
   - Si la `UniversidadAliada` propietaria de `carreraId` está `INACTIVA` o no tiene `Convenio` con `Estado == Vigente && FechaFin >= fechaReferencia`, se lanza `ConvenioUniversidadVencidoException` (`422` con `codigo = "CONVENIO_VENCIDO"`), exactamente lo que `ProgramasClient.cs` traduce a `ReservaPresupuestoRechazadaException.PorConvenioVencido()`.
2. **`disponibilidad` (`DisponibilidadRankingClient.cs`):**
   - `DisponibilidadProgramaRanking` en `MS-POS` calcula `PresupuestoDisponibleEfectivo = Math.Max(0m, presupuestoDisponibleBruto - presupuestoComprometidoRenovaciones)`.
   - Dado que `MS-PRG` ya descuenta todas las reservas activas (incluidas las de `RENOVACION`) en `PresupuestoReservado`, devolver directamente `ProgramaBeca.PresupuestoDisponible` causaría doble descuento en `MS-POS`. Por ello, el lector interno calcula:
     - `comprometidoRenovacionesPendientes = SUM(Monto)` de reservas de tipo `RENOVACION` en estado `Reservada` o `Confirmada`.
     - `presupuestoDisponible = ProgramaBeca.PresupuestoDisponible + comprometidoRenovacionesPendientes` (saldo bruto antes de restar renovaciones pendientes).
   - Alternativa descartada: modificar `DisponibilidadRankingClient` en `ms-postulaciones` (prohibido por alcance y rompería la semántica de su objeto de valor).
3. **`reservas` (`ProgramasClient.cs`, `EmitirOfertaBecaHandler.cs`, `EvaluarRenovacionHandler.cs`):**
   - `EmitirOfertaBecaHandler` (línea 331) y `EvaluarRenovacionHandler` (línea 208) exigen explícitamente que `POST /reservas` devuelva `estado` igual a `"PENDIENTE"` o `"CONFIRMADA"`, y `expiraEn > _reloj.UtcNow` (y `reservaId != Guid.Empty`).
   - En el dominio de `MS-PRG`, `EstadoReservaPresupuestaria.Reservada` representa una reserva pendiente de confirmación (TTL 5 minutos); en el DTO interno `ReservaPresupuestoInternaDto` se serializa como `"PENDIENTE"`, mientras `Confirmada -> "CONFIRMADA"`, `Activada -> "ACTIVADA"` y `Liberada -> "LIBERADA"`.
   - `ProgramasClient.ReservarAsync` envía `cupos` (`int`) y espera `{ reservaId, estado, monto, cupos, expiraEn }`; `ConfirmarReservaAsync`, `ActivarReservaAsync` y `LiberarReservaAsync` envían `POST` **sin body JSON**, por lo que esos 3 endpoints no deben exigir `[FromBody]` ni cuerpo obligatorio.
4. **`universidades` (`CatalogoAcademicoClient.cs`):**
   - Aunque `CatalogoAcademicoClient.cs` hoy apunta a `api/v1/universidades/{id}` como fallback temporal, `docs/Explicacion_del_DDD_V7.md` (6.2.1) y `openspec/specs/ms-prg/spec_prg.md` definen `/internal/v1/universidades/activas` y `/internal/v1/universidades/{id}/validar`. Su DTO (`{ id, nombre, estado, tieneConvenioVigente, carreras: [{ id, nombre, activa }] }`) coincide 1:1 con `UniversidadDetalleRespuestaDto` de `CatalogoAcademicoClient.cs`.
   - En `validar`, si la universidad existe pero está `INACTIVA` o sin convenio vigente, responde `200 OK` con `estado` y `tieneConvenioVigente = false` (no `422`), coincidiendo con cómo `CatalogoAcademicoClient.cs` evalúa `UniversidadAliadaCatalogo`.

### 2. Estrategia de Idempotencia Real (`Idempotency-Key`)

**Decisión:** Persistir registros en una tabla dedicada `programas.idempotencia_operaciones` en la misma transacción PostgreSQL que la operación de negocio.

- **Tabla y modelo técnico:** Entidad técnica de infraestructura `RegistroIdempotencia` (en `Infrastructure/Persistence/Entidades/`, fuera de `Domain` por ser abstracción técnica según `openspec/config.yaml`) expuesta a `Application` mediante el puerto `IIdempotenciaOperacionStore`:
  - `id` (`uuid`, PK, `ValueGeneratedNever`).
  - `clave_idempotencia` (`varchar(128)`, NOT NULL).
  - `operacion` (`varchar(64)`, NOT NULL; valores: `"PROGRAMA_RESERVAR"`, `"PROGRAMA_RESERVA_CONFIRMAR"`, `"PROGRAMA_RESERVA_ACTIVAR"`, `"PROGRAMA_RESERVA_LIBERAR"`).
  - `huella_payload` (`varchar(64)`, NOT NULL; SHA-256 hex canónico incluyendo `programaBecaId`, `reservaId` cuando aplica y parámetros normalizados del request).
  - `estado_http` (`integer`, NOT NULL; `201` o `200` para la respuesta original; los reintentos devuelven siempre `200 OK` con el JSON almacenado).
  - `respuesta_json` (`jsonb`, NOT NULL; `ReservaPresupuestoInternaDto` serializado).
  - `fecha_creacion` (`timestamptz`, NOT NULL).
  - Índice único `ux_idempotencia_operaciones_clave_operacion` sobre `(clave_idempotencia, operacion)`.
- **Flujo transaccional:**
  1. Validar header `Idempotency-Key` (obligatorio, no vacío, longitud `<= 128`; si falla → `400 IDEMPOTENCY_KEY_REQUERIDA`).
  2. Consultar en BD si existe `(clave, operacion)`. Si existe: comparar `huella_payload`. Si difiere → `409 IDEMPOTENCY_KEY_CONFLICTO`. Si coincide → deserializar `respuesta_json` y devolver `200 OK` sin tocar `ProgramaBeca` ni `MovimientosPresupuestarios`.
  3. Si no existe: iniciar transacción EF Core, ejecutar la operación (en `reservar`: `ExecuteUpdateAsync` `C2` + inserción de `ReservaPresupuestaria` + `MovimientoPresupuestario` + evento Outbox), insertar `RegistroIdempotencia` y hacer `CommitAsync`.
  4. **Carrera simultánea con misma `Idempotency-Key`:** si dos peticiones concurrentes pasan el paso 2 antes del commit, la segunda recibe violación única (`PostgresErrorCodes.UniqueViolation` sobre `ux_idempotencia_operaciones_clave_operacion`) al guardar: hace rollback de su transacción, relee el registro ya comprometido y verifica `huella_payload` (si coincide → `200 OK` con el JSON guardado; si difiere → `409 IDEMPOTENCY_KEY_CONFLICTO`).
  5. **Fallos de negocio (`409 SIN_CUPO_O_PRESUPUESTO`, `404`, `409 TRANSICION_ESTADO_RESERVA_INVALIDA`):** al ocurrir rollback antes de confirmar `RegistroIdempotencia`, no se guarda la clave como exitosa, permitiendo reintentar cuando se libere cupo o se corrija el estado.

- **Alternativas consideradas:**
  - *Usar solo `ux_reserva_presupuestaria_programa_referencia` como hoy hace `ReservarPresupuestoAtomicoAsync`:* descartado porque no cubre `/confirmar`, `/activar` ni `/liberar` (que no reciben body ni crean fila nueva) y falla cuando la reserva ya avanzó de `Reservada` a `Confirmada`/`Activada` y llega un reintento tardío del `POST /reservas` original.
  - *Caché en memoria / Redis:* descartado por romper el principio *stateless* / atomicidad ACID con la base de datos de `MS-PRG` y añadir una dependencia de infraestructura innecesaria.

### 3. Modelo contable, no doble descuento y evaluación explícita de migración EF Core

**Evaluación de migración EF Core:** **Sí se requiere una nueva migración EF Core** (`ContratosInternosIdempotenciaYActivacionReservas`) sobre `ProgramasDbContext` porque el esquema actual carece de soporte para `Activada`, `ComprometidoBecasActivas`, metadatos de reserva interna (`tipo_reserva`, `cupos`, `expira_en`) y la tabla de idempotencia.

Cambios puntuales en el modelo de datos (esquema `programas`):

1. **En `programas_beca` (`ProgramaBeca`):**
   - Nueva columna `comprometido_becas_activas` (`numeric(18,2)`, NOT NULL, default `0.00`, `CHECK (comprometido_becas_activas >= 0)`).
   - Fórmula única de dominio `ProgramaBeca.PresupuestoDisponible`:
     $$\text{PresupuestoDisponible} = \text{PresupuestoTotalAsignado} - \text{PresupuestoReservado} - \text{ComprometidoBecasActivas} - \text{PresupuestoEjecutado}$$
   - Actualizar `ck_programa_beca_presupuesto_dentro_de_limite` a:
     `presupuesto_reservado + comprometido_becas_activas + presupuesto_ejecutado <= presupuesto_total_asignado`.
   - Invariante contable en `ActivarReservaInterna`:
     - `PresupuestoReservado -= reserva.Monto`
     - `ComprometidoBecasActivas += reserva.Monto`
     - `CuposReservados -= reserva.Cupos`
     - `CuposOcupados += reserva.Cupos`
     - Como `PresupuestoReservado + ComprometidoBecasActivas` permanece constante y `CuposReservados + CuposOcupados` permanece constante, **no hay doble descuento** sobre `PresupuestoDisponible` ni sobre `CuposDisponibles`.
2. **En `reservas_presupuestarias` (`ReservaPresupuestaria`):**
   - Extender `EstadoReservaPresupuestaria` con `Activada = 4` y actualizar `ck_reserva_presupuestaria_estado_valido`.
   - Nuevo enum `TipoReservaPresupuestaria { OfertaBeca = 1, Renovacion = 2 }` mapeado a columna `tipo_reserva` (`varchar(20)`, NOT NULL, default `'OFERTA_BECA'`, `CHECK` en `'OFERTA_BECA'`, `'RENOVACION'`).
   - Nueva columna `cupos` (`integer`, NOT NULL, default `1`, `CHECK (cupos >= 0)`).
   - Nueva columna `expira_en` (`timestamptz`, NOT NULL, backfill para filas previas con `fecha_reserva + interval '5 minutes'`).
3. **En `movimientos_presupuestarios` (`MovimientoPresupuestario`):**
   - Extender `TipoMovimientoPresupuestario` con `ConfirmacionReserva = 7` y `ActivacionBeca = 8` (conservando `ConfirmacionDesembolso = 4` para el flujo público existente RF-12), actualizando `ck_movimiento_presupuestario_tipo_valido`.
4. **Nueva tabla `programas.idempotencia_operaciones`:**
   - Columnas e índices descritos en la Decisión 2.

**Compatibilidad con el flujo público `api/v1/programas` (RF-12):**
- Los métodos existentes (`ReservarPresupuesto`, `ConfirmarReservaPresupuesto`, `LiberarReservaPresupuesto`, `CerrarPeriodo`) siguen funcionando sin cambios disruptivos en las pruebas unitarias e integración actuales (`ConfirmarReservaPresupuesto` sigue moviendo a `PresupuestoEjecutado` para RF-12 público; `ReservarPresupuesto` crea con `TipoReservaPresupuestaria.OfertaBeca`, `Cupos = 1`, `ExpiraEn = fechaReserva + 5 minutos`).
- El flujo interno usa métodos dedicados (`ConfirmarReservaInterna`, `ActivarReservaInterna`, `LiberarReservaInterna`) y `ReservarPresupuestoInternoAtomicoAsync` (que lanza `SinCupoOPresupuestoException` con `Codigo = "SIN_CUPO_O_PRESUPUESTO"` y HTTP `409`).
- Nota sobre `ExecuteUpdateAsync` en `ReservarPresupuestoInternoAtomicoAsync`: verifica `Estado in (Activo, Configurado)`, `(CupoTotal - CuposReservados - CuposOcupados) >= cupos` y `(PresupuestoTotalAsignado - PresupuestoReservado - ComprometidoBecasActivas - PresupuestoEjecutado) >= monto`, incrementando `PresupuestoReservado += monto`, `CuposReservados += cupos` y `Version += 1`.

### 4. Seguridad PBAC y alineación con Keycloak

- **Extensión de políticas PBAC en `Ascenso.Programas.Api/Seguridad/`:**
  - Crear `PermisosPrograma` (`Prefijo = "programas:"`, constantes `Crear`, `Leer`, `Editar`, `AsignarCupos` y `EsPoliticaPrograma(string?)`) y `PermisosUniversidad` (`Prefijo = "universidades:"`, constante `Leer` y `EsPoliticaUniversidad(string?)`).
  - Actualizar `ProveedorPoliticasPermiso` para reconocer los prefijos `convocatorias:`, `programas:` y `universidades:` delegando el resto al proveedor predeterminado.
  - Actualizar `ManejadorResultadoAutorizacionConvocatorias` (o helper compartido de prefijos PBAC) para devolver `403 Forbidden` con `ProblemDetails.Extensions["codigo"] = "PERMISO_DENEGADO"` en cualquier política PBAC de `convocatorias:*`, `programas:*` o `universidades:*`.
- **Alineación con `deploy/keycloak/ascenso-realm.json`:**
  - Inspección del realm compartido actual: `roles.client["ascenso-permissions"]` ya define `programas:crear`, `programas:leer`, `programas:editar` y `programas:asignar_cupos`, pero **no** incluye `universidades:leer`. Tampoco existe aún un cliente `service-account` de `MS-POS` en el realm compartido.
  - Cambio mínimo permitido: agregar únicamente `{ "name": "universidades:leer" }` a `roles.client["ascenso-permissions"]` en `deploy/keycloak/ascenso-realm.json`.
  - No agregar bloque `"users"` en `deploy/keycloak/ascenso-realm.json` (protegido por `scripts/generar-realm-local.py`). La asignación de roles de cliente al service account `ms-bec-internal` (`programas:leer`, `programas:asignar_cupos`) o al futuro cliente de servicio de `MS-POS` (`convocatorias:leer`, `programas:leer`, `universidades:leer`) se documenta como coordinación operativa de Keycloak/identidad (en `deploy/keycloak/ascenso-realm.json` no se agregan bloques `users` ni `service-account-*` fuera de la configuración acordada de clientes).

### 5. Reloj determinista y observabilidad

- Para garantizar determinismo en pruebas sin depender de `DateTimeOffset.UtcNow` ni `TimeProvider.System`, las consultas de vigencia de convenio (`GET /condiciones`, `GET /universidades/activas`, `GET /universidades/{id}/validar`) y el cálculo de `expiraEn` en `POST /reservas` inyectan `IRelojConvocatorias` (o una interfaz `IRelojProgramas` / `TimeProvider` respaldada por `RelojSistema` en producción y `RelojFijo` en tests).
- En `IntegrationTests`, verificar todas las fábricas de pruebas (`WebApplicationFactory<Program>`, `ConfiguracionSeguridadTests`, `ModeloPersistenciaProgramasTests`, etc.) para registrar cualquier nuevo servicio o lector si se instancia sin cadena de conexión.

## Risks / Trade-offs

- **[Concurrencia entre `Idempotency-Key` y reintento simultáneo]** → Si dos llamadas paralelas llegan con la misma `Idempotency-Key`, la primera persiste `RegistroIdempotencia` en su transacción y la segunda captura la violación única `23505` en `ux_idempotencia_operaciones_clave_operacion`, revierte y devuelve el registro ya comprometido con `200 OK`.
- **[Inconsistencia entre `ComprometidoBecasActivas` y `PresupuestoEjecutado` al activar]** → En el flujo público existente (`api/v1/programas/{id}/reservas/{ref}/confirmar`) `ConfirmarReservaPresupuesto` sigue sumando a `PresupuestoEjecutado`. En el flujo interno (`internal/v1/programas`), `ConfirmarReservaInterna` mantiene en `PresupuestoReservado` y `ActivarReservaInterna` transfiere a `ComprometidoBecasActivas`. Ambos comparten la restricción `CHECK` `presupuesto_reservado + comprometido_becas_activas + presupuesto_ejecutado <= presupuesto_total_asignado`, evitando sobregiros.
- **[Dependencia de `PeriodoAcademicoId` como `Guid` en internos vs `string` en dominio]** → El modelo actual guarda `PeriodoAcademicoId` como `varchar(40)`. En `GET /condiciones` y `POST /reservas`, `MS-PRG` acepta `Guid` y normaliza con `.ToString("D")` haciendo comparación case-insensitive, evitando migraciones destructivas sobre tablas existentes de `costos_matricula_referencia` o `programas_beca`.
- **[Restricción del sandbox / Docker en `IntegrationTests`]** → En entornos sin Docker activo, las pruebas existentes de `IntegrationTests` validan metadatos EF Core y concurrencia determinista en memoria; durante `apply` se validará la compilación de migración con `ProgramasDbContextFactory` y todas las pruebas unitarias, arquitectura e integración disponibles.
