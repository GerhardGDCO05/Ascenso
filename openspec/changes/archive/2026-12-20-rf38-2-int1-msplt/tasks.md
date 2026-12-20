# Tasks: Activación Manual del Periodo Vigente y Continuidad de Trámites en Curso (RF-38 / HU 38.2)

> **Instrucciones para ejecución por compuertas (Grupos 1 → 4):**
> - Implementar un grupo completo a la vez (`1` → `2` → `3` → `4`) sin pausas intermedias.
> - Al finalizar cada grupo, ejecutar build en `Release --warnaserror`, pruebas del grupo y `dotnet format --verify-no-changes` acotado a los archivos `.cs` tocados.
> - Seguir estrictamente `docs/est_ndar_de_testing_net_ddd_hexagonal .md`: 1 regla por prueba, bordes exactos (un día antes de `fechaInicio`, exactamente en `fechaInicio`, días después de `fechaInicio`; frontera medianoche Caracas `UTC-4`), prioridad entre reglas, valores literales fijos en `Assert`, reloj determinista (`TimeProvider` / `FakeTimeProvider`), Fakes/Stubs sin `Verify` en consultas y Spies solo en comandos salientes.

---

## 1. Grupo 1 — Capa de Dominio (`Ascenso.Plataforma.Domain` + `Domain.Tests`)

- [x] 1.1 Extender `CatalogoRbacSistema.cs` y `Rol.cs`:
  - Agregar `public const string PermisoCalendarioActivarPeriodo = "calendario:activar_periodo";` en `CatalogoRbacSistema`.
  - En `CrearPermisosSemilla()`, registrar `Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000126"), PermisoCalendarioActivarPeriodo, "Activar periodo académico vigente", "Permite activar manualmente el siguiente periodo académico institucional.", "Calendario", true, fecha, actor)` (`esSensible: true`).
  - En `CrearRolesSemilla()`, incluir `PermisoCalendarioActivarPeriodo` **únicamente** en `RolDireccion`.
  - En `Rol.cs`, agregar método `public bool AsegurarPermisoSemilla(Permiso permiso, DateTimeOffset fechaAsignacionUtc)` que solo opere cuando `EsSistema == true` (lanzando `InvalidOperationException` si `!EsSistema`) y agregue el `RolPermiso` faltante si su `Codigo` aún no está en `_permisos`, retornando `true` si lo agregó y `false` si ya existía.
- [x] 1.2 Crear excepciones de dominio en `Ascenso.Plataforma.Domain/Excepciones/`:
  - `TransicionPeriodoInvalidaException` (`409`, código `TRANSICION_INVALIDA`).
  - `ConfirmacionActivacionPeriodoRequeridaException` (`400`, código `CONFIRMACION_ACTIVACION_REQUERIDA`).
- [x] 1.3 Actualizar `PeriodoAcademico.MarcarComoVigente` y `PeriodoAcademico.MarcarComoFinalizado` en `Ascenso.Plataforma.Domain/Calendario/Agregados/PeriodoAcademico.cs` para que lancen `TransicionPeriodoInvalidaException` (`409 TRANSICION_INVALIDA`) en lugar de `PeriodoInmutableException` cuando el estado actual no sea `Programado` o `Vigente` respectivamente.
- [x] 1.4 Crear evento de dominio `PeriodoAcademicoActivadoEvento` en `Ascenso.Plataforma.Domain/Calendario/Eventos/PeriodoAcademicoActivadoEvento.cs` heredando de `EventoDominio`:
  - Propiedades: `PeriodoEntranteId` (`Guid`), `CodigoEntrante` (`string`), `NombreEntrante` (`string`), `OrdenSecuenciaEntrante` (`int`), `PeriodoSalienteId` (`Guid?`), `CodigoSaliente` (`string?`), `UsuarioActorId` (`Guid`), `FechaUtc` (`DateTimeOffset`), `VersionEntrante` (`int`).
  - Extender `IPublicadorEventosPlataforma` con `Task PublicarPeriodoAcademicoActivadoAsync(PeriodoAcademicoActivadoEvento evento, CancellationToken ct = default);`.
