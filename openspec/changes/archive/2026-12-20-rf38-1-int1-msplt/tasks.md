# Tasks: Gestión de Periodos Académicos, Secuencia, Mutabilidad y Contratos Internos (RF-38 / HU 38.1)

> **Instrucciones para ejecución por compuertas (Grupos 1 → 4):**
> - Implementar un grupo completo a la vez (`1` → `2` → `3` → `4`).
> - Al finalizar cada grupo, ejecutar: `dotnet format`, `dotnet build -c Release --warnaserror`, pruebas del grupo + `ArchitectureTests` y `dotnet format --verify-no-changes` (en Windows acotar `--include` a archivos tocados si archivos previos tienen CRLF).
> - Marcar `[x]` únicamente cuando las pruebas y validaciones del grupo estén 100% en verde.
> - Respetar estrictamente el estándar de pruebas (`docs/est_ndar_de_testing_net_ddd_hexagonal .md`): 1 regla por prueba, bordes exactos (antes/en/después del límite), prioridad entre reglas, valores literales fijos, relojes deterministas (`TimeProvider` / `FakeTimeProvider`, cero `DateTimeOffset.UtcNow`), Stubs/Fakes sin `Verify` en lecturas y Spies solo en comandos salientes.

---

## 1. Grupo 1 — Capa de Dominio (`Ascenso.Plataforma.Domain` + `Domain.Tests` + `ArchitectureTests`)

- [x] 1.1 Crear enum `EstadoPeriodo` en `Ascenso.Plataforma.Domain/Calendario/Enums/EstadoPeriodo.cs` con valores `Programado`, `Vigente` y `Finalizado` (y helper/conversión exacta a códigos `PROGRAMADO`, `VIGENTE`, `FINALIZADO`).
- [x] 1.2 Crear excepciones de dominio en `Ascenso.Plataforma.Domain/Excepciones/` heredando de `DomainException`:
  - `PeriodoAcademicoNoEncontradoException` (`404`, código `PERIODO_ACADEMICO_NO_ENCONTRADO`)
  - `CodigoPeriodoDuplicadoException` (`409`, código `CODIGO_PERIODO_DUPLICADO`)
  - `OrdenSecuenciaPeriodoDuplicadoException` (`409`, código `ORDEN_SECUENCIA_PERIODO_DUPLICADO`)
  - `PeriodoInmutableException` (`409`, código `PERIODO_INMUTABLE`)
  - `PeriodoEnUsoException` (`409`, código `PERIODO_EN_USO`)
  - `PeriodoActualDuplicadoException` (`409`, código `PERIODO_ACTUAL_DUPLICADO`)
  - `RangoFechasPeriodoInvalidoException` (`400`, código `RANGO_FECHAS_PERIODO_INVALIDO`)
  - `MotivoExtensionPeriodoRequeridoException` (`400`, código `MOTIVO_EXTENSION_REQUERIDO`)
- [x] 1.3 Crear eventos de dominio inmutables en `Ascenso.Plataforma.Domain/Calendario/Eventos/`:
  - `SnapshotPeriodoAcademico` (`record` con `Codigo`, `Nombre`, `OrdenSecuencia`, `FechaInicio`, `FechaFin`, `Estado`, `EsActual`)
  - `PeriodoAcademicoCreadoEvento` (`EventId`, `PeriodoAcademicoId`, `Codigo`, `Nombre`, `OrdenSecuencia`, `FechaInicio`, `FechaFin`, `Estado`, `EsActual`, `UsuarioActorId`, `FechaUtc`)
  - `PeriodoAcademicoActualizadoEvento` (`EventId`, `PeriodoAcademicoId`, `EstadoAntes`, `EstadoDespues`, `Motivo`, `UsuarioActorId`, `FechaUtc`, `Version`)
