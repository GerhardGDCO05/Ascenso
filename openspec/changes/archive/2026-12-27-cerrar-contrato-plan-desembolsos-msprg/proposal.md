# Proposal

## Why

En la rama `feature/rf19-movimientos-presupuesto-ms-beca`, el contrato de `GET /internal/v1/programas/{programaBecaId:guid}/periodos/{periodoAcademicoId:guid}/plan-desembolsos` ya está implementado en `MS-PRG` y alineado 1:1 con `PlanDesembolsoProgramaClient` de `MS-BEC`, pero aún faltan las pruebas de persistencia en PostgreSQL real (`Testcontainers`), algunos casos borde en pruebas API (`400`, `404` por programa inexistente, `200` con `MENSUAL`/`BECARIO` y plan inactivo), la documentación oficial (`docs/contratos/ms-prg/plan-desembolsos.md`) y la evidencia formal para cerrar la **Tarea 2.4** del lado `MS-PRG`. Además, conviene añadir la prueba real en PostgreSQL de concurrencia `DESEMBOLSO_CONFIRMADO` vs `REVOCACION` y documentar la disponibilidad S2S de `MS-PRG` para respaldar la **Tarea 2.5** antes de pushear todo junto a Gerhard.

## What Changes

- **Pruebas API en `ContratosInternosApiIntegrationTests`:**
  - Ampliar la cobertura de `GET /internal/v1/programas/{programaBecaId:guid}/periodos/{periodoAcademicoId:guid}/plan-desembolsos` con: `400 SOLICITUD_INVALIDA` (`Guid.Empty`), `404 PROGRAMA_BECA_NO_ENCONTRADO`, `200 OK` con `MENSUAL` + `BECARIO` y `404 PLAN_DESEMBOLSOS_NO_ENCONTRADO` para plan inactivo (`activo: false`).
- **Pruebas en PostgreSQL real (`Testcontainers`):**
  - Crear `PlanDesembolsosPostgreSqlTests.cs` verificando persistencia real vía `ConfigurarPlanDesembolsosCommandHandler` + lectura vía `ProgramaInternoReader` / `ObtenerPlanDesembolsosInternoQueryHandler`: `MENSUAL`/`BECARIO`, `SEMESTRAL`/`INSTITUCION`, actualización in-place de cuotas sin colisión del índice único `(plan_desembolso_programa_id, numero_cuota)`, ordenamiento consecutivo por `numeroCuota`, y `404` ante plan inactivo o inexistente.
  - Agregar en `IdempotenciaMovimientosPostgreSqlTests.cs` una prueba de concurrencia real `DESEMBOLSO_CONFIRMADO` vs `REVOCACION` sobre el mismo programa/beca confirmando `409 CONFLICTO_CONCURRENCIA`, integridad de saldos y cero contaminación en `programas.idempotencia_operaciones` (respaldo Tarea 2.5).
- **Documentación oficial y evidencia formal (`docs/contratos/`):**
  - Crear `docs/contratos/ms-prg/plan-desembolsos.md` con ruta, PBAC (`programas:leer`), audiencia `ascenso-api`, DTO, catálogos (`MENSUAL`/`SEMESTRAL`, `BECARIO`/`INSTITUCION`), invariantes de consistencia en escritura/lectura, tabla de errores (`400`/`401`/`403`/`404`) y handoff para `MS-BEC` (explicitando la dependencia restante `PeriodoPorIdContratoConfirmado` con `MS-PLT`).
  - Actualizar `docs/contratos/ms-prg/evidencia-integracion.md` agregando la sección formal de **Tarea 2.4** y la nota de verificación de concurrencia y entorno S2S para **Tarea 2.5** (incluyendo la observación de `ValidIssuer` para tokens de navegador vs. S2S en Docker).
  - Actualizar únicamente la nota de estado del lado `MS-PRG` en `docs/contratos/ms-bec/acuerdos-pendientes.md` referenciando `docs/contratos/ms-prg/plan-desembolsos.md`.

## Capabilities

### New Capabilities
<!-- Ninguna capacidad raíz nueva -->

### Modified Capabilities
- `ms-prg/programas`: Formalizar la verificación en PostgreSQL real y cobertura completa de casos borde para `GET /internal/v1/programas/{programaBecaId:guid}/periodos/{periodoAcademicoId:guid}/plan-desembolsos` (Tarea 2.4).
- `ms-prg/presupuesto`: Exigir verificación en PostgreSQL real de concurrencia optimista (`409 CONFLICTO_CONCURRENCIA`) entre `DESEMBOLSO_CONFIRMADO` y `REVOCACION` sobre el mismo programa/beca sin corrupción de saldos ni contaminación de idempotencia (respaldo Tarea 2.5).

## Impact

- **Código productivo C#:** **0 cambios** en `Domain`, `Application`, `Infrastructure` ni `Api` de `MS-PRG`.
- **Migraciones EF Core:** **0 migraciones**.
- **Pruebas:** `Apps/services/ms-prg/tests/Ascenso.Programas.IntegrationTests/` (`ContratosInternosApiIntegrationTests.cs`, `PlanDesembolsosPostgreSqlTests.cs`, `IdempotenciaMovimientosPostgreSqlTests.cs`).
- **Documentación:** `docs/contratos/ms-prg/plan-desembolsos.md`, `docs/contratos/ms-prg/evidencia-integracion.md`, `docs/contratos/ms-bec/acuerdos-pendientes.md`.
- **Fuera de alcance estricto:** no se toca ningún archivo en `Apps/services/ms-becas/`, `ms-pos`, `ms-plt`, `frontend/` ni `compose.yaml`.
