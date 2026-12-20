# Design: Gestión de Periodos Académicos y Contratos Internos (RF-38 / HU 38.1)

## Context

`MS-PLT` (`Ascenso.Plataforma`) es el microservicio dueño del Bounded Context `BC-01` (Identidad, Acceso, Calendario y Comunicaciones) bajo arquitectura Hexagonal y DDD estricto en `.NET 10` + PostgreSQL 17 (`esquema plataforma`) + MassTransit/RabbitMQ.

Al contrastar la HU 38.1 con `docs/Explicacion_del_DDD_V7.md` (`PeriodoAcademico`, `RN-PLT-04`, `C1`, `C7`, `DEC-08`), `docs/est_ndar_de_permisos_y_realm.md` (§4 y §6) y el código ya mergeado en `origin/develop` de `MS-PRG`, `MS-POS` y `MS-BEC`, se establecen las siguientes decisiones de diseño para mantener 100% de compatibilidad entre servicios sin duplicar vocabularios.

## Goals / Non-Goals

**Goals:**
- Implementar el agregado raíz `PeriodoAcademico` puro en `Domain` con invariantes de código normalizado, secuencia positiva única, rango `FechaInicio < FechaFin` permitiendo solapamiento entre periodos consecutivos y mutabilidad estricta por estado.
- Exponer la API administrativa `/api/v1/periodos-academicos` con PBAC (`calendario:gestionar`) y 2FA obligatorio (sin OTP) en escrituras, lectura para usuarios internos autenticados y concurrencia optimista (`Version` → `409 CONCURRENCY_CONFLICT`).
- Exponer los contratos internos `/internal/v1/periodos-academicos/{id}` y `/internal/v1/periodos-academicos/actual` compatibles desde el primer día con los clientes HTTP ya existentes en `MS-PRG` y `MS-POS` (y con el campo `periodoAcademicoId` esperado por `MS-BEC`).
- Publicar los eventos `PeriodoAcademicoCreado` y `PeriodoAcademicoActualizado` (con actor, fecha UTC, antes/después y motivo) hacia `MS-AUD` y RabbitMQ de forma tolerante a fallos post-commit (sin bloquear la transacción ante caída del broker).

**Non-Goals:**
- La transición manual atómica `VIGENTE → FINALIZADO` y `PROGRAMADO → VIGENTE` (`C7`), el permiso `calendario:activar_periodo`, la alerta preventiva por fecha de inicio y el evento `PeriodoAcademicoActivado` pertenecen exclusivamente a **HU 38.2**.
- No se modifican `MS-PRG`, `MS-POS`, `MS-BEC` ni `deploy/keycloak/ascenso-realm.json`.
- No se crea ningún job automático de cambio de periodo.

## Decisions

### 1. Vocabulario oficial de estados y atributos (`EstadoPeriodo`)
- **Decisión:** Usar el enum `EstadoPeriodo` con valores `Programado` (`PROGRAMADO`), `Vigente` (`VIGENTE`) y `Finalizado` (`FINALIZADO`), junto a las propiedades `OrdenSecuencia` (`int`) y `EsActual` (`bool`), alineados literalmente con `docs/Explicacion_del_DDD_V7.md` (`PeriodoAcademico`, `RN-PLT-04`), `docs/est_ndar_de_permisos_y_realm.md` §6, `MS-PRG` (`ValidadorDisponibilidadConvocatoria`) y `MS-POS` (`EstadoPeriodoAcademico`).
- **Equivalencia de negocio con la HU:** `PROGRAMADO` equivale a "Planificado", `VIGENTE` (`EsActual = true`) equivale a "Actual" y `FINALIZADO` (`EsActual = false`) equivale a "Histórico".
- **Alternativa descartada:** Usar `PLANIFICADO / ACTUAL / HISTORICO` en dominio y traducirlos en los endpoints internos; se descartó para evitar dos vocabularios distintos para el mismo concepto dentro del mismo microservicio.

### 2. Normalización y límites de atributos en `PeriodoAcademico`
- `Codigo`: obligatorio, recortado (`Trim`) y normalizado a mayúsculas invariantes (`ToUpperInvariant`), longitud en `[1, 32]`, sin espacios internos de control (p. ej. `"2026-1"`, `"2026-I"`). Índice único `ux_periodos_academicos_codigo` en PostgreSQL.
- `Nombre`: obligatorio, recortado, longitud en `[1, 120]` (p. ej. `"Primer Semestre 2026"`).
- `OrdenSecuencia`: entero estrictamente positivo (`>= 1`). Índice único `ux_periodos_academicos_orden_secuencia` en PostgreSQL. Gobierna el orden cronológico/secuencial de listado independientemente del solapamiento de fechas.
- `FechaInicio` y `FechaFin`: `DateOnly` con invariante estricta `FechaInicio < FechaFin` (`400 RANGO_FECHAS_PERIODO_INVALIDO`, respaldada además por `CHECK (fecha_inicio < fecha_fin)` en PostgreSQL). **No** se prohíbe solapamiento con otros periodos.
- `MotivoUltimaExtension`: opcional (`null`) al crear; obligatorio no vacío y longitud `[1, 500]` al modificar un periodo en estado `VIGENTE` (`400 MOTIVO_EXTENSION_REQUERIDO`).
- Estado inicial al crear: siempre `Estado = EstadoPeriodo.Programado` y `EsActual = false`.