- [x] 1.4 Crear agregado raíz `PeriodoAcademico` en `Ascenso.Plataforma.Domain/Calendario/Agregados/PeriodoAcademico.cs` heredando de `EntidadAuditable` (sin setters públicos):
  - Constantes públicas: `LongitudMaximaCodigo = 32`, `LongitudMaximaNombre = 120`, `LongitudMaximaMotivo = 500`.
  - Propiedades con `private set`: `Codigo`, `Nombre`, `OrdenSecuencia`, `FechaInicio` (`DateOnly`), `FechaFin` (`DateOnly`), `Estado` (`EstadoPeriodo`), `EsActual` (`bool`), `MotivoUltimaExtension` (`string?`).
  - Método estático `NormalizarCodigo(string codigo)` (`Trim().ToUpperInvariant()`).
  - Fábrica `Crear(Guid id, string codigo, string nombre, int ordenSecuencia, DateOnly fechaInicio, DateOnly fechaFin, DateTimeOffset fechaCreacionUtc, Guid usuarioCreacionId)`: siempre crea en `EstadoPeriodo.Programado` con `EsActual = false`, valida `Codigo` (`1..32`), `Nombre` (`1..120`), `OrdenSecuencia >= 1`, `FechaInicio < FechaFin` (`RangoFechasPeriodoInvalidoException`).
  - Método `Actualizar(string codigo, string nombre, int ordenSecuencia, DateOnly fechaInicio, DateOnly fechaFin, string? motivo, DateTimeOffset fechaModificacionUtc, Guid usuarioModificacionId)`:
    - Si `Estado == EstadoPeriodo.Finalizado` → lanzar `PeriodoInmutableException` (prioridad sobre cualquier otra regla de edición).
    - Si `Estado == EstadoPeriodo.Vigente`:
      - Si cambia `Codigo` (comparado normalizado), `OrdenSecuencia` o `FechaInicio` → lanzar `PeriodoInmutableException`.
      - Validar `motivo` obligatorio no vacío y longitud `<= 500` (`MotivoExtensionPeriodoRequeridoException` / `ArgumentException`), `Nombre` (`1..120`), `FechaInicio < FechaFin` (`RangoFechasPeriodoInvalidoException`).
      - Actualizar `Nombre`, `FechaFin`, `MotivoUltimaExtension = motivo.Trim()` y llamar `ActualizarAuditoria(...)`.
    - Si `Estado == EstadoPeriodo.Programado`:
      - Validar `Codigo` (`1..32`), `Nombre` (`1..120`), `OrdenSecuencia >= 1`, `FechaInicio < FechaFin` (`RangoFechasPeriodoInvalidoException`).
      - Actualizar `Codigo`, `Nombre`, `OrdenSecuencia`, `FechaInicio`, `FechaFin` y llamar `ActualizarAuditoria(...)`.
  - Método `AsegurarEliminable()`: si `Estado != EstadoPeriodo.Programado` o `EsActual`, lanzar `PeriodoEnUsoException`.
  - Método `CrearSnapshot()` que retorna `SnapshotPeriodoAcademico`.
  - Método `CrearParaEstadoPrueba`? NO: no crear métodos solo para tests en producción; para pruebas de `VIGENTE` y `FINALIZADO` en HU 38.1, agregar el método de transición legítimo del dominio `MarcarComoVigente(DateTimeOffset fechaUtc, Guid usuarioActorId)` (solo desde `Programado`, fija `Estado = Vigente`, `EsActual = true`) y `MarcarComoFinalizado(DateTimeOffset fechaUtc, Guid usuarioActorId)` (solo desde `Vigente`, fija `Estado = Finalizado`, `EsActual = false`), que además serán la base natural de HU 38.2 sin alucinar lógica ni romper encapsulamiento.
- [x] 1.5 Crear puertos de dominio en `Ascenso.Plataforma.Domain/Interfaces/`:
  - `IPeriodoAcademicoRepository`: `ObtenerPorIdAsync`, `ObtenerActualAsync`, `ListarAsync(EstadoPeriodo? estado, CancellationToken ct)`, `ExisteCodigoAsync(string codigoNormalizado, Guid? excluirId, CancellationToken ct)`, `ExisteOrdenSecuenciaAsync(int ordenSecuencia, Guid? excluirId, CancellationToken ct)`, `AgregarAsync(PeriodoAcademico periodo, CancellationToken ct)`, `Eliminar(PeriodoAcademico periodo)`.
  - `IVerificadorUsoPeriodoAcademico`: `TieneRegistrosAsociadosAsync(Guid periodoAcademicoId, CancellationToken ct = default)`.
  - Extender `IPublicadorEventosPlataforma` con `PublicarPeriodoAcademicoCreadoAsync(PeriodoAcademicoCreadoEvento evento, CancellationToken ct = default)` y `PublicarPeriodoAcademicoActualizadoAsync(PeriodoAcademicoActualizadoEvento evento, CancellationToken ct = default)`.