- [x] 1.5 Crear utilidades/políticas puras de dominio en `Ascenso.Plataforma.Domain/Calendario/Servicios/`:
  - `RelojCalendarioInstitucional.cs`: método `ObtenerFechaLocalCaracas(DateTimeOffset instanteUtc)` que resuelve `"America/Caracas"` / `"Venezuela Standard Time"` con fallback estable `UTC-4` y retorna `DateOnly`.
  - `PoliticaActivacionCalendario.cs`:
    - `DeterminarSiguienteProgramadoElegible(IReadOnlyCollection<PeriodoAcademico> todosLosPeriodos)` → retorna `(PeriodoAcademico? VigenteActual, PeriodoAcademico? SiguienteElegible)`:
      - Si existe `VigenteActual` (`EsActual == true` o `Estado == Vigente`), `SiguienteElegible` es el primer periodo con `OrdenSecuencia > VigenteActual.OrdenSecuencia` solo si dicho primer periodo inmediato está en `Estado == Programado` (o el menor `Programado` con `OrdenSecuencia > max(Vigente/Finalizado)`).
      - Si no existe `VigenteActual`, toma `maxOrdenCerrado = periodos.Where(p => p.Estado == Finalizado).Select(p => (int?)p.OrdenSecuencia).Max() ?? 0` y elige el `Programado` con menor `OrdenSecuencia > maxOrdenCerrado`.
    - `ValidarActivacionSecuencial(PeriodoAcademico objetivo, IReadOnlyCollection<PeriodoAcademico> todosLosPeriodos)` → retorna `PeriodoAcademico? VigenteSaliente` o lanza `TransicionPeriodoInvalidaException` (`409 TRANSICION_INVALIDA`) si `objetivo.Estado != Programado` o si `SiguienteElegible is null || SiguienteElegible.Id != objetivo.Id`.
    - `CalcularAlertaPreventiva(PeriodoAcademico? siguienteElegible, DateOnly fechaLocalCaracas)` → retorna `(bool RequiereAlerta, int DiasTranscurridos)` (`true` y `fechaLocalCaracas.DayNumber - siguienteElegible.FechaInicio.DayNumber` cuando `siguienteElegible != null && fechaLocalCaracas >= siguienteElegible.FechaInicio`; `false, 0` en otro caso).
- [x] 1.6 Escribir/actualizar pruebas unitarias en `tests/Ascenso.Plataforma.Domain.Tests/`:
  - Actualizar en `PeriodoAcademicoDominioTests.cs` (o agregar pruebas específicas) verificando que `MarcarComoVigente` desde `Vigente`/`Finalizado` y `MarcarComoFinalizado` desde `Programado`/`Finalizado` lanzan `TransicionPeriodoInvalidaException` (`409 TRANSICION_INVALIDA`).
  - Crear `PoliticaActivacionCalendarioDominioTests.cs` probando: siguiente inmediato con vigente activo, caso inicial sin vigente, rechazo al saltar un periodo `PROGRAMADO` intermedio, rechazo al reactivar `FINALIZADO`, rechazo al re-activar `VIGENTE`, bordes exactos de alerta preventiva (`fechaInicio - 1 día` → `false/0`, `fechaInicio` exacto → `true/0`, `fechaInicio + 5 días` → `true/5`) y frontera horaria Caracas `UTC-4` (`2026-06-20T03:59:59Z` = `2026-06-19 23:59:59` local → `false`; `2026-06-20T04:00:00Z` = `2026-06-20 00:00:00` local → `true`).
  - Verificar en pruebas de RBAC que `CatalogoRbacSistema` asigna `calendario:activar_periodo` (`EsSensible == true`) exclusivamente a `DIRECCION` y que `Rol.AsegurarPermisoSemilla` es idempotente.
- [x] 1.7 Ejecutar compuerta del Grupo 1 (`Domain.Tests` en `Release --warnaserror` y `dotnet format --verify-no-changes`).

---

## 2. Grupo 2 — Capa de Aplicación (`Ascenso.Plataforma.Application` + `Application.Tests`)

- [x] 2.1 Extender `PeriodoAcademicoDtos.cs` con:
  - `EstadoActivacionCalendarioDto` (`PeriodoAcademicoDto? PeriodoVigenteActual`, `PeriodoAcademicoDto? SiguientePeriodoProgramado`, `bool RequiereAlertaPreventiva`, `int DiasTranscurridosDesdeFechaInicio`, `DateOnly FechaReferenciaServidor`).
  - `ResultadoActivacionPeriodoDto` (`PeriodoAcademicoDto PeriodoActivado`, `PeriodoAcademicoDto? PeriodoFinalizado`).
