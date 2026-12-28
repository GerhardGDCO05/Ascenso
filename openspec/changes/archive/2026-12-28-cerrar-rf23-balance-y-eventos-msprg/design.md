# Design: Cierre de RF-23 (Balance y Eventos Financieros en `MS-PRG`)

## Context

Ver `proposal.md` para la motivación y alcance general. En el estado actual de `MS-PRG`:
- `ProgramaBeca` hereda de `EntidadAuditable` (`Version` inicializa en `1` y `ActualizarAuditoria(...)` incrementa `Version++` en toda mutación de dominio; los `ExecuteUpdateAsync` atómicos en `ProgramaBecaRepository` también incrementan `Version = Version + 1`).
- Las reservas de tipo `TipoReservaPresupuestaria.OfertaBeca` y `TipoReservaPresupuestaria.Renovacion` se acumulan hoy en la misma columna `presupuesto_reservado`, impidiendo separar `comprometidoOfertasPendientes` de `reservasRenovacionEnCurso` (DDD V7 §2.2).
- `frontend/` consume `GET /api/v1/programas/{programaId}/balance` leyendo `presupuestoReservado`, `presupuestoEjecutado`, `presupuestoDisponible`, `cuposReservados`, `cuposOcupados` y `cuposDisponibles` (`frontend/src/lib/api/ms-prg/types.ts` y `cierre-periodo-modal.tsx`).
- `MS-AUD` usa el sobre `EventoIntegracion<T>` en el namespace `Ascenso.Contratos.Auditoria` (`eventId`, `occurredAt`, `correlationId`, `producer`, `aggregateId`, `aggregateVersion`, `payload`) y hoy solo consume `HechoReportable` para RF-33/34/40.
- `MS-BEC` invoca `POST /internal/v1/programas/{programaId}/reservas/{reservaId}/liberar` sin cuerpo o con motivo opcional, mientras que `ExpirarReservasPendientes` usa el motivo fijo `"EXPIRACION_AUTOMATICA_TTL"`.

## Goals / Non-Goals

**Goals:**
- Alinear 100% la fórmula de disponibilidad y las bolsas de `ProgramaBeca` con DDD V7 §2.2 y `RN-PRG-03` mediante 1 migración EF Core aditiva.
- Mantener 100% retrocompatibilidad en `GET /api/v1/programas/{programaId}/balance` y en `HechoReportable`.
- Garantizar entrega atómica vía Outbox de `EventoIntegracion<MovimientoFinancieroPrograma>` v1 con snapshot completo de bolsas, conteos/cupos, `aggregateVersion` estrictamente monótono y `tipoCierre` conforme a `DEC-03` en todas las operaciones financieras y de cupos.
- Entregar evidencia reproducible en PostgreSQL 16 + Outbox (`Testcontainers`) y contratos actualizados (`eventos.md`, `asyncapi.json`, `evidencia-integracion.md`) listos para consumo en `MS-AUD`.

**Non-Goals:**
- Modificar código, migraciones o pruebas de `MS-AUD`, `MS-BEC`, `MS-POS`, `MS-PLT`, `frontend/` o `compose.yaml`.
- Eliminar o romper los eventos existentes (`HechoReportable`, `PresupuestoProgramaConfirmado`, `PresupuestoProgramaReservado`, `ReservaPresupuestoLiberada`, `PeriodoProgramaCerrado`).

## Decisions

### 1. Separación de bolsa `ReservasRenovacionEnCurso` en `ProgramaBeca` (Migración EF Core aditiva)
- **Decisión:** Agregar la propiedad `public decimal ReservasRenovacionEnCurso { get; private set; }` en `ProgramaBeca`, mapeada a la columna `reservas_renovacion_en_curso` (`decimal(18,2) NOT NULL DEFAULT 0.00`) en `programas.programas_beca`, con `CHECK` constraints:
  - `ck_programa_beca_reservas_renovacion_no_negativo`: `reservas_renovacion_en_curso >= 0`
  - `ck_programa_beca_presupuesto_dentro_de_limite`: `presupuesto_reservado + reservas_renovacion_en_curso + comprometido_becas_activas + comprometido_becas_suspendidas + presupuesto_ejecutado <= presupuesto_total_asignado`
- **Fórmula en dominio:**
  - `ComprometidoOfertasPendientes => PresupuestoReservado` (propiedad de solo lectura/alias semántico; la columna `presupuesto_reservado` conserva únicamente ofertas pendientes).
  - `PresupuestoDisponible => decimal.Round(PresupuestoTotalAsignado - PresupuestoReservado - ReservasRenovacionEnCurso - ComprometidoBecasActivas - ComprometidoBecasSuspendidas - PresupuestoEjecutado, 2, MidpointRounding.AwayFromZero)`.