- [x] 1.6 Escribir pruebas unitarias puras en `tests/Ascenso.Plataforma.Domain.Tests/Calendario/PeriodoAcademicoTests.cs` cubriendo:
  - Creación válida normalizando código (`" 2026-1 "` → `"2026-1"`), `Estado == Programado`, `EsActual == false`, `Version == 1`.
  - Valores límite exactos: `Codigo` longitud 1, 32 y 33; `Nombre` longitud 1, 120 y 121; `OrdenSecuencia` en 0 (rechazado), 1 (válido); `FechaInicio == FechaFin` (rechazado), `FechaInicio > FechaFin` (rechazado), `FechaInicio.AddDays(1) == FechaFin` (válido); `Motivo` longitud 1, 500 y 501 en `VIGENTE`.
  - Edición libre en `PROGRAMADO` (incluyendo cambio de todos los campos e incremento de `Version`).
  - Edición en `VIGENTE`: extensión de `FechaFin` con motivo válido, rechazo `PeriodoInmutableException` al cambiar `Codigo`, `OrdenSecuencia` o `FechaInicio`, rechazo `MotivoExtensionPeriodoRequeridoException` al omitir motivo, rechazo `RangoFechasPeriodoInvalidoException` si `FechaFin <= FechaInicio`, y prioridad de `PeriodoInmutableException` sobre motivo vacío.
  - Edición en `FINALIZADO`: siempre lanza `PeriodoInmutableException` (incluso con motivo vacío o fechas inválidas).
  - `AsegurarEliminable()`: permite en `PROGRAMADO`, lanza `PeriodoEnUsoException` en `VIGENTE` y `FINALIZADO`.
- [x] 1.7 Ejecutar compuerta del Grupo 1 (`dotnet format`, `dotnet build -c Release --warnaserror`, `Domain.Tests` y `ArchitectureTests`).

---

## 2. Grupo 2 — Capa de Aplicación (`Ascenso.Plataforma.Application` + `Application.Tests`)

- [x] 2.1 Crear DTOs en `Ascenso.Plataforma.Application/Calendario/DTOs/PeriodoAcademicoDtos.cs`:
  - `PeriodoAcademicoDto` (`Id`, `Codigo`, `Nombre`, `OrdenSecuencia`, `FechaInicio`, `FechaFin`, `Estado`, `EsActual`, `MotivoUltimaExtension`, `Version`, `FechaCreacionUtc`, `FechaUltimaModificacionUtc`)
  - `PeriodoAcademicoInternoDto` (`Id`, `PeriodoAcademicoId`, `Codigo`, `Nombre`, `OrdenSecuencia`, `FechaInicio`, `FechaFin`, `Estado`, `EsActual`)
  - Mapper estático `PeriodoAcademicoMapeador` (`ADto` y `AInternoDto`).
- [x] 2.2 Crear `CrearPeriodoAcademicoCommand`, `CrearPeriodoAcademicoCommandValidator` y `CrearPeriodoAcademicoCommandHandler` en `Ascenso.Plataforma.Application/Calendario/Comandos/CrearPeriodoAcademico/`:
  - Valida formato/rangos básicos con FluentValidation (`Codigo`, `Nombre`, `OrdenSecuencia >= 1`, `FechaInicio < FechaFin`).
  - Verifica unicidad de código normalizado (`CodigoPeriodoDuplicadoException`) y de `OrdenSecuencia` (`OrdenSecuenciaPeriodoDuplicadoException`).
  - Crea el agregado usando `TimeProvider.GetUtcNow()` y `UuidV7.Nuevo(ahoraUtc)`, persiste vía `IPeriodoAcademicoRepository` + `IUnitOfWork.GuardarCambiosAsync`.
  - Publica post-commit tolerante a fallos en `IPublicadorAuditoria` (acción `PERIODO_ACADEMICO_CREADO`) y `IPublicadorEventosPlataforma.PublicarPeriodoAcademicoCreadoAsync` (capturando excepciones en `IRegistradorFalloAuditoria`).
