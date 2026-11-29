# Proposal

## Why

La Fundación opera convocatorias periódicas por programa y necesita reutilizar instrumentos de evaluación ya consolidados sin reconstruir desde cero cada criterio, descripción, peso y rango de puntaje. La HU 7.3 (RF-07) incorpora la clonación de una `RubricaEvaluacion` `PUBLICADA` o `BLOQUEADA` hacia una nueva convocatoria (del mismo programa o de otro programa destino), naciendo como borrador editable e independiente con trazabilidad hacia la rúbrica origen (`rubricaOrigenClonadaId`) y cerrando el ciclo completo de RF-07 en `MS-POS`.

## What Changes

**Alcance: SOLO la HU 7.3 (RF-07).** Las HUs 7.1 y 7.2 ya están implementadas y archivadas (`2026-11-21-rf7-1-int2-mspos` y `2026-11-22-rf7-2-int2-mspos`). Con esta HU se completa `RF-07`.

- **Trazabilidad de origen en `RubricaEvaluacion`:** nueva propiedad opcional `RubricaOrigenClonadaId` (`Guid?`, `private set`), mapeada en PostgreSQL como `rubrica_origen_clonada_id` (`uuid`, anulable) con FK auto-referenciada `fk_rubricas_rubrica_origen_clonada` (`DeleteBehavior.Restrict`), índice y restricción `CHECK` (`rubrica_origen_clonada_id IS NULL OR rubrica_origen_clonada_id <> id`).
- **Operación de dominio `Clonar(...)` en `RubricaEvaluacion`:**
  - Solo permite clonar una rúbrica origen en estado `PUBLICADA` o `BLOQUEADA`. Si la rúbrica origen está en `BORRADOR`, lanza la nueva excepción de dominio `RubricaOrigenNoClonableException` (`422 Unprocessable Entity`, `codigo = RUBRICA_ORIGEN_NO_CLONABLE`).
  - La rúbrica clonada nace en estado `BORRADOR` con `FechaPublicacion = null`, `MotivoBloqueo = null`, `FechaBloqueo = null`, `RubricaOrigenClonadaId = origen.Id` y una copia independiente de todos los `CriterioEvaluacion` (nuevos UUIDv7, mismo `nombre`, `descripcion`, `pesoPorcentual`, `puntajeMinimo`, `puntajeMaximo` y `orden`).
  - La rúbrica original y sus criterios permanecen completamente intactos.
  - Al editar o publicar la rúbrica clonada aplican íntegramente las reglas existentes de `RN-POS-05` (suma de pesos exactamente `100.00%` al publicar).
- **Programa destino, convocatoria destino y nombre opcional:**
  - `convocatoriaDestinoId` obligatorio (`Guid` no vacío).
  - `programaBecaDestinoId` opcional (`Guid?`): si se omite o es `null`, hereda `rubricaOrigen.ProgramaBecaId`; si se envía, no puede ser `Guid.Empty` (`400 VALIDACION_FALLIDA`).
  - `nombre` opcional (`string?`): si se omite o es `null`, hereda `rubricaOrigen.Nombre`; si se envía, se aplica `Trim()` y se rechaza cadena vacía/solo espacios o longitud `> 200` con `400 VALIDACION_FALLIDA`.
  - Validación de unicidad local por `(programaDestinoId, convocatoriaDestinoId)` → `409 RUBRICA_DUPLICADA` (cubre también intentar clonar sobre la misma pareja programa/convocatoria de origen), sin llamadas HTTP a `MS-PRG` (consistente con `CrearRubrica`).
- **Caso de uso `ClonarRubricaCommand` + `ClonarRubricaCommandHandler` + `ClonarRubricaCommandValidator`** (CQRS-Lite sin MediatR).
- **DTO aditivo:** `RubricaDto` agrega `Guid? RubricaOrigenClonadaId = null` al final del record (retrocompatible).
- **Endpoint REST v1:** `POST /api/v1/rubricas/{rubricaOrigenId:guid}/clonar` → `201 Created` (`Location` apuntando a `GET /api/v1/rubricas/{id}`), protegido por la política `CoordinadorPrograma` (`COORDINADOR_PROGRAMA`; `403 PERMISO_DENEGADO` para `ADMIN_FINANCIERO`, `MIEMBRO_COMITE` u otros roles según `RN-PLT-02`).
- **Migración EF Core nueva y separada** (sin modificar migraciones previas aplicadas en `develop`).

**Fuera de alcance:**

- Campos `evaluadoresMinimosRequeridos` y `umbralDiscrepanciaPuntos` en `RubricaEvaluacion` (YAGNI; hoy se resuelven desde `ConsolidacionOptions`).
- Validación HTTP síncrona de `programaBecaDestinoId` o `convocatoriaDestinoId` contra `MS-PRG`.
- Listados paginados de plantillas/rúbricas, frontend, Hangfire, Outbox, MediatR, eventos de integración y otros microservicios.

## Capabilities

### New Capabilities

<!-- Ninguna: el comportamiento pertenece a la capacidad existente `ms-pos/rubricas`. -->

### Modified Capabilities

- `ms-pos/rubricas`: se agrega el requisito de clonación de rúbricas publicadas o bloqueadas como plantilla hacia una nueva convocatoria (del mismo u otro programa) con trazabilidad de origen, independencia del borrador clonado y coherencia persistida; se amplían los requisitos existentes de consulta (exposición de `rubricaOrigenClonadaId`) y autorización (inclusión de la operación de clonación bajo `CoordinadorPrograma`).

## Impact

- **Especificaciones OpenSpec:** delta en `openspec/changes/rf7-3-int2-mspos/specs/ms-pos/rubricas/spec.md` (`ADDED` y `MODIFIED`); al archivar se sincroniza con `openspec/specs/ms-pos/rubricas/spec.md`.
- **Dominio (`Ascenso.Postulaciones.Domain`):** nueva propiedad `RubricaOrigenClonadaId` y método `Clonar(...)` en `RubricaEvaluacion`, nueva excepción `RubricaOrigenNoClonableException` (`ExcepcionReglaNegocio`, `422`, `RUBRICA_ORIGEN_NO_CLONABLE`).
- **Aplicación (`Ascenso.Postulaciones.Application`):** `Rubricas/Comandos/ClonarRubrica/{ClonarRubricaCommand,ClonarRubricaCommandHandler,ClonarRubricaCommandValidator}`, campo aditivo `RubricaOrigenClonadaId` en `RubricaDto` y `RubricaMapeador`, registro en `DependencyInjection`.
- **Infraestructura (`Ascenso.Postulaciones.Infrastructure`):** columna `rubrica_origen_clonada_id`, FK auto-referenciada sin cascada (`DeleteBehavior.Restrict`), índice y `CHECK` en `RubricaEvaluacionConfiguracion`; migración EF Core nueva en tarea separada.
- **API (`Ascenso.Postulaciones.Api`):** acción `Clonar` en `RubricasController` (`POST /api/v1/rubricas/{rubricaOrigenId:guid}/clonar`, política `CoordinadorPrograma`, `201 Created`).
- **Pruebas:** arquitectura en 3 capas (`Test -> TestingApi -> ObjectMother`) en `Domain.Tests` y `Application.Tests`; pruebas de modelo EF, endpoints, autorización RBAC y PostgreSQL real con Testcontainers en `IntegrationTests`; `ArchitectureTests` intacto y en verde.
- **Roadmaps:** al completar la implementación, marcar `HU 7.3` y cerrar `[x] RF-07` en `openspec/roadmaps/por_integrante.md` y `openspec/roadmaps/por_microservicio.md`.