- **Enrutamiento por `TipoReservaPresupuestaria`:**
  - `ReservarPresupuestoInternoAtomicoAsync`: si `tipoReserva == TipoReservaPresupuestaria.Renovacion`, ejecuta `SetProperty(p => p.ReservasRenovacionEnCurso, p => p.ReservasRenovacionEnCurso + montoRedondeado)`; si es `OfertaBeca`, incrementa `PresupuestoReservado`. En ambos casos la cláusula `WHERE` descuenta las 5 bolsas (`RN-PRG-03`).
  - `ActivarReservaInterna`, `LiberarReservaInterna` (desde `Reservada`/`Confirmada`), `ExpirarReservaPendiente` y `ExpirarReservaPendienteAtomicaAsync`: inspeccionan `reserva.TipoReserva` y descuentan de `ReservasRenovacionEnCurso` (si es `Renovacion`) o de `PresupuestoReservado` (si es `OfertaBeca`).
- **Alternativa considerada:** Calcular `reservasRenovacionEnCurso` al vuelo sumando filas en `reservas_presupuestarias`. Descartada porque no permite proteger `RN-PRG-03` en un `CHECK` constraint directo sobre `programas_beca` ni garantiza lectura O(1) bajo concurrencia `C2`.

### 2. Retrocompatibilidad de `GET /api/v1/programas/{programaId}/balance`
- **Decisión:** Agregar dos parámetros opcionales al final de `BalancePresupuestarioProgramaResponse`:
  - `decimal ComprometidoOfertasPendientes = 0.00m` (`programa.PresupuestoReservado`)
  - `decimal ReservasRenovacionEnCurso = 0.00m` (`programa.ReservasRenovacionEnCurso`)
  - Y calcular `PresupuestoReservado` en el DTO como `decimal.Round(programa.PresupuestoReservado + programa.ReservasRenovacionEnCurso, 2, MidpointRounding.AwayFromZero)`.
- **Justificación:** `frontend/` usa `balance.presupuestoReservado` para mostrar reservas activas y bloquear el cierre de período en `cierre-periodo-modal.tsx`. Mantener `presupuestoReservado` igual a la suma de ofertas pendientes + renovaciones en curso evita romper la UI existente y simultáneamente expone el desglose exacto de DDD V7 §2.2.

### 3. Cálculo exacto y sin ambigüedad de conteos/cupos del snapshot
En `ProgramaBeca` y `programas.reservas_presupuestarias` todos los conteos del snapshot se obtienen de forma determinista dentro de la misma transacción:
- `ofertasPendientes`: conteo de reservas del programa con `TipoReserva == OfertaBeca` y `Estado in (Reservada, Confirmada)`.
- `reservasRenovacion`: conteo de reservas del programa con `TipoReserva == Renovacion` y `Estado in (Reservada, Confirmada)`.
- `becasActivas`: `programa.CuposOcupados` (invariante 1:1 con cupos ocupados activos).
- `becasSuspendidas`: `programa.CuposSuspendidos` (invariante 1:1 con cupos suspendidos).
- `cupoTotal`: `programa.CupoTotal`.
- `cuposOcupadosActivos`: `programa.CuposOcupados`.
- `cuposSuspendidos`: `programa.CuposSuspendidos`.
- `cuposRetenidosEnOfertas`: `programa.CuposReservados` (cupos retenidos en reservas `Reservada`/`Confirmada`; las renovaciones suelen reservar `cupos = 0` pues el becario ya posee cupo ocupado).
- **Cómo se leen en operaciones con `ExecuteUpdateAsync`:** Tanto `ReservarPresupuestoInternoAtomicoAsync` (que ya recarga `ObtenerPorIdAsync` con `Include(ReservasPresupuestarias)`) como `ExpirarReservaPendienteAtomicaAsync` (donde se consultará el programa actualizado o conteos agregados con `CountAsync` dentro de la misma transacción `FOR UPDATE`) obtienen los conteos exactos post-mutación antes de encolar el mensaje en Outbox.

### 4. Sobre `EventoIntegracion<MovimientoFinancieroPrograma>`, `version = 1` y `aggregateVersion` monótono
- **Decisión sobre el sobre:** Extender `EventoIntegracion<T>` en `Ascenso.Contratos.Auditoria` (en `MS-PRG`) agregando `[JsonPropertyName("version")] public int Version { get; init; } = 1;` con valor por defecto `1`.
  - Esto cumple exactamente el sobre acordado con `MS-AUD` (`eventId`, `occurredAt`, `correlationId`, `producer`, `aggregateId`, `aggregateVersion`, `version = 1`, `payload`) y es 100% compatible con `HechoReportable` en `MS-AUD` (System.Text.Json ignora propiedades adicionales desconocidas en deserialización).