- [x] 2.3 Crear `ActualizarPeriodoAcademicoCommand`, `ActualizarPeriodoAcademicoCommandValidator` y `ActualizarPeriodoAcademicoCommandHandler` en `Ascenso.Plataforma.Application/Calendario/Comandos/ActualizarPeriodoAcademico/`:
  - Requiere `PeriodoAcademicoId`, `Codigo`, `Nombre`, `OrdenSecuencia`, `FechaInicio`, `FechaFin`, `Motivo` (`string?`), `Version` (`int >= 1`).
  - Carga el agregado (`404 PERIODO_ACADEMICO_NO_ENCONTRADO` si no existe).
  - Prioridad de reglas: si `Estado == Finalizado` → `PeriodoInmutableException` (`409`); si `periodo.Version != command.Version` → `ExcepcionConflictoConcurrencia` (`409 CONCURRENCY_CONFLICT`).
  - Toma `snapshotAntes = periodo.CrearSnapshot()`, ejecuta `periodo.Actualizar(...)`.
  - Si `Estado == Programado`, verifica unicidad de `Codigo` y `OrdenSecuencia` excluyendo `periodo.Id` antes de `GuardarCambiosAsync`.
  - Publica post-commit tolerante a fallos en `IPublicadorAuditoria` (`PERIODO_ACADEMICO_ACTUALIZADO` con antes/después y motivo) y `IPublicadorEventosPlataforma.PublicarPeriodoAcademicoActualizadoAsync`.
- [x] 2.4 Crear `EliminarPeriodoAcademicoCommand` y `EliminarPeriodoAcademicoCommandHandler` en `Ascenso.Plataforma.Application/Calendario/Comandos/EliminarPeriodoAcademico/`:
  - Carga el agregado (`404` si no existe), ejecuta `periodo.AsegurarEliminable()` (`409 PERIODO_EN_USO` si `VIGENTE`/`FINALIZADO`), consulta `IVerificadorUsoPeriodoAcademico.TieneRegistrosAsociadosAsync` (`409 PERIODO_EN_USO` si retorna `true`), elimina y guarda cambios.
  - Publica post-commit tolerante a fallos en `IPublicadorAuditoria` (`PERIODO_ACADEMICO_ELIMINADO`).
- [x] 2.5 Crear consultas y handlers en `Ascenso.Plataforma.Application/Calendario/Consultas/`:
  - `ListarPeriodosAcademicosQuery` / `ListarPeriodosAcademicosQueryHandler` (filtro opcional `Estado`, parseado insensible a mayúsculas con error `400` si es inválido; devuelve lista ordenada por `OrdenSecuencia` ascendente).
  - `ObtenerPeriodoAcademicoPorIdQuery` / `ObtenerPeriodoAcademicoPorIdQueryHandler` (`404` si no existe).
  - `ObtenerPeriodoAcademicoActualQuery` / `ObtenerPeriodoAcademicoActualQueryHandler` (`404` si no hay periodo con `EsActual = true`).
- [x] 2.6 Crear contratos de eventos de integración en `Ascenso.Plataforma.Application/IntegracionEventos/`:
  - `PeriodoAcademicoCreadoPayload.cs` (con `CrearSobreIntegracion` hacia `EventoIntegracion<PeriodoAcademicoCreadoPayload>`).
  - `PeriodoAcademicoActualizadoPayload.cs` (con `SnapshotPeriodoPayload` antes/después y `CrearSobreIntegracion`).
