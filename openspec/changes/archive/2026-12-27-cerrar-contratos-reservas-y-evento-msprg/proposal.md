# Proposal

## Why

Aunque `MS-PRG` ya expone los 4 endpoints internos del ciclo de reservas (`/reservas`, `/confirmar`, `/activar`, `/liberar`) y publica `PresupuestoProgramaConfirmado`, el cierre formal de la **Tarea 1.3** (ciclo de reservas `MS-PRG` ↔ `MS-BEC`) y la **Tarea 1.6** (contrato oficial de `PresupuestoProgramaConfirmado`) requiere subsanar brechas puntuales detectadas en la auditoría sobre `develop`: `Keycloak:Audience` sin fijar a `ascenso-api` en `appsettings.json`, ausencia de propagación de `X-Correlation-Id` en los 4 endpoints de reservas, 3 campos faltantes y exchange por defecto de CLR en `PresupuestoProgramaConfirmado`, falta de pruebas de integración contra PostgreSQL real para `IdempotenciaOperacionStore` y MassTransit Outbox, y ausencia de documentación contractual oficial (Markdown + AsyncAPI 3.0 + ficha de evidencia) en `docs/contratos/ms-prg/`. Resolver ambos cierres en un único cambio garantiza coherencia contractual sin romper la compatibilidad 1:1 ya validada con `ProgramasClient.cs` de `MS-BEC`.

## What Changes

1. **Seguridad (`Keycloak:Audience`) y trazabilidad (`X-Correlation-Id`) en `MS-PRG`:**
   - Configurar `"Audience": "ascenso-api"` en `Apps/services/ms-prg/Ascenso.Programas.Api/appsettings.json` (sin modificar `compose.yaml`) y agregar prueba de integración que verifique el rechazo `401 Unauthorized` ante un JWT sin audiencia `ascenso-api`.
   - Aceptar `[FromHeader(Name = "X-Correlation-Id")]` en los 4 endpoints internos de reservas (`POST /internal/v1/programas/{programaBecaId}/reservas`, `/confirmar`, `/activar`, `/liberar`) y propagar el `Guid` parseado (con fallback a `UuidV7` cuando falte o sea inválido) hacia los 4 comandos, movimientos presupuestarios (`MovimientoPresupuestario`) y eventos de integración (`PresupuestoProgramaReservado`, `PresupuestoProgramaConfirmado`, `ReservaPresupuestoLiberada`).
   - Preservar intactos los estados serializados (`PENDIENTE`, `CONFIRMADA`, `ACTIVADA`, `LIBERADA`), la respuesta `201`/`200` de `ReservaPresupuestoInternaDto` y el payload actual de `POST /reservas` (manteniendo `422 CONVENIO_VENCIDO` exclusivamente en `GET /condiciones`).

2. **Contrato completo y topología explícita de `PresupuestoProgramaConfirmado`:**
   - Extender de forma aditiva `PresupuestoProgramaConfirmadoDominioEvent` y `PresupuestoProgramaConfirmado` con `PresupuestoDisponibleResultante` (`decimal`), `EstadoReserva` (`string`, `"ACTIVADA"` en `ActivarReservaInterna`) y `Version` (`int`, valor `1`), preservando compatibilidad en el flujo legacy `ConfirmarReservaPresupuestoCommandHandler` (`EstadoReserva = "CONFIRMADA"`).
   - Fijar explícitamente `SetEntityName("Ascenso.Programas:PresupuestoProgramaConfirmado")` en `Apps/services/ms-prg/Ascenso.Programas.Infrastructure/DependencyInjection.cs` tanto para `RabbitMq` como para `InMemory`, y verificarlo en `ConfiguracionMensajeriaIntegrationTests.cs`.

3. **Pruebas de integración reales en PostgreSQL (Testcontainers):**
   - Suite de integración real de `IdempotenciaOperacionStore` sobre PostgreSQL cubriendo: replay idéntico simulando ACK perdido tras persistir (`200 OK` sin duplicar cupos/saldo), misma `Idempotency-Key` con payload distinto (`409 IDEMPOTENCY_KEY_CONFLICTO`), fallo previo a persistir (`409 SIN_CUPO_O_PRESUPUESTO` sin dejar fila en `programas.idempotencia_operaciones`), reserva expirada con misma `Idempotency-Key` vs. clave nueva, y colisión concurrente sobre `ux_idempotencia_operaciones_clave_operacion`.
   - Suite de integración real del Outbox de MassTransit sobre PostgreSQL para `PresupuestoProgramaConfirmado`: activación exitosa persistiendo exactamente `1` fila en `programas.outbox_message` con los campos completos (`PresupuestoEjecutadoResultante`, `ComprometidoBecasActivasResultante`, `PresupuestoDisponibleResultante`, `EstadoReserva`, `Version`, `CorrelationId`), rollback limpio ante fallo (`0` filas en Outbox), y replay idempotente / clave nueva sobre reserva ya activada (`409`) sin duplicar mensajes en Outbox.

