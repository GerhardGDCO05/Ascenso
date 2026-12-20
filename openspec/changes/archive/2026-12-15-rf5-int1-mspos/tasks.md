# Tareas de Implementación: HU 5 — Retiro Voluntario de Postulación (`rf5-int1-mspos`)

> **Regla operativa:** ejecutar estrictamente grupo por grupo. Decisión confirmada: **Interpretación A** (alineada a `RN-POS-02`: el retiro es definitivo para la convocatoria, sin alterar índices únicos). No tocar `ms-prg`, `ms-becas` ni módulos del Integrante 2. Seguir `docs/est_ndar_de_testing_net_ddd_hexagonal .md` y `.agents/rules/ms-postulaciones-verificacion-y-ci.md`.

---

## 1. Dominio: excepción `403`, evento de retiro voluntario, `Postulacion.RetirarVoluntariamente` y pruebas puras

- [x] 1.1 **Crear excepción de dominio `AccesoRetiroPostulacionDenegadoException` (`Domain/Excepciones/AccesoRetiroPostulacionDenegadoException.cs`):**
  - Heredar de `ExcepcionReglaNegocio`.
  - Constante `public const string CodigoError = "ACCESO_RETIRO_POSTULACION_DENEGADO";`.
  - Constructor por defecto con `estadoHttp = 403` y mensaje claro indicando que solo el postulante titular puede retirar su postulación.

- [x] 1.2 **Crear evento `PostulacionRetiradaVoluntariamenteEvento` y extender `IPublicadorEventosPostulacion`:**
  - Crear `Domain/Postulaciones/Eventos/PostulacionRetiradaVoluntariamenteEvento.cs` (hereda de `EventoDominio` con `EventId` UUIDv7, sin PII socioeconómica):
    - Propiedades: `Guid PostulacionId`, `string CodigoPostulacion`, `Guid PostulanteId`, `Guid ConvocatoriaId`, `EstadoPostulacion EstadoAnterior`, `int VersionAgregado`, `DateTimeOffset FechaRetiro`.
  - En `Domain/Interfaces/IPublicadorEventosPostulacion.cs`, agregar `Task PublicarPostulacionRetiradaVoluntariamenteAsync(PostulacionRetiradaVoluntariamenteEvento evento, CancellationToken cancellationToken = default);`.

- [x] 1.3 **Implementar `Postulacion.RetirarVoluntariamente` (`Domain/Postulaciones/Agregados/Postulacion.cs`):**
  - Agregar constante `public const int LongitudMaximaMotivoRetiro = 500;` y método:
    `public void RetirarVoluntariamente(Guid usuarioPostulanteId, DateTimeOffset ahora, string? motivoOpcional = null)`
  - Reglas exactas:
    - Validar `usuarioPostulanteId != Guid.Empty`.
    - Validar `Estado is EstadoPostulacion.Recibida or EstadoPostulacion.EnVerificacion`; en caso contrario lanzar `TransicionPostulacionInvalidaException("Solo es posible retirar voluntariamente una postulación en estado RECIBIDA o EN_VERIFICACION.")` (`409 TRANSICION_INVALIDA`).
    - Si `!string.IsNullOrWhiteSpace(motivoOpcional)` y `motivoOpcional.Trim().Length > LongitudMaximaMotivoRetiro`, lanzar `ArgumentException`.
    - Guardar `estadoAnterior = Estado`, asignar `Estado = EstadoPostulacion.Retirada`.
    - No eliminar ni mutar `_documentos` ni `_verificacionesElegibilidad` (permanecen íntegros en solo lectura).
    - Agregar registro inmutable en `_historialEstados`: `HistorialEstadoPostulacion.Crear(Id, estadoAnterior, EstadoPostulacion.Retirada, motivoRegistrado, usuarioPostulanteId, ahoraUtc)` donde `motivoRegistrado = string.IsNullOrWhiteSpace(motivoOpcional) ? "Retiro voluntario confirmado por el postulante." : motivoOpcional.Trim()`.
    - Llamar `ActualizarAuditoria(usuarioPostulanteId, ahoraUtc)` (incrementa `Version`).
    - Registrar `PostulacionRetiradaVoluntariamenteEvento(Id, CodigoPostulacion, PostulanteId, ConvocatoriaId, estadoAnterior, Version, ahoraUtc)`.