- [x] 2.7 Registrar los 6 nuevos handlers en `Ascenso.Plataforma.Application/DependencyInjection.cs`.
- [x] 2.8 Escribir pruebas unitarias de aplicación en `tests/Ascenso.Plataforma.Application.Tests/Calendario/` (usando Fake en memoria para repositorio, reloj fijo `TimeProvider`, Stub para `IVerificadorUsoPeriodoAcademico` sin `Verify` en lecturas y Spy solo en comandos salientes):
  - `CrearPeriodoAcademicoCommandHandlerTests.cs`: creación exitosa con solapamiento de fechas, normalización de código, duplicado de código, duplicado de secuencia, fechas inválidas, tolerancia a fallos de auditoría y bus post-commit.
  - `ActualizarPeriodoAcademicoCommandHandlerTests.cs`: edición completa en `PROGRAMADO`, extensión de `FechaFin` con motivo en `VIGENTE`, rechazo `409 PERIODO_INMUTABLE` en `FINALIZADO` y al mutar campos bloqueados en `VIGENTE`, rechazo `400 MOTIVO_EXTENSION_REQUERIDO`, rechazo `409 CONCURRENCY_CONFLICT`, duplicado de código/secuencia en `PROGRAMADO`, prioridad `FINALIZADO` sobre `Version` obsoleta, y tolerancia a fallos post-commit.
  - `EliminarPeriodoAcademicoCommandHandlerTests.cs`: eliminación válida de `PROGRAMADO` sin uso, bloqueo `409 PERIODO_EN_USO` para `VIGENTE`, `FINALIZADO` y `PROGRAMADO` con uso externo, y `404` inexistente.
  - `ConsultasPeriodoAcademicoTests.cs`: listado ordenado por `OrdenSecuencia`, filtro por estado válido/inválido, obtener por ID (`200`/`404`) y obtener actual (`200`/`404`).
- [x] 2.9 Ejecutar compuerta del Grupo 2 (`dotnet format`, `dotnet build -c Release --warnaserror`, `Application.Tests` y `ArchitectureTests`).

---

## 3. Grupo 3 — Capa de Infraestructura (`Ascenso.Plataforma.Infrastructure` + pruebas PostgreSQL/MassTransit)

- [x] 3.1 Crear `PeriodoAcademicoConfiguracion` en `Ascenso.Plataforma.Infrastructure/Persistence/Configuraciones/PeriodoAcademicoConfiguracion.cs`:
  - Tabla `periodos_academicos` en esquema `plataforma`.
  - Mapeo de `Estado` como `VARCHAR(20)` en MAYÚSCULAS (`PROGRAMADO`, `VIGENTE`, `FINALIZADO`), `Codigo` (`VARCHAR(32)`), `Nombre` (`VARCHAR(120)`), `MotivoUltimaExtension` (`VARCHAR(500)`), `Version` como `IsConcurrencyToken()`.
  - Índices únicos: `ux_periodos_academicos_codigo`, `ux_periodos_academicos_orden_secuencia`, `ux_periodos_academicos_unico_actual` (`HasFilter("es_actual = true")`).
  - Check constraints: `ck_periodos_academicos_rango_fechas` (`"fecha_inicio < fecha_fin"`) y `ck_periodos_academicos_orden_positivo` (`"orden_secuencia > 0"`).
