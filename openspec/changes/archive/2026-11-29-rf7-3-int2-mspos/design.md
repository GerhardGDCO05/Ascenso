# Design

## Context

Motivación y alcance en `proposal.md`; comportamiento observable en `specs/ms-pos/rubricas/spec.md`.

Estado observado en `Apps/services/ms-postulaciones/` tras las HUs 7.1 y 7.2:

- `RubricaEvaluacion : AggregateRoot` expone `ProgramaBecaId`, `ConvocatoriaId`, `Nombre`, `Estado`, `FechaPublicacion`, `MotivoBloqueo`, `FechaBloqueo`, `Criterios`, `SumaPesos` y `DiferenciaPara100`. No posee `RubricaOrigenClonadaId` ni método de clonación.
- `CriterioEvaluacion.Crear(...)` genera siempre un nuevo `UuidV7.Nuevo()` y valida nombre, descripción, peso, rango y orden.
- `IRubricaRepository` ya provee `ObtenerPorIdAsync` (sin tracking, con `.Include(r => r.Criterios)`), `ExistePorProgramaYConvocatoriaAsync` y `AgregarAsync`. No requiere nuevos métodos en el puerto.
- `TraductorExcepcionesPersistencia` ya traduce violaciones de `ux_rubricas_programa_convocatoria` a `RubricaDuplicadaException` (`409 RUBRICA_DUPLICADA`).
- `RubricasController` (`api/v1/rubricas`) usa `PoliticasAutorizacionRubricas.CoordinadorPrograma` en todas las acciones de escritura y `ManejadorResultadoAutorizacionRubricas` devuelve `403 PERMISO_DENEGADO` para roles no autorizados (`RN-PLT-02`).
- `ManejadorExcepcionesDominio` traduce `DomainException` a `ProblemDetails` con extensión `codigo` y `ValidationException` (FluentValidation) a `ValidationProblemDetails` (`400`) tomando el primer `ErrorCode` no vacío.

## Goals / Non-Goals

**Goals:**

- Modelar la clonación como operación pura del agregado `RubricaEvaluacion` (`Clonar`), garantizando independencia total entre origen y clon.
- Persistir la trazabilidad `rubrica_origen_clonada_id` con FK auto-referenciada sin cascada (`DeleteBehavior.Restrict`), índice y `CHECK` anti auto-referencia en una migración nueva.
- Reutilizar puertos, validaciones de unicidad, traducción de excepciones y políticas RBAC existentes sin sobre-ingeniería (YAGNI, OCP, ISP).
- Diseñar pruebas mantenibles en 3 capas (`Test -> TestingApi -> ObjectMother`) en Dominio y Aplicación, más verificación real en PostgreSQL (Testcontainers) y API.

**Non-Goals:**

- Agregar `evaluadoresMinimosRequeridos` ni `umbralDiscrepanciaPuntos` a `RubricaEvaluacion` (hoy viven en `ConsolidacionOptions`).
- Invocar a `MS-PRG` por HTTP para validar `programaBecaDestinoId` o `convocatoriaDestinoId` (consistente con `CrearRubrica`).
- Listados de plantillas, eventos de integración, Hangfire, Outbox, MediatR o cambios en otros microservicios.

## Decisions

### D1. Operación de dominio `RubricaEvaluacion.Clonar` y `RubricaOrigenClonadaId`

Se agrega la propiedad inmutable hacia el exterior:

```csharp
public Guid? RubricaOrigenClonadaId { get; private set; }
```

Y el método de instancia expresivo en `RubricaEvaluacion`:

```csharp
public RubricaEvaluacion Clonar(
    Guid convocatoriaDestinoId,
    Guid? programaBecaDestinoId,
    string? nombrePersonalizado,
    DateTimeOffset fechaCreacion,
    Guid usuarioCreacionId)
```