- [x] 1.4 **Crear pruebas unitarias de dominio (`Domain.Tests/Postulaciones/RetiroPostulacionTests.cs`) y ejecutar `Domain.Tests`:**
  - Retiro desde `RECIBIDA` sin motivo -> `RETIRADA`, 1 registro en `HistorialEstados` con motivo por defecto, documentos y verificación intactos, emite `PostulacionRetiradaVoluntariamenteEvento` con `EventId != Guid.Empty` y `VersionAgregado == Version`.
  - Retiro desde `EN_VERIFICACION` con motivo opcional -> `RETIRADA`, 1 registro en `HistorialEstados` con el motivo ingresado, documentos intactos.
  - Retiro desde `EN_EVALUACION` -> lanza `TransicionPostulacionInvalidaException` (`409 TRANSICION_INVALIDA`).
  - Retiro desde `NO_ELEGIBLE` (regla elegibilidad y documentación no subsanada) -> lanza `TransicionPostulacionInvalidaException` (`409 TRANSICION_INVALIDA`).
  - Segundo retiro sobre postulación ya `RETIRADA` -> lanza `TransicionPostulacionInvalidaException` (`409 TRANSICION_INVALIDA`).
  - `AccesoRetiroPostulacionDenegadoException` -> `EstadoHttp == 403` y `Codigo == "ACCESO_RETIRO_POSTULACION_DENEGADO"`.
  - Ejecutar: `dotnet test Apps\services\ms-postulaciones\tests\Ascenso.Postulaciones.Domain.Tests\Ascenso.Postulaciones.Domain.Tests.csproj --configuration Release /p:TreatWarningsAsErrors=true`.

---

## 2. Aplicación: `PuedeRetirar`, `PostulacionRetiradaVoluntariamentePayload`, `RetirarPostulacionCommand` y pruebas

- [x] 2.1 **Agregar acción de auditoría y `PuedeRetirar` en DTOs:**
  - En `Application/Auditoria/Eventos/EventoAuditoriaRevisionDocumental.cs`, agregar `public const string AccionPostulacionRetirada = "POSTULACION_RETIRADA_VOLUNTARIAMENTE";`.
  - En `Application/Postulaciones/DTOs/PostulacionDtos.cs`, agregar `bool PuedeRetirar = false` al final de `PostulacionDto`.
  - En `Application/Postulaciones/DTOs/PostulacionMapeador.cs`, poblar `puedeRetirar = postulacion.Estado is EstadoPostulacion.Recibida or EstadoPostulacion.EnVerificacion` en `Postulacion.ADto(...)`.

- [x] 2.2 **Crear `PostulacionRetiradaVoluntariamentePayload` (`Application/IntegracionEventos/PostulacionRetiradaVoluntariamentePayload.cs`):**
  - Propiedades JSON camelCase: `postulacionId`, `codigoPostulacion`, `postulanteId`, `convocatoriaId`, `estadoAnterior`, `estadoActual` (`"RETIRADA"`), `cerrarPlazosVigilados` (`true`), `fechaRetiroUtc`.
  - Método estático `CrearSobreIntegracion(PostulacionRetiradaVoluntariamenteEvento evento)` devolviendo `EventoIntegracion<PostulacionRetiradaVoluntariamentePayload>` con `Producer = "ms-postulaciones"` y `AccionEsperada = "NOTIFICAR_RETIRO_POSTULACION_Y_CERRAR_PLAZOS"`.

