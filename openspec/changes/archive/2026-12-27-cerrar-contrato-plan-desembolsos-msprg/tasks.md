# Tasks

## 1. Ampliación de pruebas API de `plan-desembolsos`

- [x] 1.1 Ampliar `Apps/services/ms-prg/tests/Ascenso.Programas.IntegrationTests/Api/ContratosInternosApiIntegrationTests.cs` para cubrir explícitamente sobre `GET /internal/v1/programas/{programaBecaId:guid}/periodos/{periodoAcademicoId:guid}/plan-desembolsos`: `200 OK` con `MENSUAL` + `BECARIO`, `400 SOLICITUD_INVALIDA` con `programaBecaId` o `periodoAcademicoId` igual a `Guid.Empty`, `404 PROGRAMA_BECA_NO_ENCONTRADO` y `404 PLAN_DESEMBOLSOS_NO_ENCONTRADO` para un plan persistido con `activo = false`; verificar que la prueba pasa en `Release`.

## 2. Pruebas reales en PostgreSQL 16 (`Testcontainers`) para Tarea 2.4 y respaldo Tarea 2.5

- [x] 2.1 Crear `Apps/services/ms-prg/tests/Ascenso.Programas.IntegrationTests/Persistencia/PlanDesembolsosPostgreSqlTests.cs` (PostgreSQL 16 `Testcontainers` + `RelojFijo`) verificando: (1) creación y lectura real `MENSUAL`/`BECARIO` con cuotas ordenadas `1..3`, (2) actualización in-place a `SEMESTRAL`/`INSTITUCION` con 2 cuotas sin colisión del índice único de cuotas, y (3) `404 PLAN_DESEMBOLSOS_NO_ENCONTRADO` (plan inactivo y período sin plan) y `404 PROGRAMA_BECA_NO_ENCONTRADO` (programa inexistente); verificar ejecución en verde contra Docker/PostgreSQL real.
- [x] 2.2 Agregar en `Apps/services/ms-prg/tests/Ascenso.Programas.IntegrationTests/Persistencia/IdempotenciaMovimientosPostgreSqlTests.cs` una prueba determinista de concurrencia real `DESEMBOLSO_CONFIRMADO` vs `REVOCACION` sobre el mismo programa y beca (dos claves distintas sincronizadas tras la lectura de `ProgramaBeca`) confirmando que una transacción confirma, la otra falla con `409 CONFLICTO_CONCURRENCIA`, los saldos y cupos quedan íntegros y la transacción rechazada deja `0` filas en `programas.idempotencia_operaciones`; verificar ejecución en verde contra Docker/PostgreSQL real.

## 3. Documentación oficial y evidencia formal (`docs/contratos/`)

- [x] 3.1 Crear `docs/contratos/ms-prg/plan-desembolsos.md` documentando la ruta oficial `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoAcademicoId}/plan-desembolsos`, PBAC `programas:leer`, audiencia `ascenso-api`, DTO `PlanDesembolsoInternoDto`, catálogos cerrados (`MENSUAL`/`SEMESTRAL`, `BECARIO`/`INSTITUCION`), invariantes de consistencia en escritura/lectura, tabla de errores (`400`/`401`/`403`/`404`) y sección de Handoff para `MS-BEC` aclarando la dependencia externa `Clientes:Plataforma:PeriodoPorIdContratoConfirmado` con `MS-PLT`.
- [x] 3.2 Actualizar `docs/contratos/ms-prg/evidencia-integracion.md` agregando la sección formal de cierre de la **Tarea 2.4** (con conteo real de pruebas en `Release`, commit/rama, fecha, responsable y evidencia PostgreSQL) y la nota de verificación de concurrencia y entorno S2S para **Tarea 2.5** (incluyendo la observación de `ValidIssuer` para tokens de navegador vs. S2S en Docker), y actualizar únicamente la nota de estado del lado `MS-PRG` en `docs/contratos/ms-bec/acuerdos-pendientes.md` enlazando `docs/contratos/ms-prg/plan-desembolsos.md`.

## 4. Verificación CI, límites de alcance y handoff conjunto

- [x] 4.1 Verificar con `git status -sb` y `git diff --name-only` que existen `0` cambios en código productivo C# de `MS-PRG`, `0` migraciones EF Core y `0` cambios en `Apps/services/ms-becas/`, `ms-pos`, `ms-plt`, `frontend/` o `compose.yaml`; normalizar LF en archivos `.cs` tocados y ejecutar `dotnet format --verify-no-changes --no-restore --include <archivos .cs tocados>`, `dotnet build -c Release --no-restore -warnaserror` y `dotnet test -c Release --no-build` con `0` fallos.
- [x] 4.2 Entregar al cierre del `apply` un mensaje único y corto de handoff para Gerhard resumiendo el cierre conjunto de **Tarea 2.1**, **Tarea 2.4** y la disponibilidad de `MS-PRG` para **Tarea 2.5** sobre `feature/rf19-movimientos-presupuesto-ms-beca`.

## Workflow follow-up

- Archivar el cambio OpenSpec (`openspec-archive-change`), proponer mensaje de commit al usuario y pushear ambos commits juntos en `feature/rf19-movimientos-presupuesto-ms-beca` tras aprobación.