Reglas dentro del agregado:
1. **Estado origen:** si `Estado == EstadoRubrica.Borrador` (es decir, `Estado is not (EstadoRubrica.Publicada or EstadoRubrica.Bloqueada)`), lanza `RubricaOrigenNoClonableException`.
2. **Destinos:** `convocatoriaDestinoId == Guid.Empty` lanza `RubricaEvaluacionInvalidaException`. Si `programaBecaDestinoId.HasValue && programaBecaDestinoId.Value == Guid.Empty`, lanza `RubricaEvaluacionInvalidaException`. El programa efectivo es `programaBecaDestinoId ?? ProgramaBecaId`.
3. **Nombre:** si `nombrePersonalizado is null`, se hereda `Nombre`; si no es `null`, se pasa por `NormalizarNombre(nombrePersonalizado)` (exige no vacío tras `Trim()` y `<= 200` caracteres, lanzando `RubricaEvaluacionInvalidaException` si falla).
4. **Estado inicial del clon:** nace con nuevo `UuidV7.Nuevo()`, `Estado = EstadoRubrica.Borrador`, `RubricaOrigenClonadaId = Id`, `FechaPublicacion = null`, `MotivoBloqueo = null`, `FechaBloqueo = null` y auditoría inicializada con `(fechaCreacion, usuarioCreacionId)`.
5. **Copia profunda de criterios:** recorre `_criterios.OrderBy(c => c.Orden)` y crea cada `CriterioEvaluacion` mediante `CriterioEvaluacion.Crear(clon.Id, c.Nombre, c.Descripcion, c.PesoPorcentual, c.PuntajeMinimo, c.PuntajeMaximo, c.Orden, fechaCreacion, usuarioCreacionId)`, garantizando nuevos UUIDv7, preservación exacta de `Orden` (incluso si el origen tiene huecos de orden tras eliminaciones previas) y cero referencias compartidas con la rúbrica origen.