### 3. Matriz de mutabilidad y prioridad de validaciones al actualizar (`PUT /api/v1/periodos-academicos/{id}`)
1. Si el periodo no existe → `404 PERIODO_ACADEMICO_NO_ENCONTRADO`.
2. **Prioridad de estado inmutable:**
   - Si `Estado == Finalizado` → rechazar **siempre** con `409 PERIODO_INMUTABLE` (antes de evaluar cambios de campos o concurrencia secundaria).
   - Si `Version != versionEsperada` → `409 CONCURRENCY_CONFLICT` (`ExcepcionConflictoConcurrencia`).
   - Si `Estado == Vigente`:
     - Si `codigoNormalizado != Codigo`, `ordenSecuencia != OrdenSecuencia` o `fechaInicio != FechaInicio` → `409 PERIODO_INMUTABLE`.
     - Si `string.IsNullOrWhiteSpace(motivo)` o `motivo.Trim().Length > 500` → `400 MOTIVO_EXTENSION_REQUERIDO` / `400 VALIDACION_INVALIDA`.
     - Si `fechaInicio >= fechaFin` → `400 RANGO_FECHAS_PERIODO_INVALIDO`.
     - Actualiza `Nombre`, `FechaFin`, `MotivoUltimaExtension` y llama `ActualizarAuditoria(actorId, ahoraUtc)` (incrementando `Version`).
   - Si `Estado == Programado`:
     - Valida `Codigo`, `Nombre`, `OrdenSecuencia >= 1`, `FechaInicio < FechaFin`.
     - Valida unicidad de `Codigo` (excluyendo el propio `Id`, `409 CODIGO_PERIODO_DUPLICADO`) y de `OrdenSecuencia` (excluyendo el propio `Id`, `409 ORDEN_SECUENCIA_PERIODO_DUPLICADO`).
     - Actualiza todos los campos editables y llama `ActualizarAuditoria(actorId, ahoraUtc)`.

### 4. Protección contra borrado (`DELETE /api/v1/periodos-academicos/{id}`) sin acoplamiento a otros MS
- **Decisión:**
  1. Si el periodo no existe → `404 PERIODO_ACADEMICO_NO_ENCONTRADO`.
  2. Si `Estado` es `Vigente` o `Finalizado` (o `EsActual == true`) → rechazar directamente en dominio/aplicación con `409 PERIODO_EN_USO`.
  3. Si `Estado == Programado` → invocar el puerto `IVerificadorUsoPeriodoAcademico.TieneRegistrosAsociadosAsync(periodoId, ct)`. Si devuelve `true`, rechazar con `409 PERIODO_EN_USO`. Si devuelve `false`, eliminar el registro de `periodos_academicos` dentro de la transacción.
  4. Adaptador por defecto en `Infrastructure`: `VerificadorUsoPeriodoAcademicoSinOperacion` (retorna `false`, siguiendo el mismo patrón de `ValidadorProgramasSinOperacion` en HU 37.2 y `VerificadorTitularidadReferenciaSinOperacion` en HU 32.1), dejando el puerto listo para conectar verificaciones HTTP contra `MS-PRG`/`MS-BEC` cuando esos servicios expongan su endpoint de consulta de uso.

### 5. Autorización PBAC + 2FA y Contratos Internos (`/internal/v1/periodos-academicos`)
- **API pública (`/api/v1/periodos-academicos`):**
  - `GET /api/v1/periodos-academicos` (con query opcional `?estado=PROGRAMADO|VIGENTE|FINALIZADO`), `GET /api/v1/periodos-academicos/{id:guid}` y `GET /api/v1/periodos-academicos/actual`: `[Authorize]` (cualquier usuario autenticado).
  - `POST /api/v1/periodos-academicos`, `PUT /api/v1/periodos-academicos/{id:guid}` y `DELETE /api/v1/periodos-academicos/{id:guid}`: `[Authorize(Policy = PoliticasPermisosPlataforma.GestionCalendario)]` (`calendario:gestionar`) + `[ServiceFilter(typeof(FiltroSegundoFactorRequerido))]` (exige 2FA vigente; no exige OTP).