4. **Documentación contractual oficial y evidencia formal (`docs/contratos/`):**
   - Crear `docs/contratos/ms-prg/reservas-internas.md` (las 4 rutas, esquemas OpenAPI 3.1, estados `PENDIENTE`/`CONFIRMADA`/`ACTIVADA`/`LIBERADA`, matriz de transiciones, códigos de error aclarando `422 CONVENIO_VENCIDO` en `GET /condiciones`, audiencia/scopes, alcance `(clave_idempotencia, operacion)` y política de retención de `Idempotency-Key`, recuperación de ACK perdido y ejemplos reales).
   - Crear `docs/contratos/ms-prg/eventos.md` y `docs/contratos/ms-prg/asyncapi.json` (AsyncAPI 3.0) con el contrato oficial v1 de `PresupuestoProgramaConfirmado` (y demás eventos de `MS-PRG`), exchange `Ascenso.Programas:PresupuestoProgramaConfirmado` (`fanout`, routing key `""`), *at-least-once*, deduplicación por `eventId`, momento exacto de publicación y la decisión formal sustentada en DDD V7 de que `MS-BEC` usa `/activar` síncrono y **no** consume `PresupuestoProgramaConfirmado`.
   - Crear `docs/contratos/ms-prg/evidencia-integracion.md` con la ficha formal de cierre de `MS-PRG` para **Tarea 1.3** y **Tarea 1.6** (incluyendo la matriz de los 6 escenarios de 1.6 y decisión explícita sobre consumo en `MS-BEC`), y actualizar referencias cruzadas en `docs/contratos/ms-bec/evidencia-rf.md`, `docs/contratos/ms-bec/identidad-integraciones.md` y `docs/contratos/ms-bec/acuerdos-pendientes.md`.

## Capabilities

### New Capabilities

<!-- Sin nuevas capacidades: todos los requisitos amplían las capacidades existentes de presupuesto y mensajería de MS-PRG. -->

### Modified Capabilities

- `ms-prg/presupuesto`: Propagación obligatoria opcional de `X-Correlation-Id` en los 4 endpoints internos de reservas, validación de audiencia JWT `ascenso-api`, contrato aditivo v1 de `PresupuestoProgramaConfirmado` (`PresupuestoDisponibleResultante`, `EstadoReserva`, `Version`), cobertura real PostgreSQL de `IdempotenciaOperacionStore` y Outbox, y formalización documental de Tarea 1.3 y Tarea 1.6.
- `ms-prg/mensajeria`: Topología explícita `Ascenso.Programas:PresupuestoProgramaConfirmado` en MassTransit (RabbitMQ e InMemory) y contrato AsyncAPI 3.0 con semántica *at-least-once* y deduplicación por `eventId`.

## Impact

- **Código afectado en `MS-PRG` (arquitectura hexagonal preservada):**
  - `Ascenso.Programas.Domain`: `PresupuestoProgramaConfirmadoDominioEvent`, `ProgramaBeca` (parámetro `correlacionId` en `ReservarPresupuesto` / `ReservarPresupuestoInterno` y emisión de campos aditivos del evento), sin setters públicos ni migraciones EF Core.
  - `Ascenso.Programas.Application`: los 4 comandos/handlers de reservas internas (`ReservarPresupuestoInterno`, `ConfirmarReservaInterna`, `ActivarReservaInterna`, `LiberarReservaInterna`), `ConfirmarReservaPresupuestoCommandHandler` (compatibilidad legacy) y `PresupuestoProgramaConfirmado`.
  - `Ascenso.Programas.Infrastructure`: `ProgramaBecaRepository.ReservarPresupuestoInternoAtomicoAsync` (propagar `correlacionId` opcional al movimiento) y `DependencyInjection.cs` (`SetEntityName("Ascenso.Programas:PresupuestoProgramaConfirmado")`).
  - `Ascenso.Programas.Api`: `ProgramasInternosController.cs` (`[FromHeader(Name = "X-Correlation-Id")]` en los 4 endpoints de reservas) y `appsettings.json` (`Keycloak:Audience = "ascenso-api"`).
- **Pruebas:** nuevas pruebas unitarias/aplicación y de integración PostgreSQL (Testcontainers) en `Ascenso.Programas.Domain.Tests`, `Ascenso.Programas.Application.Tests` y `Ascenso.Programas.IntegrationTests`.
- **Documentación:** `docs/contratos/ms-prg/` (nuevos `reservas-internas.md`, `eventos.md`, `asyncapi.json`, `evidencia-integracion.md`) y referencias cruzadas en `docs/contratos/ms-bec/`.
- **Límites explícitos (sin cambios):** cero migraciones EF Core; no se modifican `Apps/services/ms-becas/`, `ms-pos`, `ms-plt`, `frontend/` ni `compose.yaml`.
