# Design

## Context

`MS-PRG` ya implementa el contrato completo de `GET /internal/v1/programas/{programaBecaId:guid}/periodos/{periodoAcademicoId:guid}/plan-desembolsos` (`ProgramasInternosController`, `ObtenerPlanDesembolsosInternoQueryHandler`, `PlanDesembolsoPrograma`, `FrecuenciaDesembolso`, `DestinatarioPago` y `PlanDesembolsoProgramaConfiguracion`), alineado 1:1 con `PlanDesembolsoProgramaClient` de `MS-BEC`. Asimismo, `ProgramaBeca` ya cuenta con control de concurrencia optimista (`Version` con `.IsConcurrencyToken()`) traducido a `409 CONFLICTO_CONCURRENCIA` en `ProgramasDbContext.GuardarCambiosAsync`.

Este cambio no modifica código productivo ni migraciones EF Core: agrega la cobertura de pruebas faltante (API + PostgreSQL 16 real con `Testcontainers`) y publica el contrato y la evidencia formal para cerrar la **Tarea 2.4** y respaldar la **Tarea 2.5**.

## Goals / Non-Goals

**Goals:**
- Completar en `ContratosInternosApiIntegrationTests` los casos borde faltantes de `GET /plan-desembolsos` (`400 SOLICITUD_INVALIDA`, `404 PROGRAMA_BECA_NO_ENCONTRADO`, `200 OK` con `MENSUAL`/`BECARIO` y `404 PLAN_DESEMBOLSOS_NO_ENCONTRADO` para plan inactivo).
- Crear `PlanDesembolsosPostgreSqlTests.cs` (PostgreSQL 16 `Testcontainers`) validando escritura/actualización in-place de cuotas sin colisión de índice único y lectura real vía `ProgramaInternoReader` + `ObtenerPlanDesembolsosInternoQueryHandler`.
- Agregar en `IdempotenciaMovimientosPostgreSqlTests.cs` la prueba determinista de concurrencia `DESEMBOLSO_CONFIRMADO` vs `REVOCACION` sobre el mismo programa/beca confirmando `409 CONFLICTO_CONCURRENCIA`, integridad de saldos y cero contaminación en `programas.idempotencia_operaciones`.
- Publicar `docs/contratos/ms-prg/plan-desembolsos.md`, actualizar `docs/contratos/ms-prg/evidencia-integracion.md` (sección Tarea 2.4 + nota Tarea 2.5) y actualizar la nota de estado `MS-PRG` en `docs/contratos/ms-bec/acuerdos-pendientes.md`.

**Non-Goals:**
- Cero cambios en código productivo C# de `MS-PRG` (`Domain`, `Application`, `Infrastructure`, `Api`).
- Cero migraciones EF Core.
- No tocar `Apps/services/ms-becas/`, `ms-pos`, `ms-plt`, `frontend/` ni `compose.yaml`.

## Decisions

### 1. Prueba determinista de concurrencia `DESEMBOLSO_CONFIRMADO` vs `REVOCACION` en PostgreSQL real
- Para evitar carreras no deterministas en CI, la prueba en `IdempotenciaMovimientosPostgreSqlTests` simulará dos transacciones concurrentes reales sobre PostgreSQL 16 usando dos `ProgramasDbContext` independientes que leen el mismo `ProgramaBeca` (misma `Version`) antes de que el primero confirme su `SaveChangesAsync`:
  - El contexto A ejecuta `RegistrarMovimientoPresupuestoInternoCommandHandler` con `DESEMBOLSO_CONFIRMADO` (`claveA`) y confirma en PostgreSQL (`Version` sube en `+1`).
  - El contexto B ya había cargado el `ProgramaBeca` en su propia transacción/unidad de trabajo (o mediante un repositorio con barrera sincronizada `TaskCompletionSource` justo después de `ObtenerPorIdAsync` en ambos hilos) e intenta ejecutar `REVOCACION` (`claveB`) → al hacer `GuardarCambiosAsync`, PostgreSQL devuelve 0 filas afectadas para la `version` esperada, EF Core lanza `DbUpdateConcurrencyException`, `ProgramasDbContext` la traduce a `ExcepcionConflictoConcurrencia` (`409 CONFLICTO_CONCURRENCIA`), `IdempotenciaOperacionStore` revierte la transacción y deja `0` filas para `claveB` en `programas.idempotencia_operaciones`.
- Usar un decorador de `IProgramaBecaRepository` con `TaskCompletionSource` alrededor de `ProgramaBecaRepository` real permite ejecutar ambos `RegistrarMovimientoPresupuestoInternoCommandHandler` de punta a punta contra PostgreSQL 16 de forma 100% determinista sin sleeps.

### 2. Pruebas de `PlanDesembolsosPostgreSqlTests`
- Reutilizar el patrón de `IdempotenciaMovimientosPostgreSqlTests` (`PostgreSqlBuilder("postgres:16-alpine")`, `MigrateAsync()`, `RelojFijo`) ejercitando:
  - `ConfigurarPlanDesembolsosCommandHandler` (creación `MENSUAL`/`BECARIO` con 3 cuotas) + `ObtenerPlanDesembolsosInternoQueryHandler` (verificación `200` y orden `1..3`).
  - Actualización in-place vía `ConfigurarPlanDesembolsosCommandHandler` a `SEMESTRAL`/`INSTITUCION` con 2 cuotas (validando que `PlanDesembolsoPrograma.Actualizar` reconcilia sin colisión sobre `ux_cuotas_plan_desembolso_plan_numero` y elimina la cuota 3).
  - Desactivación (`activo = false`) → `404 PLAN_DESEMBOLSOS_NO_ENCONTRADO`, período sin plan → `404 PLAN_DESEMBOLSOS_NO_ENCONTRADO` y programa inexistente → `404 PROGRAMA_BECA_NO_ENCONTRADO`.

### 3. Documentación y handoff para `MS-BEC` / `MS-PLT`
- En `docs/contratos/ms-prg/plan-desembolsos.md`, documentar de forma transparente que `PlanDesembolsoProgramaClient` en `MS-BEC` exige tanto `Clientes:Programas:PlanDesembolsosContratoConfirmado` (cubierto por `MS-PRG`) como `Clientes:Plataforma:PeriodoPorIdContratoConfirmado` (`GET /internal/v1/periodos-academicos/{id}` en `MS-PLT`).
- En `docs/contratos/ms-prg/evidencia-integracion.md`, documentar la nota de `compose.yaml` para Tarea 2.5: S2S `ms-becas → ms-prg` funciona directo (`http://ms-prg:8080`, `iss = http://keycloak:8080/realms/ascenso`, `aud = ascenso-api`), advirtiendo que tokens emitidos al navegador desde `http://localhost:8080/realms/ascenso` requerirían soporte de `Keycloak:Issuer` adicional si se invocara `ms-prg` directamente desde frontend en Docker.

## Risks / Trade-offs

- **Tiempo de ejecución de Testcontainers:** agregar una nueva clase `IAsyncLifetime` con contenedor PostgreSQL 16 suma ~10-15 segundos al run de `IntegrationTests`, pero mantiene aislamiento total de datos respecto a los demás tests de persistencia.