*Alternativa descartada:* fábrica estática `RubricaEvaluacion.CrearDesdePlantilla(RubricaEvaluacion origen, ...)`. Un método de instancia `origen.Clonar(...)` encapsula el acceso a `_criterios` y expresa el lenguaje ubicuo (*Tell, Don't Ask*) sin exponer constructores adicionales.

### D2. Nueva excepción de dominio `RubricaOrigenNoClonableException`

Hereda de `ExcepcionReglaNegocio` (clase base existente en `Domain/Excepciones/`):

| Excepción | Código | HTTP | Mensaje predeterminado |
|---|---|---|---|
| `RubricaOrigenNoClonableException` | `RUBRICA_ORIGEN_NO_CLONABLE` | `422` | «Solo se puede clonar una rúbrica en estado publicada o bloqueada; la rúbrica origen está en borrador.» |

*Alternativa descartada:* reutilizar `RubricaNoPublicadaException`, ya que dicha excepción retorna `409 Conflict` (`RUBRICA_NO_PUBLICADA`) y pertenece semánticamente al bloqueo interno de HU 7.2.

### D3. Caso de uso `ClonarRubrica` (CQRS-Lite, sin MediatR)

Carpeta `Application/Rubricas/Comandos/ClonarRubrica/`:
- `ClonarRubricaCommand(Guid RubricaOrigenId, Guid ConvocatoriaDestinoId, Guid? ProgramaBecaDestinoId = null, string? Nombre = null)`
- `ClonarRubricaCommandValidator : AbstractValidator<ClonarRubricaCommand>` con `.WithErrorCode("VALIDACION_FALLIDA")` en todas las reglas:
  - `RubricaOrigenId`: `NotEmpty()`.
  - `ConvocatoriaDestinoId`: `NotEmpty()`.
  - `ProgramaBecaDestinoId`: cuando `HasValue`, no puede ser `Guid.Empty`.
  - `Nombre`: cuando `is not null`, `NotEmpty()` (rechaza `""` y solo espacios) y `nombre.Trim().Length <= RubricaEvaluacion.LongitudMaximaNombre`.
- `ClonarRubricaCommandHandler` (*Humble Object* delgado, dependencias: `IUsuarioActual`, `IRubricaRepository`, `IUnitOfWork`, `IValidator<ClonarRubricaCommand>`, `TimeProvider`):
  1. `await _validator.ValidateAndThrowAsync(command, cancellationToken);`
  2. `var usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido();`
  3. Cargar origen en solo lectura (con criterios) mediante `_rubricaRepository.ObtenerPorIdAsync(command.RubricaOrigenId, cancellationToken)` → si es `null`, lanzar `RubricaNoEncontradaException`. (Usar `AsNoTracking` garantiza que el grafo origen nunca entra al `ChangeTracker` ni puede mutarse accidentalmente).
  4. Resolver `programaDestinoId = command.ProgramaBecaDestinoId ?? rubricaOrigen.ProgramaBecaId`.
  5. Ejecutar `var rubricaClonada = rubricaOrigen.Clonar(command.ConvocatoriaDestinoId, command.ProgramaBecaDestinoId, command.Nombre, _timeProvider.GetUtcNow(), usuarioId);` (valida primero el estado clonable del recurso origen, garantizando `422 RUBRICA_ORIGEN_NO_CLONABLE` para un `BORRADOR` incluso sobre su misma convocatoria).
  6. Verificar unicidad con `await _rubricaRepository.ExistePorProgramaYConvocatoriaAsync(programaDestinoId, command.ConvocatoriaDestinoId, cancellationToken)` → si existe, lanzar `RubricaDuplicadaException` (`409 RUBRICA_DUPLICADA`). Esto cubre también el caso en que se intente clonar sobre el mismo `(programa, convocatoria)` origen.
  7. Persistir con `await _rubricaRepository.AgregarAsync(rubricaClonada, cancellationToken);` y `await _unitOfWork.GuardarCambiosAsync(cancellationToken);`.
  8. Devolver `rubricaClonada.ADto()`.

*Nota de orden de validaciones:* verificar primero estado clonable o existencia de origen antes de duplicidad? Si la rúbrica origen está en `BORRADOR`, la regla de negocio del origen (`422 RUBRICA_ORIGEN_NO_CLONABLE`) es inherente al recurso sobre el que se invoca `POST /{id}/clonar`; ejecutar `rubricaOrigen.Clonar(...)` **antes** o **después** de `ExistePorProgramaYConvocatoriaAsync` merece precisión:
- **Decisión:** validar estado clonable ejecutando `rubricaOrigen.Clonar(...)` **antes** de verificar `ExistePorProgramaYConvocatoriaAsync` (o validar unicidad después de construir el clon en memoria y antes de `AgregarAsync`). Así, intentar clonar un `BORRADOR` sobre su misma convocatoria devuelve `422 RUBRICA_ORIGEN_NO_CLONABLE` (causa raíz del recurso) en lugar de enmascararlo con `409`, y al persistir `GuardarCambiosAsync` el índice único `ux_rubricas_programa_convocatoria` blinda contra carreras concurrentes (`409 RUBRICA_DUPLICADA` vía `TraductorExcepcionesPersistencia`).

### D4. Contrato DTO aditivo (OCP)

En `RubricaDto`, agregar al final con valor por defecto para preservar retrocompatibilidad con llamadores y pruebas existentes:

```csharp
Guid? RubricaOrigenClonadaId = null
```

`RubricaMapeador.ADto(...)` pasa `rubrica.RubricaOrigenClonadaId`. Serialización JSON en `camelCase`: `rubricaOrigenClonadaId`.

### D5. Persistencia EF Core y migración nueva

En `RubricaEvaluacionConfiguracion`:
- Propiedad `RubricaOrigenClonadaId`:
  - `.HasColumnName("rubrica_origen_clonada_id")`
  - `.HasColumnType("uuid")` (anulable, sin `.IsRequired()`).
- Restricción `CHECK`:
  - `ck_rubricas_origen_clonada_distinta`: `"rubrica_origen_clonada_id IS NULL OR rubrica_origen_clonada_id <> id"` (segura frente a lógica trivaluada `NULL` y orden alfabético de PostgreSQL).
- Clave foránea auto-referenciada sin navegación pública (para mantener el agregado pequeño):
  - `builder.HasOne<RubricaEvaluacion>().WithMany().HasForeignKey(rubrica => rubrica.RubricaOrigenClonadaId).HasConstraintName("fk_rubricas_rubrica_origen_clonada").OnDelete(DeleteBehavior.Restrict);`
- Índice no único sobre `rubrica_origen_clonada_id`:
  - `ix_rubricas_rubrica_origen_clonada_id` (acelera consultas de descendientes y validación de FK al borrar).

Migración nueva y separada (ej. `ClonacionRubrica`):
- Generada con `dotnet ef migrations add ClonacionRubrica ...` sin tocar migraciones previas.
- Revisar `CA1861` en el archivo generado (`[...]` en lugar de `new[] { ... }` si aplica) y verificar `dotnet ef migrations has-pending-model-changes`.

### D6. Endpoint API v1 y RBAC (`RN-PLT-02`)

En `RubricasController` (`api/v1/rubricas`):
- `[HttpPost("{rubricaOrigenId:guid}/clonar")]`
- `[Authorize(Policy = PoliticasAutorizacionRubricas.CoordinadorPrograma)]`
- Request record: `ClonarRubricaRequest(Guid ConvocatoriaDestinoId, Guid? ProgramaBecaDestinoId = null, string? Nombre = null)`
- Respuesta: `CreatedAtAction(nameof(ObtenerPorId), new { id = resultado.Id }, resultado)` (`201 Created` + header `Location`).
- Códigos documentados con `[ProducesResponseType]`: `201`, `400`, `401`, `403`, `404`, `409`, `422`.
- Reutiliza `ManejadorResultadoAutorizacionRubricas` sin cambios, porque el endpoint lleva la política `CoordinadorPrograma` ya registrada.

### D7. Arquitectura de pruebas en 3 capas (`ascenso-testing-ddd`)

- **`Domain.Tests` (Cero mocks, 3 capas):**
  - `ObjectMothers/RubricaEvaluacionMother.cs`: fábricas frescas (`EnBorrador()`, `Publicada()`, `Bloqueada()`, con criterios de 100%).
  - `TestingApi/ClonacionRubricaTestApi.cs`: DSL fluido (`DadaUnaRubricaPublicada`, `DadaUnaRubricaBloqueada`, `DadaUnaRubricaEnBorrador`, `CuandoSeClona`, `EntoncesNaceEnBorradorConCriteriosIndependientes`, `EntoncesFallaConRubricaOrigenNoClonable`, etc.).
  - `Rubricas/Agregados/ClonarRubricaTests.cs`: trazabilidad directa a cada escenario de negocio (clonar publicada, clonar bloqueada, herencia de programa/nombre, personalización de programa/nombre, rechazo borrador `422`, independencia al editar clon y validación de suma `100.00` al publicar clon).
- **`Application.Tests` (3 capas, solo puertos externos con NSubstitute):**
  - `TestingApi/ClonarRubricaCommandTestApi.cs`: encapsula handler real, `ClonarRubricaCommandValidator` real, `FakeTimeProvider` y dobles de `IUsuarioActual`, `IRubricaRepository` (stubs sin `.Received()` en lecturas), `IUnitOfWork` (verificando no-persistencia con `await DidNotReceiveWithAnyArgs()` en todo fallo).
  - `Rubricas/Comandos/ClonarRubricaCommandHandlerTests.cs`: flujos exitosos, `404`, `422`, `409`, `400 VALIDACION_FALLIDA` y verificación de no-persistencia en todos los errores.
- **`IntegrationTests` (PostgreSQL real Testcontainers + API):**
  - Extensión de pruebas de modelo EF (`ModeloPersistencia` / `MigracionRubricasEvaluacionTests`) y `RubricaPostgreSqlTests`: persistencia de `rubrica_origen_clonada_id`, `CHECK` anti auto-referencia, FK `Restrict` al intentar borrar la rúbrica origen y unicidad concurrente `ux_rubricas_programa_convocatoria` (`Task.WhenAll` con dos `DbContext` independientes → una `201`/éxito y la otra `409 RUBRICA_DUPLICADA`).
  - `RubricasControllerTests` y `AutorizacionRubricasTests`: flujo HTTP completo `POST /api/v1/rubricas/{id}/clonar` → `201` + `Location`, edición y publicación del clon, `400`, `404`, `409`, `422`, `401` y `403 PERMISO_DENEGADO` para `ADMIN_FINANCIERO` y `MIEMBRO_COMITE`.

## Risks / Trade-offs

- **Sin validación externa de `convocatoriaDestinoId` / `programaBecaDestinoId` contra `MS-PRG`** → Mitigación: se mantiene coherencia exacta con `CrearRubrica` y se blinda unicidad local en BD; cuando `MS-POS` adopte validación externa de convocatorias en rúbricas, se integrará en ambos comandos de forma uniforme.
- **Carrera concurrente al clonar hacia el mismo `(programaDestinoId, convocatoriaDestinoId)`** → Mitigación: la verificación previa con `ExistePorProgramaYConvocatoriaAsync` evita trabajo innecesario en el caso común y el índice único `ux_rubricas_programa_convocatoria` + `TraductorExcepcionesPersistencia` garantizan `409 RUBRICA_DUPLICADA` bajo concurrencia real (cubierto por prueba Testcontainers con `Task.WhenAll`).
- **Compatibilidad de constructores en pruebas existentes de `RubricaDto`** → Mitigación: el nuevo parámetro `Guid? RubricaOrigenClonadaId = null` se añade al final con valor por defecto, evitando romper llamadas posicionales existentes.

## Migration Plan

1. Implementar **Bloque 1** (Dominio + Aplicación + pruebas en 3 capas en verde).
2. Implementar **Bloque 2** (configuración EF Core, migración nueva `ClonacionRubrica` verificando `has-pending-model-changes`, API y pruebas de integración con Testcontainers PostgreSQL).
3. Ejecutar `dotnet format Ascenso.Postulaciones.sln --no-restore --include <archivos-tocados>`, `dotnet build --configuration Release` (0 warnings/0 errores) y suite completa `dotnet test`.
4. **Rollback:** revertir a la migración anterior (`dotnet ef database update <migración_previa>`); la columna `rubrica_origen_clonada_id` es anulable y puramente aditiva, sin pérdida de datos previos.