- [x] 2.3 **Crear caso de uso `RetirarPostulacion` (`Application/Postulaciones/Comandos/RetirarPostulacion/`) y registrar en DI:**
  - `RetirarPostulacionCommand(Guid PostulacionId, int? VersionEsperada = null, string? Motivo = null)`.
  - `RetirarPostulacionCommandValidator`: `PostulacionId` no vacío; cuando `Motivo` no es `null`, longitud máxima `Postulacion.LongitudMaximaMotivoRetiro` (`500`). Sin justificación obligatoria.
  - `RetirarPostulacionCommandHandler`:
    1. Validar comando con FluentValidation.
    2. Obtener `usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido()`.
    3. Cargar `postulacion = await _postulacionRepository.ObtenerParaActualizarPorIdAsync(command.PostulacionId, cancellationToken) ?? throw new PostulacionNoEncontradaException();`.
    4. Cargar `postulante = await _postulanteRepository.ObtenerPorUsuarioIdAsync(usuarioId, cancellationToken)`. Si `postulante is null || postulacion.PostulanteId != postulante.Id`, lanzar `AccesoRetiroPostulacionDenegadoException` (`403`).
    5. Si `command.VersionEsperada.HasValue && postulacion.Version != command.VersionEsperada.Value`, lanzar `ExcepcionConflictoConcurrencia("La postulación fue modificada concurrentemente por otra operación.", "CONCURRENCY_CONFLICT")` (`409`).
    6. Ejecutar `postulacion.RetirarVoluntariamente(usuarioId, ahora, command.Motivo)`.
    7. Ejecutar `await _unitOfWork.GuardarCambiosAsync(cancellationToken)`; si lanza `ExcepcionConflictoConcurrencia`, relanzar con código `"CONCURRENCY_CONFLICT"` (`409`).
    8. Post-commit (best-effort): publicar `EventoAuditoriaRevisionDocumental` (`AccionPostulacionRetirada`) y `PostulacionRetiradaVoluntariamenteEvento`.
    9. Retornar `postulacion.ADto(ahora)`.
  - Registrar `RetirarPostulacionCommandHandler` en `Application/DependencyInjection.cs` (orden alfabético de `using`) y verificar resolución en `InyeccionDependenciasTests.cs`.

- [x] 2.4 **Crear pruebas unitarias en `Application.Tests` (`Application.Tests/Postulaciones/RetiroPostulacionApplicationTests.cs`):**
  - Retiro válido por titular en `EN_VERIFICACION` sin motivo ni OTP -> `Estado == "RETIRADA"`, `PuedeRetirar == false`, `HistorialEstados` con 1 registro, documentos conservados, publica auditoría y `PostulacionRetiradaVoluntariamenteEvento`.
  - Retiro por otro postulante -> `AccesoRetiroPostulacionDenegadoException` (`403`).
  - Retiro por usuario sin perfil de postulante (ej. coordinador/evaluador) -> `AccesoRetiroPostulacionDenegadoException` (`403`).
  - Retiro cuando la postulación está en `EN_EVALUACION` -> `TransicionPostulacionInvalidaException` (`409 TRANSICION_INVALIDA`).
  - Retiro con `VersionEsperada` obsoleta o `ExcepcionConflictoConcurrencia` en `UnitOfWork` -> `409 CONCURRENCY_CONFLICT`.
  - Verificar `PostulacionRetiradaVoluntariamentePayload.CrearSobreIntegracion(...)` con `EventId`, `Producer == "ms-postulaciones"`, `AccionEsperada`, `CerrarPlazosVigilados == true` y cero PII.
  - Ejecutar: `dotnet test Apps\services\ms-postulaciones\tests\Ascenso.Postulaciones.Application.Tests\Ascenso.Postulaciones.Application.Tests.csproj --configuration Release /p:TreatWarningsAsErrors=true`.

---

## 3. Infraestructura: publicadores MassTransit/SinOperacion y pruebas reales en PostgreSQL + MassTransit

- [x] 3.1 **Actualizar `PublicadorEventosPostulacionMassTransit.cs` y `PublicadorEventosPostulacionSinOperacion.cs`:**
  - Implementar `PublicarPostulacionRetiradaVoluntariamenteAsync` en `PublicadorEventosPostulacionMassTransit` publicando `PostulacionRetiradaVoluntariamentePayload.CrearSobreIntegracion(evento)`.
  - Implementar `PublicarPostulacionRetiradaVoluntariamenteAsync` en `PublicadorEventosPostulacionSinOperacion` usando `LoggerMessage.Define` (sin PII).

- [x] 3.2 **Crear pruebas reales en PostgreSQL y MassTransit:**
  - Crear `tests/Ascenso.Postulaciones.IntegrationTests/Persistencia/RetiroPostulacionPostgreSqlTests.cs`:
    - Persistencia de retiro voluntario en PostgreSQL: estado `RETIRADA`, documentos congelados y `VerificacionElegibilidad` conservados íntegramente (sin borrado físico) y fila en `historial_estados_postulacion`.
    - Concurrencia optimista real en PostgreSQL: contexto 1 aprueba el único documento obligatorio promoviendo la postulación a `EN_EVALUACION` y guarda; contexto 2 (cargado previamente en `EN_VERIFICACION`) intenta retirar y guardar -> lanza `ExcepcionConflictoConcurrencia`, quedando la postulación íntegra en `EN_EVALUACION`.
  - En `tests/Ascenso.Postulaciones.IntegrationTests/Mensajeria/PublicadorEventosPostulacionMassTransitTests.cs`, agregar prueba para `PublicarPostulacionRetiradaVoluntariamenteAsync` verificando el sobre `EventoIntegracion<PostulacionRetiradaVoluntariamentePayload>` publicado en memoria.
  - Ejecutar ambas pruebas en `Release` con Docker activo.

