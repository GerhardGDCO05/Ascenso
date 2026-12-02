# Bitácora de ejecución: `rf7-3-int2-mspos` (HU 7.3 — Duplicación y plantillas de rúbricas para futuros ciclos)

- **Fecha:** 2026-11-29
- **Cambio OpenSpec:** `rf7-3-int2-mspos` (cierra **RF-07** al 100% en `MS-POS`)
- **Microservicio:** `Apps/services/ms-postulaciones` (`Ascenso.Postulaciones.sln`)
- **Tareas completadas:** `8/8`

---

## 1. Evidencia real de verificaciones

1. **Restore con lockfile (`--locked-mode`):**
   - Comando: `dotnet restore Apps/services/ms-postulaciones/Ascenso.Postulaciones.sln --locked-mode`
   - Resultado: código de salida `0`; proyectos restaurados sin modificar `packages.lock.json`.
2. **Compilación Release:**
   - Comando: `dotnet build Apps/services/ms-postulaciones/Ascenso.Postulaciones.sln --configuration Release --no-restore`
   - Resultado: código de salida `0`, `0 Advertencia(s)`, `0 Errores`.
3. **Suite completa de pruebas (incluye Testcontainers PostgreSQL real y `ArchitectureTests` intacto):**
   - Comando: `dotnet test Apps/services/ms-postulaciones/Ascenso.Postulaciones.sln --no-restore`
   - Resultado: **1,769 pruebas superadas, 0 fallidas, 0 omitidas**:
     - `Ascenso.Postulaciones.Domain.Tests`: `700` superadas, `0` fallidas, `0` omitidas
     - `Ascenso.Postulaciones.Application.Tests`: `545` superadas, `0` fallidas, `0` omitidas
     - `Ascenso.Postulaciones.ArchitectureTests`: `11` superadas, `0` fallidas, `0` omitidas
     - `Ascenso.Postulaciones.IntegrationTests`: `513` superadas, `0` fallidas, `0` omitidas (incluye `RubricaPostgreSqlTests` contra PostgreSQL real: persistencia de `rubrica_origen_clonada_id`, `CHECK ck_rubricas_origen_clonada_distinta`, `FK Restrict fk_rubricas_rubrica_origen_clonada` y concurrencia real con `Task.WhenAll`).
4. **Formato estricto sobre archivos modificados (`--include`):**
   - Comando: `dotnet format Apps/services/ms-postulaciones/Ascenso.Postulaciones.sln --verify-no-changes --no-restore --include <archivos-modificados>`
   - Resultado: código de salida `0`.

---

## 2. Auditoría `ascenso-code-review` y ajustes aplicados

- **Especificación (Eje 2):** `0` hallazgos — cumplimiento íntegro de `rf7-3-int2-mspos` (precedencia `422 RUBRICA_ORIGEN_NO_CLONABLE` sobre `409 RUBRICA_DUPLICADA`, contrato `400 VALIDACION_FALLIDA` sin cortocircuito genérico de `[ApiController]`, `CHECK` seguro ante `NULL`, FK `Restrict`, índice y `Down()`).
- **Estándares (Eje 1) — 3 ajustes quirúrgicos aplicados y revalidados:**
  1. Eliminado el test de comparación de script SQL generado en `MigracionRubricasEvaluacionTests.cs` (cobertura preservada contra PostgreSQL real en `RubricaPostgreSqlTests.cs`).
  2. Reemplazado `DateTimeOffset.UtcNow` por fechas fijas deterministas en los tests nuevos de `RubricasControllerTests.cs` y `RubricaPostgreSqlTests.cs`.
  3. Eliminada la variable local duplicada `programaDestinoId` en `ClonarRubricaCommandHandler.cs`, reutilizando `rubricaClonada.ProgramaBecaId`.