- **Topología MassTransit:** Registrar `configuracion.Message<EventoIntegracion<MovimientoFinancieroPrograma>>(m => m.SetEntityName("Ascenso.Programas:MovimientoFinancieroPrograma"));` tanto en `UsingRabbitMq` como en `UsingInMemory` en `DependencyInjection.cs`.
- **Monotonicidad de `aggregateVersion`:**
  - `ProgramaBeca.Version` incrementa en `1` en cada llamada a `ActualizarAuditoria` y en cada `ExecuteUpdateAsync` financiero.
  - **Caso borde crítico (`AsignarPresupuestoDonantes` con N donantes en un mismo comando):** Si el comando procesa múltiples asignaciones en un bucle `foreach`, si construyéramos los eventos al final del bucle todos leerían el `programa.Version` final (duplicado). **Solución:** Capturar `Version` y snapshot del balance (o emitir el evento inmediatamente tras cada `programa.AsignarFondoDonante(...)` dentro del bucle, antes de `GuardarCambiosAsync`), garantizando que cada evento tenga `aggregateVersion` estrictamente creciente (`v`, `v+1`, ..., `v+n-1`) y snapshot incremental exacto.

### 5. Mapeo determinista de `tipoCierre` según `DEC-03`
Regla `DEC-03`: nunca clasificar un cierre de oferta (`LIBERACION_RESERVA` / `EXPIRACION_RESERVA`) como `REVOCACION_DEFINITIVA`.
- En **`REVOCACION`** (`RegistrarMovimientoPresupuestoInterno` con `REVOCACION`): `tipoCierre = "REVOCACION_DEFINITIVA"`.
- En **`EXPIRACION_RESERVA`** (`ExpirarReservasPendientes`): `tipoCierre = "OFERTA_EXPIRADA"`.
- En **`LIBERACION_RESERVA`** (`LiberarReservaInterna` y `LiberarReservaPresupuesto`): función pura `ResolverTipoCierreLiberacion(string? motivo)` que normaliza `motivo` (mayúsculas sin acentos):
  - Si contiene `RECHAZ` → `"OFERTA_RECHAZADA"`.
  - Si contiene `EXPIR` o `TTL` o `VENC` → `"OFERTA_EXPIRADA"`.
  - Si contiene `ANUL` o cualquier otro motivo / motivo vacío / por defecto → `"OFERTA_ANULADA"` (respaldo seguro conforme a `DEC-03` cuando `MS-BEC` invoca `/liberar` sin body).
- En el resto de `tipoOperacion` (`ASIGNACION_PRESUPUESTO`, `REAJUSTE_DONANTE`, `RESERVA_OFERTA`, `RESERVA_RENOVACION`, `ACTIVACION_RESERVA`, `DESEMBOLSO_CONFIRMADO`, `SUSPENSION`, `REANUDACION`, `CONCLUSION_BECA`, `CIERRE_PERIODO`): `tipoCierre = null`.