- [x] 3.2 Agregar `DbSet<PeriodoAcademico> PeriodosAcademicos => Set<PeriodoAcademico>();` en `PlataformaDbContext.cs` y mapear los 3 índices únicos en `TraductorExcepcionesPersistencia.cs` (`ux_periodos_academicos_codigo`, `ux_periodos_academicos_orden_secuencia`, `ux_periodos_academicos_unico_actual`).
- [x] 3.3 Crear `PeriodoAcademicoRepository` en `Ascenso.Plataforma.Infrastructure/Persistence/Repositorios/PeriodoAcademicoRepository.cs` (con `AsNoTracking()` en consultas puras de lectura `ListarAsync` y consultas de existencia, y ordenamiento por `OrdenSecuencia`).
- [x] 3.4 Crear `VerificadorUsoPeriodoAcademicoSinOperacion` en `Ascenso.Plataforma.Infrastructure/Adapters/Calendario/VerificadorUsoPeriodoAcademicoSinOperacion.cs`.
- [x] 3.5 Implementar `PublicarPeriodoAcademicoCreadoAsync` y `PublicarPeriodoAcademicoActualizadoAsync` en `PublicadorEventosPlataformaMassTransit.cs` (usando `[LoggerMessage]` `partial`) y en `PublicadorEventosPlataformaSinOperacion.cs`.
- [x] 3.6 Registrar `IPeriodoAcademicoRepository` y `IVerificadorUsoPeriodoAcademico` en `Ascenso.Plataforma.Infrastructure/DependencyInjection.cs`.
- [x] 3.7 Generar la migración EF Core `AgregarCalendarioAcademico` con `dotnet ef migrations add AgregarCalendarioAcademico` y revisar que el SQL generado cree los 3 índices únicos y los 2 check constraints correctamente (sin advertencias `CA1861`).
- [x] 3.8 Escribir pruebas de persistencia PostgreSQL 17 real en `tests/Ascenso.Plataforma.IntegrationTests/Persistencia/CalendarioAcademicoPostgreSqlTests.cs` verificando:
  - Migración, persistencia y lectura ordenada por `OrdenSecuencia` con solapamiento de fechas.
  - Restricciones únicas reales de PostgreSQL (`ux_periodos_academicos_codigo`, `ux_periodos_academicos_orden_secuencia`, `ux_periodos_academicos_unico_actual` → `PeriodoActualDuplicadoException`).
  - Concurrencia optimista real con dos `PlataformaDbContext` independientes (`409 CONCURRENCY_CONFLICT`).
  - Ampliar `PublicadorEventosPlataformaMassTransitTests.cs` para `PeriodoAcademicoCreadoPayload` y `PeriodoAcademicoActualizadoPayload`.
- [x] 3.9 Ejecutar compuerta del Grupo 3 (`dotnet format`, `dotnet build -c Release --warnaserror`, pruebas PostgreSQL + MassTransit + `ArchitectureTests`).

---

## 4. Grupo 4 — Capa API REST, Contratos Internos, OpenAPI y CI Completo

- [x] 4.1 Agregar política PBAC `GestionCalendario` (`PermisoCalendarioGestionar = "calendario:gestionar"`) en `PoliticasPermisosPlataforma.cs` y registrarla en `Program.cs`.
- [x] 4.2 Agregar propiedad `ExigirAutenticacionContratosInternos` (por defecto `false`) en `OpcionesSeguridadPlataforma.cs` (leída desde `Seguridad:ExigirAutenticacionContratosInternos`).
- [x] 4.3 Crear `PeriodosAcademicosController` en `Ascenso.Plataforma.Api/Controllers/v1/PeriodosAcademicosController.cs` bajo ruta `api/v1/periodos-academicos`:
  - `GET` (`[Authorize]`): listar todos o filtrar por `?estado=...`.
  - `GET {id:guid}` (`[Authorize]`): obtener por identificador (`200`/`404`).
  - `GET actual` (`[Authorize]`): obtener el periodo actual vigente (`200`/`404`).
  - `POST` (`[Authorize(Policy = GestionCalendario)]` + `[ServiceFilter(typeof(FiltroSegundoFactorRequerido))]`): crear periodo (`201 Created`).
  - `PUT {id:guid}` (`[Authorize(Policy = GestionCalendario)]` + `[ServiceFilter(typeof(FiltroSegundoFactorRequerido))]`): actualizar/extender periodo (`200 OK`).
  - `DELETE {id:guid}` (`[Authorize(Policy = GestionCalendario)]` + `[ServiceFilter(typeof(FiltroSegundoFactorRequerido))]`): eliminar periodo `PROGRAMADO` sin uso (`204 No Content`).
  - Contratos de solicitud (`CrearPeriodoAcademicoRequest`, `ActualizarPeriodoAcademicoRequest`) claramente tipados con atributos `ProducesResponseType` para Swagger/OpenAPI.
- [x] 4.4 Crear `PeriodosAcademicosInternosController` en `Ascenso.Plataforma.Api/Controllers/Internal/v1/PeriodosAcademicosInternosController.cs` bajo ruta `internal/v1/periodos-academicos`:
  - `GET {id:guid}` → `200 OK` (`PeriodoAcademicoInternoDto`) / `404 Not Found` (compatible 100% con `est_ndar_de_permisos_y_realm.md` §6 y `MS-PRG`).
  - `GET actual` → `200 OK` (`PeriodoAcademicoInternoDto`) / `404 Not Found` (compatible con `MS-POS`, `MS-PRG` y `MS-BEC`).
  - Si `OpcionesSeguridadPlataforma.ExigirAutenticacionContratosInternos` es `true` y el solicitante no está autenticado, retorna `401 Unauthorized` (`ProblemDetails`).