---

## 4. API, OpenAPI, auditoría de TODAS las fábricas de prueba y verificación integral

- [x] 4.1 **Exponer endpoint `POST /api/v1/postulaciones/{postulacionId:guid}/retirar` en `PostulacionesController.cs`:**
  - Inyectar `RetirarPostulacionCommandHandler`.
  - Agregar `public sealed record RetirarPostulacionRequest(int? VersionEsperada = null, string? Motivo = null);`.
  - Exponer `[HttpPost("{postulacionId:guid}/retirar")]` (sin OTP ni rol administrativo; la titularidad se valida en el handler devolviendo `403` a terceros) con `[FromBody] RetirarPostulacionRequest? request = null` y `[ProducesResponseType]` para `200`, `400`, `401`, `403`, `404`, `409`.

- [x] 4.2 **Auditar TODAS las fábricas de pruebas de integración (regla `.agents/rules/ms-postulaciones-verificacion-y-ci.md`):**
  - Revisar todos los usos de `WebApplicationFactory<Program>`, `IClassFixture<WebApplicationFactory<Program>>`, `ConfigureTestServices` y `WithWebHostBuilder` en `tests/Ascenso.Postulaciones.IntegrationTests/` verificando que construyen `RetirarPostulacionCommandHandler` sin dependencias faltantes.

- [x] 4.3 **Agregar pruebas HTTP y aserciones OpenAPI:**
  - En `tests/Ascenso.Postulaciones.IntegrationTests/Controllers/PostulacionesControllerTests.cs`:
    - `GET /api/v1/postulaciones/{id}` en `EN_VERIFICACION` -> `PuedeRetirar == true`; tras retirar (`RETIRADA`) -> `PuedeRetirar == false`.
    - `POST /api/v1/postulaciones/{id}/retirar` por titular en `EN_VERIFICACION` (sin body ni OTP) -> `200 OK`, `Estado == "RETIRADA"`, documentos conservados, `HistorialEstados` con 1 registro y evento `PostulacionRetiradaVoluntariamenteEvento` publicado.
    - `POST /api/v1/postulaciones/{id}/retirar` en `EN_EVALUACION` -> `409 TRANSICION_INVALIDA`.
    - `POST /api/v1/postulaciones/{id}/retirar` con versión obsoleta -> `409 CONCURRENCY_CONFLICT`.
    - `POST /api/v1/postulaciones/{id}/retirar` por otro postulante o por coordinador -> `403 ACCESO_RETIRO_POSTULACION_DENEGADO`.
  - En `tests/Ascenso.Postulaciones.IntegrationTests/Controllers/SwaggerApiTests.cs`:
    - Verificar `/api/v1/postulaciones/{postulacionId}/retirar` (`post` -> `"200"`, `["200", "400", "401", "403", "404", "409"]`, `"PostulacionDto"`) y esquema `RetirarPostulacionRequest`.

- [x] 4.4 **Verificación integral final (CI local):**
  - Ejecutar `dotnet restore Apps\services\ms-postulaciones\Ascenso.Postulaciones.sln --locked-mode`.
  - Ejecutar `dotnet format` solo sobre archivos `.cs` modificados/nuevos y confirmar `--verify-no-changes --no-restore` (`EXIT=0`).
  - Ejecutar `dotnet build Apps\services\ms-postulaciones\Ascenso.Postulaciones.sln --no-restore --configuration Release /p:TreatWarningsAsErrors=true` (0 advertencias, 0 errores).
  - Ejecutar **toda** la suite en `Release --no-build` con `Mensajeria__Habilitada="false"` y Docker activo (`ArchitectureTests`, `Domain.Tests`, `Application.Tests`, `IntegrationTests` -> 0 fallos, 0 omitidas).
  - Ejecutar `openspec validate rf5-int1-mspos --strict`.