- **Contratos internos (`/internal/v1/periodos-academicos`):**
  - `GET /internal/v1/periodos-academicos/{id:guid}` → `200 OK` con `{ id, periodoAcademicoId, codigo, nombre, ordenSecuencia, fechaInicio, fechaFin, estado, esActual }` (cubre 100% los campos exigidos por `docs/est_ndar_de_permisos_y_realm.md` §6 y `MS-PRG`: `id`, `nombre`, `estado`, `fechaInicio`, `fechaFin`; `404` si no existe).
  - `GET /internal/v1/periodos-academicos/actual` → `200 OK` con el mismo DTO para el periodo único con `EsActual == true` (cubre simultáneamente `MS-POS` —que lee `id`, `nombre`, `estado`— y `MS-BEC` —que lee `periodoAcademicoId`, `codigo`, `nombre`, `ordenSecuencia`, `fechaInicio`, `fechaFin`, `estado`, `esActual`—; `404` si no hay periodo actual).
  - **Seguridad interna configurable:** los clientes actuales de `MS-PRG` y `MS-POS` invocan estas rutas de red interna sin token Bearer ni 2FA humano. Se agrega la opción booleana `Seguridad:ExigirAutenticacionContratosInternos` en `OpcionesSeguridadPlataforma` (`false` por defecto para interoperabilidad inmediata con `MS-PRG` y `MS-POS`; si es `true`, exige `User.Identity?.IsAuthenticated == true` devolviendo `401` si falta token, sin exigir 2FA humano).

### 6. Persistencia PostgreSQL, concurrencia y eventos post-commit
- Tabla `plataforma.periodos_academicos`:
  - `id` (`uuid` PK), `codigo` (`varchar(32)` NOT NULL), `nombre` (`varchar(120)` NOT NULL), `orden_secuencia` (`integer` NOT NULL), `fecha_inicio` (`date` NOT NULL), `fecha_fin` (`date` NOT NULL), `estado` (`varchar(20)` NOT NULL), `es_actual` (`boolean` NOT NULL), `motivo_ultima_extension` (`varchar(500)` NULL), columnas auditables de `EntidadAuditable` y `version` (`integer` NOT NULL `IsConcurrencyToken()`).
  - Índices:
    - `ux_periodos_academicos_codigo` (UNIQUE sobre `codigo`).
    - `ux_periodos_academicos_orden_secuencia` (UNIQUE sobre `orden_secuencia`).
    - `ux_periodos_academicos_unico_actual` (UNIQUE filtrado sobre `es_actual` con `WHERE es_actual = true`, cumpliendo `RN-PLT-04` y dejando el motor blindado desde HU 38.1 para HU 38.2).
  - Check constraints: `ck_periodos_academicos_rango_fechas` (`fecha_inicio < fecha_fin`) y `ck_periodos_academicos_orden_positivo` (`orden_secuencia > 0`).
- `TraductorExcepcionesPersistencia` mapea `ux_periodos_academicos_codigo` → `CodigoPeriodoDuplicadoException` (`409`), `ux_periodos_academicos_orden_secuencia` → `OrdenSecuenciaPeriodoDuplicadoException` (`409`) y `ux_periodos_academicos_unico_actual` → `PeriodoActualDuplicadoException` (`409 PERIODO_ACTUAL_DUPLICADO`).
- **Eventos post-commit (`DEC-08`):** tras `GuardarCambiosAsync`, los command handlers publican en `IPublicadorAuditoria` y `IPublicadorEventosPlataforma` (`PeriodoAcademicoCreado` / `PeriodoAcademicoActualizado`) dentro de `try/catch` que registra cualquier fallo en `IRegistradorFalloAuditoria` sin revertir la transacción confirmada.

## Risks / Trade-offs

- **[Riesgo] `MS-BEC` valida `estado == "ACTIVO"` en `PeriodosAcademicosClient`:** Se mitiga dejando documentado el hallazgo y emitiendo `periodoAcademicoId` + todos los campos en `/internal/v1/periodos-academicos/actual`; al levantar el ecosistema integrado se alineará esa constante de `MS-BEC` al estándar oficial `"VIGENTE"`.
- **[Riesgo] `MS-PRG` valida `estado == "VIGENTE"` en `ValidadorDisponibilidadConvocatoria`:** Se respeta el límite de alcance de no tocar `MS-PRG` en esta HU; `MS-PLT` ya permite crear y asociar periodos `PROGRAMADO` y los expone por `/internal/v1/periodos-academicos/{id}`.
- **[Riesgo] Fábricas de pruebas de integración sin `ConnectionStrings:Plataforma`:** Todo nuevo puerto (`IPeriodoAcademicoRepository`, `IVerificadorUsoPeriodoAcademico`) debe quedar registrado con dobles por defecto en `PlataformaWebApplicationFactory` y revisado en las demás fábricas de `IntegrationTests`.