- [x] 2.2 Extender `PeriodoAcademicoEventosPayloads.cs` y `CalendarioAplicacionHelper.cs`:
  - `PeriodoAcademicoActivadoPayload` (`PeriodoEntranteId`, `CodigoEntrante`, `NombreEntrante`, `OrdenSecuenciaEntrante`, `PeriodoSalienteId`, `CodigoSaliente`, `ActorId`, `FechaUtc`, `VersionEntrante` y `CrearSobreIntegracion` con acción `REGISTRAR_AUDITORIA_PERIODO_ACTIVADO`).
  - `CalendarioAplicacionHelper.PublicarActivadoPostCommitAsync(...)` con acción de auditoría `PERIODO_ACADEMICO_ACTIVADO` y tolerancia a fallos post-commit en `IRegistradorFalloAuditoria`.
- [x] 2.3 Crear consulta `ObtenerEstadoActivacionCalendarioQuery` y `ObtenerEstadoActivacionCalendarioQueryHandler` en `Ascenso.Plataforma.Application/Calendario/Consultas/ObtenerEstadoActivacionCalendario/`:
  - Carga todos los periodos vía `IPeriodoAcademicoRepository.ListarAsync(null, ct)`.
  - Evalúa `PoliticaActivacionCalendario.DeterminarSiguienteProgramadoElegible(...)` y `CalcularAlertaPreventiva(...)` con `RelojCalendarioInstitucional.ObtenerFechaLocalCaracas(_timeProvider.GetUtcNow())` sin mutar ningún estado.
- [x] 2.4 Crear comando `ActivarPeriodoAcademicoCommand`, `ActivarPeriodoAcademicoCommandValidator` y `ActivarPeriodoAcademicoCommandHandler` en `Ascenso.Plataforma.Application/Calendario/Comandos/ActivarPeriodoAcademico/`:
  - Comando: `(Guid PeriodoAcademicoId, bool ConfirmacionExplicita, int VersionEntrante, int? VersionSaliente)`.
  - Prioridad estricta de validaciones:
    1. Usuario autenticado (`ObtenerUsuarioIdRequerido()`).
    2. Si `!command.ConfirmacionExplicita` → lanzar `ConfirmacionActivacionPeriodoRequeridaException` (`400 CONFIRMACION_ACTIVACION_REQUERIDA`).
    3. Validator: `PeriodoAcademicoId != Empty`, `VersionEntrante >= 1`, y si `VersionSaliente.HasValue`, `VersionSaliente.Value >= 1`.
    4. Dentro de `await _unitOfWork.EjecutarEnTransaccionAsync(...)`:
       - Cargar `objetivo = await _periodoRepository.ObtenerPorIdAsync(command.PeriodoAcademicoId, token)` (`404 PERIODO_ACADEMICO_NO_ENCONTRADO` si es `null`).
       - Cargar catálogo completo `todos = await _periodoRepository.ListarAsync(null, token)` y ejecutar `PoliticaActivacionCalendario.ValidarActivacionSecuencial(objetivo, todos)` (`409 TRANSICION_INVALIDA` si es `FINALIZADO`, `VIGENTE` o salta secuencia — **antes** de evaluar versiones).
       - Si existe vigente saliente, cargar la instancia rastreada `saliente = await _periodoRepository.ObtenerPorIdAsync(vigenteSaliente.Id, token)` y verificar `command.VersionSaliente.HasValue && saliente.Version == command.VersionSaliente.Value` (en caso contrario lanzar `ExcepcionConflictoConcurrencia` `409 CONCURRENCY_CONFLICT`).
       - Si no existe vigente saliente y `command.VersionSaliente.HasValue`, lanzar `ExcepcionConflictoConcurrencia`.
       - Verificar `objetivo.Version == command.VersionEntrante` (`409 CONCURRENCY_CONFLICT` si difiere).
       - Si `saliente is not null`: `saliente.MarcarComoFinalizado(ahoraUtc, actorId)` y **primer** `await _unitOfWork.GuardarCambiosAsync(token)`.
       - `objetivo.MarcarComoVigente(ahoraUtc, actorId)` y **segundo** `await _unitOfWork.GuardarCambiosAsync(token)`.
    5. Construir `PeriodoAcademicoActivadoEvento` y difundir post-commit tolerante a fallos hacia `IPublicadorAuditoria` e `IPublicadorEventosPlataforma`.
