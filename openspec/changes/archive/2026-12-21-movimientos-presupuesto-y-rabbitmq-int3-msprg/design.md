# Design

## Context

`MS-PRG` (`Apps/services/ms-prg/`) sigue Arquitectura Hexagonal (.NET 10, C#, PostgreSQL en esquema `programas`). Tras el archivo de `contratos-internos-int3-msprg` (`2026-12-15`), `ProgramasInternosController.cs` expone `condiciones`, `disponibilidad`, `reservas`, `confirmar`, `activar` y `liberar`, respaldados por `IdempotenciaOperacionStore` y `programas.idempotencia_operaciones`.

Estado real verificado en el repositorio antes de este diseño:
- `Apps/services/ms-becas/Ascenso.Becas.Infrastructure/Clientes/MovimientosPresupuestoProgramaClient.cs` ya consume `POST internal/v1/programas/{programaBecaId}/movimientos-presupuesto` con `Idempotency-Key` de hasta **200 caracteres** (sin caracteres de control), exige estrictamente `HTTP 200 OK` (cualquier otro código lanza `DependenciaNoDisponibleException`) y valida que el cuerpo JSON coincida con `{ movimientoId, referenciaId, claveIdempotencia, estado: "REGISTRADO" }`.
- `ProgramaBeca.cs` tiene `PresupuestoTotalAsignado`, `PresupuestoReservado`, `ComprometidoBecasActivas`, `PresupuestoEjecutado`, `CupoTotal`, `CuposReservados` y `CuposOcupados`, pero aún **no** separa `ComprometidoBecasSuspendidas` ni `CuposSuspendidos`.
- `MovimientoPresupuestario.cs` no persiste `BecaId` y actualmente exige `monto > 0.00m` para todo tipo distinto de `CierrePeriodo`.
- `IIdempotenciaOperacionStore.cs` (`HuellaIdempotencia.LongitudMaximaClave`) y `RegistroIdempotenciaConfiguracion.cs` limitan `clave_idempotencia` a `128` caracteres.
- `ConfiguracionHangfire.cs` solo registra `CerrarConvocatoriasVencidasJob` (no existe aún job de expiración de reservas pendientes).
- `Ascenso.Programas.Infrastructure/DependencyInjection.cs` registra MassTransit con `bus.UsingInMemory(...)` fijo, aunque `MassTransit.RabbitMQ` `8.5.12` ya está referenciado en `Ascenso.Programas.Infrastructure.csproj` y `Directory.Packages.props`.
- `compose.yaml` define el servicio `rabbitmq` (`rabbitmq:4-management`, puerto interno `5672`, variables `RABBITMQ_DEFAULT_USER` / `RABBITMQ_DEFAULT_PASS`), pero el servicio `ms-prg` aún no depende de él ni recibe sus variables.
- `frontend/src/lib/api/ms-prg/types.ts` consume `BalancePresupuestarioProgramaResponse` con 14 campos concretos.

Ver `proposal.md` para motivación y alcance, y `specs/ms-prg/` para el contrato observable.

## Goals / Non-Goals

**Goals:**
- Alinear 1:1 `POST /internal/v1/programas/{programaBecaId:guid}/movimientos-presupuesto` con `MovimientosPresupuestoProgramaClient.cs` de `MS-BEC`, garantizando idempotencia estricta, `200 OK` tanto en alta como en replay, y atomicidad en PostgreSQL.
- Incorporar bolsas `ComprometidoBecasSuspendidas` y `CuposSuspendidos` sin doble descuento (`RN-PRG-03`) y con compatibilidad total con los 14 campos existentes de `/presupuesto` en el frontend.
- Implementar `ExpirarReservasPendientesJob` en Hangfire para liberar automáticamente reservas `Reservada` (`PENDIENTE`) con `ExpiraEn <= ahoraUtc` (TTL 5 min), seguro ante concurrencia.
- Migrar MassTransit en `MS-PRG` a `UsingRabbitMq` configurable (`Mensajeria:Transporte`: `RabbitMq`/`InMemory`), manteniendo Outbox transaccional EF Core y pruebas sin broker externo.

**Non-Goals:**
- No tocar `frontend/`, `Apps/services/ms-becas/`, `Apps/services/ms-plt/` ni `Apps/services/ms-postulaciones/`.
- No publicar todavía `EventoIntegracion<HechoReportable>` hacia `MS-AUD` (se abordará tras el merge de `ms-aud` a `develop`).
- No implementar `calendario-academico`, `plan-desembolsos`, endpoints de renovación ni `cupos/{becaId}/liberaciones`.

## Decisions

### 1. Contrato HTTP exacto de `POST /internal/v1/programas/{programaBecaId:guid}/movimientos-presupuesto`

Ubicación: `Ascenso.Programas.Api/Controllers/internalv1/ProgramasInternosController.cs`.
Autorización: `[Authorize(Policy = PermisosPrograma.AsignarCupos)]` (`programas:asignar_cupos`), igual que los `POST` internos de reservas.
Encabezado obligatorio: `Idempotency-Key` (`string`, no vacío tras `Trim()`, longitud `1..200`, sin caracteres de control `char.IsControl`).

**Request JSON:**
```json
{
  "becaId": "019abcde-0000-7000-8000-000000000010",
  "periodoAcademicoId": "019abcde-0000-7000-8000-000000000002",
  "referenciaId": "019abcde-0000-7000-8000-000000000099",
  "tipoMovimiento": "DESEMBOLSO_CONFIRMADO",
  "monto": 250.00
}
```
Valores válidos de `tipoMovimiento`: `DESEMBOLSO_CONFIRMADO`, `SUSPENSION`, `REANUDACION`, `REVOCACION`.
Validación de `monto`: `>= 0` con máximo 2 decimales; para `DESEMBOLSO_CONFIRMADO`, `monto > 0`.

**Response `200 OK` (siempre `200 OK`, nunca `201 Created`, tanto en alta como en replay idempotente):**
```json
{
  "movimientoId": "019abcde-0000-7000-8000-000000000123",
  "referenciaId": "019abcde-0000-7000-8000-000000000099",
  "claveIdempotencia": "desembolso-019abcde-...",
  "estado": "REGISTRADO"
}
```

**Códigos HTTP y `ProblemDetails.Extensions["codigo"]`:**

| HTTP | Código | Condición |
| :--- | :--- | :--- |
| `200` | — | Movimiento registrado o replay idempotente válido |
| `400` | `IDEMPOTENCY_KEY_REQUERIDA` | Falta `Idempotency-Key`, está vacía, excede 200 caracteres o tiene caracteres de control |
| `400` | `VALIDACION_INVALIDA` | GUID vacío, `tipoMovimiento` no reconocido, `monto < 0`, `monto == 0` en `DESEMBOLSO_CONFIRMADO` o más de 2 decimales |
| `401` | — | Token ausente o inválido |
| `403` | `PERMISO_DENEGADO` | Sin permiso `programas:asignar_cupos` |
| `404` | `PROGRAMA_BECA_NO_ENCONTRADO` | No existe el `programaBecaId` |
| `409` | `IDEMPOTENCY_KEY_CONFLICTO` | Misma `Idempotency-Key` en `PROGRAMA_MOVIMIENTO_PRESUPUESTO` con payload diferente |
| `409` | `SALDO_COMPROMETIDO_INSUFICIENTE` | Bolsa `ComprometidoBecasActivas < monto` |
| `409` | `CUPO_COMPROMETIDO_INSUFICIENTE` | Bolsa `CuposOcupados < 1` |
| `409` | `SALDO_SUSPENDIDO_INSUFICIENTE` | Bolsa `ComprometidoBecasSuspendidas < monto` |
| `409` | `CUPO_SUSPENDIDO_INSUFICIENTE` | Bolsa `CuposSuspendidos < 1` |

**Idempotencia:**
- Reutiliza `IIdempotenciaOperacionStore` / `programas.idempotencia_operaciones` con operación `PROGRAMA_MOVIMIENTO_PRESUPUESTO` y `estadoHttpExito: 200`.
- Huella SHA-256 canónica (`HuellaIdempotencia.Calcular`) sobre: `operacion`, `programaBecaId` (`"D"`), `becaId` (`"D"`), `periodoAcademicoId` (`"D"`), `referenciaId` (`"D"`), `tipoMovimiento` normalizado en mayúsculas y `monto` formateado invariante (`"0.00"`).
- `HuellaIdempotencia.NormalizarClave` amplía `LongitudMaximaClave` de `128` a `200` y agrega validación `!normalizada.Any(char.IsControl)`.
- En colisión concurrente sobre `ux_idempotencia_operaciones_clave_operacion` (`PostgresErrorCodes.UniqueViolation`), `IdempotenciaOperacionStore` revierte, relee y responde `200 OK` (si la huella coincide) o `409 IDEMPOTENCY_KEY_CONFLICTO` (si difiere).

### 2. Modelo contable de bolsas suspendidas y resolución determinista en `REVOCACION`

**Fórmulas únicas en `ProgramaBeca`:**
- `PresupuestoDisponible = PresupuestoTotalAsignado - PresupuestoReservado - ComprometidoBecasActivas - ComprometidoBecasSuspendidas - PresupuestoEjecutado`
- `CuposDisponibles = CupoTotal - CuposReservados - CuposOcupados - CuposSuspendidos`

**Reglas de transferencia por `tipoMovimiento` (encapsuladas en métodos expresivos de `ProgramaBeca`, sin setters públicos):**

| `tipoMovimiento` externo | `TipoMovimientoPresupuestario` | `ComprometidoBecasActivas` | `ComprometidoBecasSuspendidas` | `PresupuestoEjecutado` | `CuposOcupados` | `CuposSuspendidos` | Efecto en Disponible |
| :--- | :--- | :---: | :---: | :---: | :---: | :---: | :--- |
| `DESEMBOLSO_CONFIRMADO` | `ConfirmacionDesembolso` (`4`) | `-monto` | `0` | `+monto` | `0` | `0` | Sin cambio |
| `SUSPENSION` | `SuspensionBeca` (`9`) | `-monto` | `+monto` | `0` | `-1` | `+1` | Sin cambio |
| `REANUDACION` | `ReanudacionBeca` (`10`) | `+monto` | `-monto` | `0` | `+1` | `-1` | Sin cambio |
| `REVOCACION` (si beca activa) | `RevocacionBeca` (`11`) | `-monto` | `0` | `0` | `-1` | `0` | `+monto` y `+1 cupo` |
| `REVOCACION` (si beca suspendida) | `RevocacionBeca` (`11`) | `0` | `-monto` | `0` | `0` | `-1` | `+monto` y `+1 cupo` |

**Resolución de bolsa en `REVOCACION`:**
- Se agrega la columna nullable `beca_id` (`uuid`) en `movimientos_presupuestarios` y propiedad `Guid? BecaId { get; private set; }` en `MovimientoPresupuestario`.
- Al procesar `REVOCACION`, el handler consulta en `IProgramaBecaRepository` el último movimiento de ciclo de vida (`SuspensionBeca` o `ReanudacionBeca`) registrado para `(programaBecaId, becaId)`:
  - Si el último fue `SuspensionBeca`, la revocación descuenta de la bolsa **suspendida** (`ComprometidoBecasSuspendidas` y `CuposSuspendidos`).
  - En cualquier otro caso (fue `ReanudacionBeca` o no hay suspensión previa), descuenta de la bolsa **activa** (`ComprometidoBecasActivas` y `CuposOcupados`).
- Se ajusta `MovimientoPresupuestario.Crear(...)` para permitir `monto == 0.00m` en `CierrePeriodo`, `SuspensionBeca`, `ReanudacionBeca` y `RevocacionBeca`, exigiendo `monto > 0.00m` en el resto de tipos (incluyendo `ConfirmacionDesembolso`).

**Puntos críticos adicionales a actualizar en el mismo cambio (para no introducir sobreasignación):**
- `ProgramaBeca.ReajustarAsignacionFondo`: incluir `ComprometidoBecasSuspendidas` en el piso mínimo de presupuesto comprometido (`PresupuestoReservado + ComprometidoBecasActivas + ComprometidoBecasSuspendidas + PresupuestoEjecutado`).
- `ProgramaBecaRepository.ReservarPresupuestoAtomicoAsync` y `ReservarPresupuestoInternoAtomicoAsync`: incluir `programa.CuposSuspendidos` y `programa.ComprometidoBecasSuspendidas` en los predicados `WHERE` de `ExecuteUpdateAsync`.
- Concurrencia optimista en `RegistrarMovimientoPresupuestoInterno`: ejecutar la actualización bajo transacción con recarga/manejo de `Version` de `ProgramaBeca` (o verificación atómica dentro de la transacción de `IdempotenciaOperacionStore`) para evitar condiciones de carrera entre movimientos simultáneos sobre el mismo programa.

### 3. Cambios de esquema EF Core y compatibilidad con `/presupuesto` en Frontend

Se requiere **una nueva migración EF Core** sobre `ProgramasDbContext` (esquema `programas`), no destructiva y con valores por defecto seguros:
1. **`programas_beca`:**
   - Nueva columna `comprometido_becas_suspendidas` (`numeric(18,2)`, NOT NULL, default `0.00`).
   - Nueva columna `cupos_suspendidos` (`integer`, NOT NULL, default `0`).
   - Nuevos `CHECK`: `ck_programa_beca_comprometido_suspendidas_no_negativo` (`comprometido_becas_suspendidas >= 0`), `ck_programa_beca_cupos_suspendidos_no_negativo` (`cupos_suspendidos >= 0`).
   - Actualizar `CHECK` existentes:
     - `ck_programa_beca_cupos_dentro_de_limite`: `cupos_reservados + cupos_ocupados + cupos_suspendidos <= cupo_total`.
     - `ck_programa_beca_presupuesto_dentro_de_limite`: `presupuesto_reservado + comprometido_becas_activas + comprometido_becas_suspendidas + presupuesto_ejecutado <= presupuesto_total_asignado`.
2. **`movimientos_presupuestarios`:**
   - Nueva columna `beca_id` (`uuid`, nullable).
   - Actualizar `ck_movimiento_presupuestario_tipo_valido` con `SUSPENSION_BECA`, `REANUDACION_BECA`, `REVOCACION_BECA` y `EXPIRACION_RESERVA` (además de los 8 existentes).
   - Nuevo índice `ix_movimiento_presupuestario_programa_beca` sobre `(programa_beca_id, beca_id, fecha_movimiento DESC)` filtrado donde `beca_id IS NOT NULL`.
3. **`reservas_presupuestarias`:**
   - Nuevo índice `ix_reservas_presupuestarias_estado_expira_en` sobre `(estado, expira_en)` para acelerar la consulta de reservas pendientes vencidas del job Hangfire.
4. **`idempotencia_operaciones`:**
   - Ampliar `clave_idempotencia` de `varchar(128)` a `varchar(200)`.

**Compatibilidad hacia atrás con `GET /api/v1/programas/{id}/balance` y `/presupuesto`:**
- Se agregan al final de `BalancePresupuestarioProgramaResponse` (con valor por defecto o mapeados desde `ProgramaBeca`) tres campos opcionales/aditivos:
  - `decimal ComprometidoBecasActivas = 0.00m`
  - `decimal ComprometidoBecasSuspendidas = 0.00m`
  - `int CuposSuspendidos = 0`
- Los 14 campos actuales (`programaBecaId`, `codigo`, `nombre`, `estado`, `moneda`, `presupuestoTotalAsignado`, `presupuestoReservado`, `presupuestoEjecutado`, `presupuestoDisponible`, `cupoTotal`, `cuposReservados`, `cuposOcupados`, `cuposDisponibles`, `fechaUltimaModificacion`) mantienen exactamente su nombre, posición y tipo en JSON, por lo que `frontend/src/lib/api/ms-prg/types.ts` y la vista `/presupuesto` continúan funcionando sin cambios.

### 4. Diseño de `ExpirarReservasPendientesJob` (Hangfire)

- Ubicación: `Ascenso.Programas.Infrastructure/Trabajos/ExpirarReservasPendientesJob.cs` siguiendo el patrón exacto de `CerrarConvocatoriasVencidasJob.cs`.
- Decorado con `[DisableConcurrentExecution(timeoutInSeconds: 300)]`.
- Delega en `ExpirarReservasPendientesCommandHandler` (inyección de `IRelojConvocatorias` para pruebas deterministas con reloj fijo).
- **Algoritmo por lote:**
  1. Consultar los pares `(reservaId, programaBecaId)` donde `estado == 'RESERVADA'` y `expira_en <= ahoraUtc` (ordenados por `expira_en`, tamaño de lote configurable p. ej. `100`).
  2. Por cada reserva candidata, abrir una transacción independiente: ejecutar transición atómica condicional sobre `reservas_presupuestarias` (`WHERE id = reservaId AND estado = 'RESERVADA' AND expira_en <= ahoraUtc` → `estado = 'LIBERADA'`, `motivo_liberacion`, `fecha_resolucion`, `version + 1`). Si `filasAfectadas == 0`, omitir (otra instancia o una llamada `/confirmar`/`/liberar` ganó la carrera).
  3. Descontar `presupuesto_reservado -= monto` y `cupos_reservados -= cupos` con `ExecuteUpdateAsync` condicional sobre `programas_beca`, insertar `MovimientoPresupuestario` (`TipoMovimientoPresupuestario.ExpiracionReserva`), encolar `ReservaPresupuestoLiberada` en el Outbox y confirmar la transacción.
- Registro en `ConfiguracionHangfire.cs`: constante `IdJobExpiracionReservas = "expirar-reservas-pendientes"` e intervalo `Hangfire:IntervaloExpiracionReservas` (default `*/1 * * * *`, `TimeZoneInfo.Utc`).
- Nota: el método de dominio en `ProgramaBeca` (`ExpirarReservaPendiente`) y la lógica en repositorio mantienen el encapsulamiento de `Domain` (cero setters públicos).

### 5. Migración de MassTransit a RabbitMQ real

- Crear `OpcionesMensajeriaProgramas` (sección `"Mensajeria"`) con `Transporte` (`"RabbitMq"` o `"InMemory"`, default `"InMemory"` cuando no se configura para no romper pruebas existentes) y `OpcionesRabbitMqProgramas` (sección `"RabbitMq"`) con `Host`, `Port` (`5672`), `VirtualHost` (`"/"`), `Username` y `Password`.
- En `Ascenso.Programas.Infrastructure/DependencyInjection.cs`:
  - Mantener `bus.AddEntityFrameworkOutbox<ProgramasDbContext>(outbox => { outbox.UsePostgres(); outbox.UseBusOutbox(); })`.
  - Si `Transporte == "RabbitMq"`: validar que `Host` no esté vacío (fail-fast con `InvalidOperationException`) y registrar `bus.UsingRabbitMq((ctx, cfg) => { cfg.Host(...); cfg.ConfigureEndpoints(ctx); })`.
  - Si `Transporte == "InMemory"`: registrar `bus.UsingInMemory(...)` para tests y entornos locales sin broker.
- En `Apps/services/ms-prg/Ascenso.Programas.Api/appsettings.json`: agregar secciones `"Mensajeria"` (`"Transporte": "RabbitMq"`) y `"RabbitMq"` (host `localhost`, port `5673` o documentado para local vs Docker) y `"Hangfire:IntervaloExpiracionReservas": "*/1 * * * *"`. *Nota:* se debe asegurar que las fábricas de `IntegrationTests` sobreescriban `Mensajeria:Transporte = "InMemory"` para no requerir broker externo en CI.
- En `compose.yaml` (servicio `ms-prg`, perfil `ms-prg`):
  - Agregar `rabbitmq: condition: service_healthy` en `depends_on`.
  - Agregar variables de entorno:
    - `Mensajeria__Transporte: RabbitMq`
    - `RabbitMq__Host: rabbitmq`
    - `RabbitMq__Port: 5672`
    - `RabbitMq__VirtualHost: /`
    - `RabbitMq__Username: ${RABBITMQ_DEFAULT_USER:-becas}`
    - `RabbitMq__Password: ${RABBITMQ_DEFAULT_PASS:-becas_local_only}`
- `MassTransit.RabbitMQ` `8.5.12` ya se encuentra referenciado en `Ascenso.Programas.Infrastructure.csproj` y `Directory.Packages.props`: no se requieren nuevos paquetes NuGet ni regenerar `packages.lock.json` salvo que se añadan nuevas referencias en tests.

## Risks / Trade-offs

- **[Divergencia de `Idempotency-Key` entre `MS-BEC` (200 chars) y `MS-PRG` (128 chars)]** → Mitigación: ampliar `HuellaIdempotencia.LongitudMaximaClave` y la columna `clave_idempotencia` a `varchar(200)` y rechazar caracteres de control, manteniendo compatibilidad con todas las claves existentes `<= 128`.
- **[Carrera entre `ExpirarReservasPendientesJob` y `/confirmar` o `/liberar`]** → Mitigación: actualización condicional `WHERE estado = 'RESERVADA' AND expira_en <= ahoraUtc` dentro de transacción independiente por reserva; si otro flujo ganó la carrera (`0` filas afectadas), el job omite sin error ni doble liberación.
- **[Incertidumbre sobre la bolsa origen en `REVOCACION`]** → Mitigación: `beca_id` en `movimientos_presupuestarios` permite consultar exactamente si el último evento de ciclo de vida de la beca fue `SUSPENSION_BECA` o `REANUDACION_BECA`. Si no existe movimiento previo de suspensión para esa beca en el programa, asume bolsa activa.
- **[Fábricas de `IntegrationTests` si `appsettings.json` fija `Transporte: "RabbitMq"`]** → Mitigación: auditar todas las fábricas de `Apps/services/ms-prg/tests/Ascenso.Programas.IntegrationTests/` para fijar `Mensajeria:Transporte = "InMemory"` en el entorno de pruebas y agregar una prueba dedicada de configuración fail-fast y/o conexión RabbitMQ (con `Testcontainers.RabbitMq`, ya presente en `Directory.Packages.props`).