### 6. Catálogo completo de `tipoOperacion` y handlers cubiertos
| `tipoOperacion` | Handler(s) en `MS-PRG` | `becaId` | `reservaId` | `movimientoId` | `tipoCierre` |
| :--- | :--- | :---: | :---: | :---: | :---: |
| `ASIGNACION_PRESUPUESTO` | `AsignarPresupuestoDonantesCommandHandler` | `null` | `null` | `movimiento.Id` | `null` |
| `REAJUSTE_DONANTE` | `ReajustarPresupuestoDonanteCommandHandler` | `null` | `null` | `movimiento.Id` | `null` |
| `RESERVA_OFERTA` | `ReservarPresupuestoInternoCommandHandler` (`OfertaBeca`), `ReservarPresupuestoProgramaCommandHandler` | `null` | `reserva.Id` | `movimiento.Id` | `null` |
| `RESERVA_RENOVACION` | `ReservarPresupuestoInternoCommandHandler` (`Renovacion`) | `null` | `reserva.Id` | `movimiento.Id` | `null` |
| `ACTIVACION_RESERVA` | `ActivarReservaInternaCommandHandler`, `ConfirmarReservaPresupuestoCommandHandler` | `null` | `reserva.Id` | `movimiento.Id` | `null` |
| `LIBERACION_RESERVA` | `LiberarReservaInternaCommandHandler`, `LiberarReservaPresupuestoCommandHandler` | `null` | `reserva.Id` | `movimiento.Id` | `OFERTA_RECHAZADA` \| `OFERTA_EXPIRADA` \| `OFERTA_ANULADA` |
| `EXPIRACION_RESERVA` | `ExpirarReservasPendientesCommandHandler` | `null` | `reserva.Id` | `movimiento.Id` | `OFERTA_EXPIRADA` |
| `DESEMBOLSO_CONFIRMADO` | `RegistrarMovimientoPresupuestoInternoCommandHandler` | `command.BecaId` | `null` | `movimiento.Id` | `null` |
| `SUSPENSION` | `RegistrarMovimientoPresupuestoInternoCommandHandler` | `command.BecaId` | `null` | `movimiento.Id` | `null` |
| `REANUDACION` | `RegistrarMovimientoPresupuestoInternoCommandHandler` | `command.BecaId` | `null` | `movimiento.Id` | `null` |
| `REVOCACION` | `RegistrarMovimientoPresupuestoInternoCommandHandler` | `command.BecaId` | `null` | `movimiento.Id` | `REVOCACION_DEFINITIVA` |
| `CONCLUSION_BECA` | `LiberarCupoOcupadoInternoCommandHandler` | `command.BecaId` | `null` | `movimiento.Id` | `null` |
| `CIERRE_PERIODO` | `CerrarPeriodoProgramaCommandHandler` | `null` | `null` | `movimiento.Id` | `null` |

*(Nota: `ConfirmarReservaInterna` no altera ninguna bolsa ni cupo —solo cambia estado `PENDIENTE → CONFIRMADA`—, por lo que no emite `MovimientoFinancieroPrograma`.)*

## Risks / Trade-offs

- **[Riesgo] Conteos de `ofertasPendientes` / `reservasRenovacion` desactualizados si el agregado `ProgramaBeca` se carga sin `Include(ReservasPresupuestarias)`** → **Mitigación:** Verificar que `ProgramaBecaRepository.ObtenerPorIdAsync` ya incluye `_reservasPresupuestarias` (o cargar los conteos vía consulta en el repositorio cuando no estén cargados, como en `ExpirarReservaPendienteAtomicaAsync`).
- **[Riesgo] `MS-BEC` envía `/liberar` sin cuerpo JSON en ofertas rechazadas/anuladas** → **Mitigación:** El mapeador `ResolverTipoCierreLiberacion` usa `"OFERTA_ANULADA"` como respaldo determinista conforme a `DEC-03` y respeta el motivo explícito cuando se informa (`OFERTA_RECHAZADA` / `OFERTA_EXPIRADA` / `OFERTA_ANULADA`).
- **[Riesgo] Pruebas unitarias/integración existentes que construyen handlers manualmente (como `ReajustarPresupuestoDonanteCommandHandler`, `RegistrarMovimientoPresupuestoInternoCommandHandler`, `LiberarCupoOcupadoInternoCommandHandler`) requieren el nuevo `IIntegrationEventPublisher`** → **Mitigación:** Revisar todas las fábricas y tests de `MS-PRG` y registrar/inyectar el sustituto correspondiente en las pruebas afectadas.
- **[Riesgo] Datos previos en BD con reservas `RENOVACION` ya existentes en `presupuesto_reservado`** → **Mitigación:** La migración EF Core incluye un `SQL` idempotente post-`AddColumn` que reclasifica cualquier reserva `RENOVACION` en estado `RESERVADA`/`CONFIRMADA` desde `presupuesto_reservado` hacia `reservas_renovacion_en_curso` antes de aplicar el nuevo `CHECK` constraint.

## Migration Plan

1. Aplicar migración aditiva `AgregarReservasRenovacionEnCurso` en esquema `programas`:
   - `ALTER TABLE programas.programas_beca ADD COLUMN reservas_renovacion_en_curso numeric(18,2) NOT NULL DEFAULT 0.00;`
   - Reclasificación SQL segura de reservas `RENOVACION` abiertas (`RESERVADA`/`CONFIRMADA`) si existieran en BD.
   - Reemplazar `ck_programa_beca_presupuesto_dentro_de_limite` agregando `+ reservas_renovacion_en_curso` y crear `ck_programa_beca_reservas_renovacion_no_negativo`.
2. **Rollback:** `Down()` consolida `presupuesto_reservado = presupuesto_reservado + reservas_renovacion_en_curso`, restaura el `CHECK` constraint anterior y elimina `reservas_renovacion_en_curso`.