- [x] 2.5 Registrar `ObtenerEstadoActivacionCalendarioQueryHandler` y `ActivarPeriodoAcademicoCommandHandler` en `Ascenso.Plataforma.Application/DependencyInjection.cs` y actualizar los spies de `IPublicadorEventosPlataforma` en `Application.Tests`.
- [x] 2.6 Escribir pruebas unitarias de aplicación en `tests/Ascenso.Plataforma.Application.Tests/Calendario/`:
  - `ActivarPeriodoAcademicoCommandHandlerTests.cs`: transición atómica cerrando saliente y activando entrante (verificando orden de 2 guardados dentro de la transacción y difusión de eventos), activación inicial sin saliente, rechazo `400 CONFIRMACION_ACTIVACION_REQUERIDA`, rechazo `404`, rechazo `409 TRANSICION_INVALIDA` (en `FINALIZADO`, en `VIGENTE`, en salto de secuencia, y prioridad de `TRANSICION_INVALIDA` sobre `VersionEntrante` obsoleta), rechazo `409 CONCURRENCY_CONFLICT` (por `VersionEntrante` obsoleta, por `VersionSaliente` obsoleta o faltante cuando hay vigente) y tolerancia a fallos post-commit de auditoría y bus.
  - `ObtenerEstadoActivacionCalendarioQueryHandlerTests.cs`: alerta activa en/después de `fechaInicio`, sin alerta un día antes, caso sin periodos `PROGRAMADO` pendientes y garantía de cero escrituras en `UnitOfWork`.
- [x] 2.7 Ejecutar compuerta del Grupo 2 (`Application.Tests` en `Release --warnaserror` y `dotnet format --verify-no-changes`).

---

## 3. Grupo 3 — Capa de Infraestructura (`Ascenso.Plataforma.Infrastructure` + PostgreSQL 17 y MassTransit)

- [x] 3.1 Actualizar `InicializadorSemillaRbac.cs` para que, además de insertar permisos y roles nuevos, cargue con tracking los roles de sistema ya existentes (`EsSistema == true`) junto con sus `Permisos` y llame `rolExistente.AsegurarPermisoSemilla(...)` para cualquier permiso oficial asignado en `CatalogoRbacSistema` que aún no tenga vinculado, guardando cambios solo si hubo adiciones.
- [x] 3.2 Implementar `PublicarPeriodoAcademicoActivadoAsync` en `PublicadorEventosPlataformaMassTransit.cs` (con `[LoggerMessage]`) y en `PublicadorEventosPlataformaSinOperacion.cs`.
- [x] 3.3 Ampliar pruebas de integración de infraestructura:
  - En `CalendarioAcademicoPostgreSqlTests.cs`: probar transición atómica real en PostgreSQL 17 (incluyendo el caso crítico donde `entrante.Id < saliente.Id` para demostrar que los 2 flushes en `EjecutarEnTransaccionAsync` no colisionan con `ux_periodos_academicos_unico_actual`), probar siembra idempotente de `calendario:activar_periodo` sobre un rol `DIRECCION` previamente sembrado sin ese permiso, y probar activación concurrente real con 2 ámbitos paralelos verificando que exactamente 1 triunfa y queda 1 solo periodo `VIGENTE`.
  - En `PublicadorEventosPlataformaMassTransitTests.cs`: probar publicación de `EventoIntegracion<PeriodoAcademicoActivadoPayload>`.
- [x] 3.4 Ejecutar compuerta del Grupo 3 (`dotnet build -c Release --warnaserror`, `ArchitectureTests`, `CalendarioAcademicoPostgreSqlTests` y `PublicadorEventosPlataformaMassTransitTests`).

---

## 4. Grupo 4 — Capa API REST, OpenAPI, Documentación PBAC y CI Completo