- [x] 4.5 Auditar **todas** las fábricas de `tests/Ascenso.Plataforma.IntegrationTests/` (`PlataformaWebApplicationFactory`, `SwaggerApiTests`, `EnsambladoApiTests`, `SeguridadPlataformaTests`, controladores y RF-31) y registrar los dobles por defecto de `IPeriodoAcademicoRepository` y `IVerificadorUsoPeriodoAcademico` en `PlataformaWebApplicationFactory.RegistrarDoblesInfraestructuraPorDefecto`.
- [x] 4.6 Escribir pruebas de integración HTTP y Swagger:
  - `tests/Ascenso.Plataforma.IntegrationTests/Controllers/PeriodosAcademicosControllerTests.cs` (PostgreSQL 17 real: flujo completo crear con solapamiento, editar en `PROGRAMADO`, extender `fechaFin` en `VIGENTE` con motivo, rechazos `409 PERIODO_INMUTABLE`, `400 MOTIVO_EXTENSION_REQUERIDO`, `409 CONCURRENCY_CONFLICT`, `409 CODIGO_PERIODO_DUPLICADO`, `409 ORDEN_SECUENCIA_PERIODO_DUPLICADO`, `409 PERIODO_EN_USO`, `DELETE 204`, `403` sin permiso, `401/403` sin 2FA, y endpoints internos `GET /internal/v1/periodos-academicos/{id}` + `/actual` verificando campos JSON exactos y opción `ExigirAutenticacionContratosInternos`).
  - Ampliar `SwaggerApiTests.cs` verificando que `/swagger/v1/swagger.json` incluye las rutas `/api/v1/periodos-academicos` y `/internal/v1/periodos-academicos/{id}` + `/actual` con HTTP 200.
- [x] 4.7 Ejecutar los 5 pasos exactos de CI de `.github/workflows/ci-cd.yml` en `Release --warnaserror` + `git diff --check` + `openspec validate rf38-1-int1-msplt --strict`.

---

## Correcciones de Auditoría

- [x] A.1 **Prioridad de inmutabilidad en `VIGENTE` (`PeriodoAcademico.Actualizar`):** evaluar coincidencia de `Codigo` sin fallar antes con `ArgumentException` cuando llega vacío o en blanco, devolviendo siempre `409 PERIODO_INMUTABLE`.
- [x] A.2 **Atomicidad en memoria al editar `PROGRAMADO` (`PeriodoAcademico.Actualizar`):** validar la longitud máxima de `motivo` opcional antes de mutar propiedades o incrementar `Version`, evitando mutación parcial en memoria si falla.
- [x] A.3 **Validación previa a consultas en `ActualizarPeriodoAcademicoCommandHandler`:** validar `OrdenSecuencia >= 1` y `FechaInicio < FechaFin` en `PROGRAMADO` antes de consultar duplicados en repositorio.
- [x] A.4 **Refuerzo del estándar de pruebas en Dominio y Aplicación:** agregar bordes exactos (`31/32/33`, `119/120/121`, `499/500/501`, `-1/0/1`), carácter de control en código, duplicado de `OrdenSecuencia` en actualización, preservación de código/secuencia propios al editar, `FINALIZADO` en eliminación y tolerancia a fallos de auditoría en eliminación.
- [x] A.5 **Cobertura HTTP de casos borde y separación de reglas en `PeriodosAcademicosControllerTests`:** separar pruebas de `403 Forbidden` y `401 SEGUNDO_FACTOR_REQUERIDO` (una regla por prueba), y añadir pruebas HTTP reales para `409 CODIGO_PERIODO_DUPLICADO`, `409 ORDEN_SECUENCIA_PERIODO_DUPLICADO`, `400 RANGO_FECHAS_PERIODO_INVALIDO`, `409 PERIODO_EN_USO` con verificador externo, filtro `?estado=` inválido y `404` en `/internal/v1/periodos-academicos/{id}` y `/actual`.