- [x] 4.1 Agregar política PBAC `ActivacionPeriodoCalendario` (`PermisoCalendarioActivarPeriodo = "calendario:activar_periodo"`) en `PoliticasPermisosPlataforma.cs` y registrarla en `Program.cs`.
- [x] 4.2 Extender `PeriodosAcademicosController.cs`:
  - `GET estado-activacion` (`[Authorize(Policy = ActivacionPeriodoCalendario)]` + `[TypeFilter(typeof(FiltroSegundoFactorRequerido))]`) → `200 OK` (`EstadoActivacionCalendarioDto`).
  - `POST {periodoAcademicoId:guid}/activar` (`[Authorize(Policy = ActivacionPeriodoCalendario)]` + `[TypeFilter(typeof(FiltroSegundoFactorRequerido))]`) con `ActivarPeriodoAcademicoRequest(bool ConfirmacionExplicita, int VersionEntrante, int? VersionSaliente)` → `200 OK` (`ResultadoActivacionPeriodoDto`).
- [x] 4.3 Documentar `calendario:activar_periodo` en `docs/est_ndar_de_permisos_y_realm.md` §4 (bajo `ms-plt` y en la nota de client roles de `ascenso-permissions`).
- [x] 4.4 Auditar todas las fábricas de pruebas en `tests/Ascenso.Plataforma.IntegrationTests/` y ampliar pruebas HTTP y Swagger:
  - En `PeriodosAcademicosControllerTests.cs`: probar `GET /api/v1/periodos-academicos/estado-activacion` (con y sin alerta preventiva, sin mutar estado), `POST /api/v1/periodos-academicos/{id}/activar` (transición atómica completa verificando que `/internal/v1/periodos-academicos/actual` cambia al nuevo periodo mientras `/internal/v1/periodos-academicos/{idSaliente}` sigue respondiendo `200 OK` en `FINALIZADO`), activación inicial sin saliente, rechazos `400 CONFIRMACION_ACTIVACION_REQUERIDA`, `409 TRANSICION_INVALIDA` (sobre `FINALIZADO` y salto de secuencia), `409 CONCURRENCY_CONFLICT`, `403 Forbidden` para `COORDINADOR_PROGRAMA` (que tiene `calendario:gestionar` pero **no** `calendario:activar_periodo`) y `401 SEGUNDO_FACTOR_REQUERIDO` sin 2FA.
  - En `SwaggerApiTests.cs`: verificar presencia de `/api/v1/periodos-academicos/estado-activacion`, `/api/v1/periodos-academicos/{periodoAcademicoId}/activar`, `ActivarPeriodoAcademicoRequest`, `EstadoActivacionCalendarioDto` y `ResultadoActivacionPeriodoDto`.
- [x] 4.5 Ejecutar los 5 pasos exactos de `.github/workflows/ci-cd.yml` en `Release --warnaserror` + `git diff --check` + `openspec validate rf38-2-int1-msplt --strict`.

---

## Correcciones de Auditoría

- [x] A.1 Registrar `PeriodoAcademicoActivadoEvento` directamente en la raíz del agregado `PeriodoAcademico.MarcarComoVigente(...)` (validando consistencia entre `periodoSalienteId` y `codigoSaliente`) y leerlo desde `EventosDominio` en `ActivarPeriodoAcademicoCommandHandler`, agregando prueba dedicada en `PeriodoAcademicoDominioTests`.
- [x] A.2 Validar `usuarioActorId != Guid.Empty` y `fechaUtc != default` antes de mutar `Estado` y `EsActual` en `PeriodoAcademico.MarcarComoVigente` y `MarcarComoFinalizado` para impedir mutaciones parciales en memoria.
- [x] A.3 Ajustar `InicializadorSemillaRbac.SembrarAsync` para propagar a roles `EsSistema` ya persistidos únicamente permisos recién incorporados al catálogo (`permisosNuevos`), preservando revocaciones configurables de HU 37.1 en reinicios posteriores, y cubrirlo en `RbacPostgreSqlTests`.
- [x] A.4 Alinear pruebas nuevas al 100% con `docs/est_ndar_de_testing_net_ddd_hexagonal .md`: eliminar `if`/`try-catch` en `CalendarioAcademicoPostgreSqlTests` mediante `Record.ExceptionAsync`, fijar literales exactos en `Assert` y cubrir borde `OrdenSecuencia < Vigente.OrdenSecuencia` + prioridad de `401` sobre `400 CONFIRMACION_ACTIVACION_REQUERIDA` y `400 CONFIRMACION_ACTIVACION_REQUERIDA` sobre `ValidationException`.
