# Tareas de Implementación: HU 4.3 (`rf4-3-int1-mspos`)

> **Regla operativa:** ejecutar estrictamente grupo por grupo. No tocar `ms-prg`, `ms-becas` ni módulos del Integrante 2. Seguir `docs/est_ndar_de_testing_net_ddd_hexagonal .md` y `.agents/rules/ms-postulaciones-verificacion-y-ci.md`.

---

## 1. Dominio: `HistorialEstadoPostulacion`, excepciones, anulación en `VerificacionElegibilidad`/`Postulacion`, evento y pruebas puras

- [x] 1.1 **Crear excepciones de dominio de HU 4.3 en `Domain/Excepciones/`:**
  - `TransicionPostulacionInvalidaException.cs`: hereda de `DomainException`, código `"TRANSICION_INVALIDA"`, `estadoHttp = 409`.
  - `ConflictoInteresAnulacionElegibilidadException.cs`: hereda de `ExcepcionReglaNegocio`, código `"CONFLICTO_INTERES_ANULACION_ELEGIBILIDAD"`, `estadoHttp = 403`.
  - `ProgramaNoAutorizadoAnulacionException.cs`: hereda de `ExcepcionReglaNegocio`, código `"PROGRAMA_NO_AUTORIZADO"`, `estadoHttp = 403`.
  - `SegundoFactorRequeridoException.cs`: hereda de `DomainException`, código `"SEGUNDO_FACTOR_REQUERIDO"`, `estadoHttp = 401`.

- [x] 1.2 **Crear entidad inmutable `HistorialEstadoPostulacion` (`Domain/Postulaciones/Entidades/HistorialEstadoPostulacion.cs`):**
  - Hereda de `EntidadInmutable` (`Id` UUIDv7, `FechaCreacion`, `UsuarioAutorId`, `CorrelacionId = postulacionId`).
  - Propiedades con `private set`: `Guid PostulacionId`, `EstadoPostulacion EstadoAnterior`, `EstadoPostulacion EstadoNuevo`, `string Motivo`, `DateTimeOffset FechaCambio => FechaCreacion`.
  - Constructor privado sin parámetros para EF Core + método fábrica `internal static HistorialEstadoPostulacion Crear(Guid postulacionId, EstadoPostulacion estadoAnterior, EstadoPostulacion estadoNuevo, string motivo, Guid usuarioActorId, DateTimeOffset fechaCambio)`.

- [x] 1.3 **Crear evento de dominio `ElegibilidadAnuladaPorExcepcionEvento` y extender `IPublicadorEventosPostulacion`:**
  - Crear `Domain/Postulaciones/Eventos/ElegibilidadAnuladaPorExcepcionEvento.cs` (hereda de `EventoDominio` con `EventId` UUIDv7): `PostulacionId`, `CodigoPostulacion`, `PostulanteId`, `ConvocatoriaId`, `VerificacionElegibilidadId`, `CoordinadorAnuladorId`, `JustificacionAnulacion`, `EstadoResultante`, `UrlAccion`, `VersionAgregado`, `FechaAnulacion`.
  - En `Domain/Interfaces/IPublicadorEventosPostulacion.cs`, agregar `Task PublicarElegibilidadAnuladaPorExcepcionAsync(ElegibilidadAnuladaPorExcepcionEvento evento, CancellationToken cancellationToken = default);`.

- [x] 1.4 **Agregar `AnularPorCoordinador` en `VerificacionElegibilidad` y `AnularElegibilidad` + `HistorialEstados` en `Postulacion`:**
  - En `Domain/Postulaciones/Entidades/VerificacionElegibilidad.cs`:
    - Constante `public const int LongitudMinimaJustificacionAnulacion = 10;`.
    - Método `internal void AnularPorCoordinador(Guid coordinadorId, string justificacion, DateTimeOffset fechaAnulacion)`:
      - Si `EsElegible` o `AnuladaPorCoordinador`, lanzar `TransicionPostulacionInvalidaException`.
      - Validar `coordinadorId != Guid.Empty` y `justificacion.Trim().Length >= LongitudMinimaJustificacionAnulacion`.
      - Asignar `AnuladaPorCoordinador = true`, `CoordinadorAnuladorId = coordinadorId`, `JustificacionAnulacion = justificacionLimpia`, `FechaAnulacion = fechaAnulacion.ToUniversalTime()`.
  - En `Domain/Postulaciones/Agregados/Postulacion.cs`:
    - Campo `private readonly List<HistorialEstadoPostulacion> _historialEstados = [];` y propiedad `public IReadOnlyCollection<HistorialEstadoPostulacion> HistorialEstados => _historialEstados.AsReadOnly();`.
    - Método `public VerificacionElegibilidad AnularElegibilidad(string justificacion, bool requiereRevisionDocumentalPrevia, Guid actorId, DateTimeOffset ahora)`:
      - Validar `actorId != Guid.Empty`.
      - Si `Estado != EstadoPostulacion.NoElegible || CausaNoElegibilidad != Enums.CausaNoElegibilidad.ReglaElegibilidad`, lanzar `TransicionPostulacionInvalidaException("Solo es posible anular la elegibilidad de postulaciones en estado NO_ELEGIBLE por causa REGLA_ELEGIBILIDAD.")`.
      - Obtener `verificacion = UltimaVerificacionElegibilidad` (si `null` o `verificacion.AnuladaPorCoordinador`, lanzar `TransicionPostulacionInvalidaException`).
      - Llamar `verificacion.AnularPorCoordinador(actorId, justificacion, ahoraUtc)`.
      - Transicionar `NO_ELEGIBLE → EN_VERIFICACION`: `Estado = EstadoPostulacion.EnVerificacion`, `EstadoElegibilidadAutomatica = EstadoElegibilidadAutomatica.AnuladaPorExcepcion`, `CausaNoElegibilidad = null`, agregar entrada a `_historialEstados` (`NO_ELEGIBLE -> EN_VERIFICACION`, motivo = justificación limpia), llamar `ActualizarAuditoria(actorId, ahoraUtc)`.
      - Si `!requiereRevisionDocumentalPrevia`: transicionar `EN_VERIFICACION → EN_EVALUACION`, agregar segunda entrada a `_historialEstados` (`EN_VERIFICACION -> EN_EVALUACION`), registrar `PostulacionElegibleParaEvaluacionEvento`.
      - Registrar `ElegibilidadAnuladaPorExcepcionEvento` con `EstadoResultante = Estado`, `UrlAccion = $"/postulaciones/{Id}/verificacion-elegibilidad"`, `VersionAgregado = Version`.
      - Retornar `verificacion`.

- [x] 1.5 **Crear pruebas unitarias de dominio (`Domain.Tests/Postulaciones/AnulacionElegibilidadTests.cs`) y ejecutar `Domain.Tests`:**
  - Anulación válida con `requiereRevisionDocumentalPrevia = true` -> `EN_VERIFICACION`, `EstadoElegibilidadAutomatica = AnuladaPorExcepcion`, `CausaNoElegibilidad = null`, `AnuladaPorCoordinador = true` con autor/fecha/justificación, 1 entrada en `HistorialEstados` (`NO_ELEGIBLE -> EN_VERIFICACION`), `ElegibilidadAnuladaPorExcepcionEvento` emitido, sin `PostulacionElegibleParaEvaluacionEvento`, y permite luego `AprobarDocumento` hacia `EN_EVALUACION`.
  - Anulación válida con `requiereRevisionDocumentalPrevia = false` -> `EN_EVALUACION`, 2 entradas en `HistorialEstados` (`NO_ELEGIBLE -> EN_VERIFICACION` y `EN_VERIFICACION -> EN_EVALUACION`), emite `ElegibilidadAnuladaPorExcepcionEvento` y `PostulacionElegibleParaEvaluacionEvento`.
  - Anulación cuando `CausaNoElegibilidad == DocumentacionNoSubsanada` -> lanza `TransicionPostulacionInvalidaException` (`409 TRANSICION_INVALIDA`).
  - Anulación cuando `Estado == EnVerificacion` (o `EnEvaluacion`) -> lanza `TransicionPostulacionInvalidaException` (`409 TRANSICION_INVALIDA`).
  - Anulación con justificación `< 10` caracteres -> lanza `ArgumentException`.
  - Re-anulación de una verificación ya anulada -> lanza `TransicionPostulacionInvalidaException`.
  - Ejecutar: `dotnet test Apps\services\ms-postulaciones\tests\Ascenso.Postulaciones.Domain.Tests\Ascenso.Postulaciones.Domain.Tests.csproj --configuration Release /p:TreatWarningsAsErrors=true`.

---

## 2. Aplicación: `AnularElegibilidadCommand`, payload de integración, `PuedeAnularElegibilidad`, auditoría y pruebas

- [x] 2.1 **Agregar constante de auditoría, `HistorialEstadoPostulacionDto` y `PuedeAnularElegibilidad` en DTOs:**
  - En `Application/Auditoria/Eventos/EventoAuditoriaRevisionDocumental.cs`, agregar `public const string AccionElegibilidadAnuladaPorExcepcion = "ELEGIBILIDAD_ANULADA_POR_EXCEPCION";`.
  - En `Application/Postulaciones/DTOs/PostulacionDtos.cs`:
    - Agregar `HistorialEstadoPostulacionDto(Guid Id, string EstadoAnterior, string EstadoNuevo, string Motivo, Guid UsuarioActorId, DateTimeOffset FechaCambio)`.
    - Agregar `bool PuedeAnularElegibilidad = false` al final de `VerificacionElegibilidadDto`.
    - Agregar `IReadOnlyList<HistorialEstadoPostulacionDto>? HistorialEstados = null` al final de `PostulacionDto` (o colección no nula por defecto `[]` en mapeador).
  - En `Application/Postulaciones/DTOs/PostulacionMapeador.cs`:
    - Agregar `ADto(this HistorialEstadoPostulacion)` y poblar `HistorialEstados` en `Postulacion.ADto(...)`.
    - Agregar parámetro opcional `bool puedeAnularElegibilidad = false` a `VerificacionElegibilidad.ADto(Postulacion, bool puedeAnularElegibilidad = false)`.

- [x] 2.2 **Crear `ElegibilidadAnuladaPorExcepcionPayload` (`Application/IntegracionEventos/ElegibilidadAnuladaPorExcepcionPayload.cs`):**
  - Propiedades JSON camelCase: `postulacionId`, `codigoPostulacion`, `postulanteId`, `convocatoriaId`, `verificacionElegibilidadId`, `coordinadorAnuladorId`, `justificacionAnulacion`, `estadoResultante`, `urlAccion`, `fechaAnulacionUtc`.
  - Método estático `CrearSobreIntegracion(ElegibilidadAnuladaPorExcepcionEvento evento)` devolviendo `EventoIntegracion<ElegibilidadAnuladaPorExcepcionPayload>` con `Producer = "ms-postulaciones"` y `AccionEsperada = "NOTIFICAR_ELEGIBILIDAD_ANULADA_POR_EXCEPCION"`.

- [x] 2.3 **Actualizar `ObtenerVerificacionElegibilidadQuery` y `ObtenerVerificacionElegibilidadQueryHandler` para calcular `PuedeAnularElegibilidad` (Criterio 1):**
  - En `ObtenerVerificacionElegibilidadQuery`: agregar `bool PuedeEvaluarAnulacion = false` (pasado como `true` desde el controller cuando el usuario es `COORDINADOR_PROGRAMA` o `DIRECCION`).
  - En `ObtenerVerificacionElegibilidadQueryHandler`: inyectar `IVerificadorConflictoInteresDecisor` y calcular `puedeAnularElegibilidad`:
    - `query.PuedeEvaluarAnulacion && postulacion.Estado == EstadoPostulacion.NoElegible && postulacion.CausaNoElegibilidad == CausaNoElegibilidad.ReglaElegibilidad && !verificacion.AnuladaPorCoordinador && !await _verificadorConflicto.TieneConflictoEnPostulacionesAsync(postulacion.ConvocatoriaId, usuarioId, [postulacion.Id], cancellationToken)`.
  - Pasar `puedeAnularElegibilidad` a `verificacion.ADto(postulacion, puedeAnularElegibilidad)`.

- [x] 2.4 **Crear caso de uso `AnularElegibilidad` (`Application/Postulaciones/Comandos/AnularElegibilidad/`) y registrar en DI:**
  - `AnularElegibilidadCommand(Guid PostulacionId, string Justificacion, int? VersionEsperada = null, bool EsDireccion = false, IReadOnlyCollection<Guid>? ProgramasAutorizados = null)`.
  - `AnularElegibilidadCommandValidator`:
    - `PostulacionId` no vacío.
    - `Justificacion`: `NotEmpty()` + `Must(j => !string.IsNullOrWhiteSpace(j) && j.Trim().Length >= 10)` con `.WithErrorCode("JUSTIFICACION_REQUERIDA")` (así `ManejadorExcepcionesDominio` responde `400` con `"codigo": "JUSTIFICACION_REQUERIDA"`!).
  - `AnularElegibilidadCommandHandler`:
    1. Validar comando con FluentValidation.
    2. Obtener `actorId = _usuarioActual.ObtenerUsuarioIdRequerido()`.
    3. Cargar `postulacion = await _postulacionRepository.ObtenerParaActualizarPorIdAsync(command.PostulacionId, cancellationToken) ?? throw new PostulacionNoEncontradaException();`.
    4. Si `!command.EsDireccion && command.ProgramasAutorizados is { Count: > 0 } && !command.ProgramasAutorizados.Contains(postulacion.ProgramaBecaId)` -> lanzar `ProgramaNoAutorizadoAnulacionException` (`403 PROGRAMA_NO_AUTORIZADO`).
    5. Si `command.VersionEsperada.HasValue && postulacion.Version != command.VersionEsperada.Value` -> lanzar `ExcepcionConflictoConcurrencia("La postulación fue modificada concurrentemente por otra operación.", "CONCURRENCY_CONFLICT")`.
    6. Consultar conflicto de interés (`_verificadorConflicto.TieneConflictoEnPostulacionesAsync(postulacion.ConvocatoriaId, actorId, [postulacion.Id], cancellationToken)`) -> si `true`, lanzar `ConflictoInteresAnulacionElegibilidadException` (`403`).
    7. Consultar `convocatoria = await _convocatoriasClient.ObtenerPorIdAsync(postulacion.ConvocatoriaId, cancellationToken)` (fail-closed `503 DependenciaNoDisponibleException` si `null` o error).
    8. Ejecutar `postulacion.AnularElegibilidad(command.Justificacion, convocatoria.RequiereRevisionDocumentalPrevia, actorId, ahora)`.
    9. Ejecutar `await _unitOfWork.GuardarCambiosAsync(cancellationToken)`; si lanza `ExcepcionConflictoConcurrencia`, relanzar con código `"CONCURRENCY_CONFLICT"` (`409`).
    10. Post-commit (best-effort): publicar auditoría `EventoAuditoriaRevisionDocumental` (`AccionElegibilidadAnuladaPorExcepcion`), `ElegibilidadAnuladaPorExcepcionEvento` y, si avanzó a `EN_EVALUACION`, `PostulacionElegibleParaEvaluacionEvento`.
    11. Retornar `postulacion.ADto(ahora)`.
  - Registrar `AnularElegibilidadCommandHandler` en `Application/DependencyInjection.cs` (orden alfabético de `using`) y verificar resolución en `InyeccionDependenciasTests.cs`.

- [x] 2.5 **Crear y actualizar pruebas unitarias en `Application.Tests`:**
  - Actualizar `ValidacionElegibilidadApplicationTests.cs` inyectando `IVerificadorConflictoInteresDecisor` en `ObtenerVerificacionElegibilidadQueryHandler` y probando `PuedeAnularElegibilidad` (`true` para coordinador sin conflicto en `NO_ELEGIBLE`/`REGLA_ELEGIBILIDAD`, `false` si tiene conflicto o si ya está `EN_VERIFICACION`).
  - Crear `tests/Ascenso.Postulaciones.Application.Tests/Postulaciones/AnulacionElegibilidadApplicationTests.cs`:
    - Justificación vacía o `< 10` caracteres -> `ValidationException` con `ErrorCode == "JUSTIFICACION_REQUERIDA"`.
    - Conflicto de interés declarado -> `ConflictoInteresAnulacionElegibilidadException` (`403`).
    - Causa `DOCUMENTACION_NO_SUBSANADA` -> `TransicionPostulacionInvalidaException` (`409 TRANSICION_INVALIDA`).
    - Coordinador fuera de alcance `ProgramasAutorizados` -> `ProgramaNoAutorizadoAnulacionException` (`403`); `EsDireccion = true` permitido.
    - `VersionEsperada` desactualizada o `ExcepcionConflictoConcurrencia` en `UnitOfWork` -> `409 CONCURRENCY_CONFLICT`.
    - Anulación válida con `RequiereRevisionDocumentalPrevia = true` -> `EN_VERIFICACION`, `HistorialEstados` con 1 entrada, auditoría + `ElegibilidadAnuladaPorExcepcionEvento`.
    - Anulación válida con `RequiereRevisionDocumentalPrevia = false` -> `EN_EVALUACION`, `HistorialEstados` con 2 entradas, publica `ElegibilidadAnuladaPorExcepcionEvento` y `PostulacionElegibleParaEvaluacionEvento`.
  - Ejecutar: `dotnet test Apps\services\ms-postulaciones\tests\Ascenso.Postulaciones.Application.Tests\Ascenso.Postulaciones.Application.Tests.csproj --configuration Release /p:TreatWarningsAsErrors=true`.

---

## 3. Infraestructura: persistencia PostgreSQL de `HistorialEstadoPostulacion`, migración, MassTransit y pruebas reales

- [x] 3.1 **Configurar EF Core para `HistorialEstadoPostulacion`:**
  - Crear `Infrastructure/Persistence/Configuraciones/HistorialEstadoPostulacionConfiguracion.cs`:
    - Tabla `historial_estados_postulacion`, PK `pk_historial_estados_postulacion`, `CHECK` constraints sobre `estado_anterior` y `estado_nuevo` contra los 7 estados oficiales del PRD.
    - Columnas: `id` (`uuid`, `ValueGeneratedNever`), `postulacion_id` (`uuid`), `estado_anterior` (`varchar(30)`), `estado_nuevo` (`varchar(30)`), `motivo` (`varchar(1000)`), `usuario_actor_id` (`uuid`), `correlacion_id` (`uuid`), `fecha_cambio` (`timestamptz`, mapeada a `FechaCreacion`).
    - Índice compuesto `(postulacion_id, fecha_cambio)`.
  - En `PostulacionConfiguracion.cs`, agregar `HasMany(p => p.HistorialEstados).WithOne().HasForeignKey(h => h.PostulacionId).HasConstraintName("fk_historial_estados_postulacion_postulaciones").OnDelete(DeleteBehavior.Cascade)` con backing field `_historialEstados`.
  - En `PostulacionesDbContext.cs`, agregar `public DbSet<HistorialEstadoPostulacion> HistorialEstadosPostulacion => Set<HistorialEstadoPostulacion>();`.
  - En `PostulacionRepository.cs`, agregar `.Include(p => p.HistorialEstados)` en `ObtenerPorIdAsync`, `ObtenerParaActualizarPorIdAsync`, `ObtenerPorPostulanteYConvocatoriaAsync` y `ListarPorPostulanteAsync`.

- [x] 3.2 **Actualizar `PublicadorEventosPostulacionMassTransit.cs` y `PublicadorEventosPostulacionSinOperacion.cs`:**
  - Implementar `PublicarElegibilidadAnuladaPorExcepcionAsync` en ambos publicadores (en MassTransit publicando `ElegibilidadAnuladaPorExcepcionPayload.CrearSobreIntegracion(evento)`).

- [x] 3.3 **Generar migración EF Core `HistorialEstadoPostulacionAnulacion` y limpiar advertencias:**
  - Ejecutar `dotnet ef migrations add HistorialEstadoPostulacionAnulacion --project Apps\services\ms-postulaciones\Ascenso.Postulaciones.Infrastructure\Ascenso.Postulaciones.Infrastructure.csproj --startup-project Apps\services\ms-postulaciones\Ascenso.Postulaciones.Api\Ascenso.Postulaciones.Api.csproj --output-dir Persistence\Migrations`.
  - Limpiar `IDE0161`, `IDE0005` y `CA1861` en la migración generada.
  - Compilar en `Release /p:TreatWarningsAsErrors=true`.

- [x] 3.4 **Crear pruebas de integración en PostgreSQL real y MassTransit:**
  - En `tests/Ascenso.Postulaciones.IntegrationTests/Persistencia/VerificacionElegibilidadPostgreSqlTests.cs` (o `AnulacionElegibilidadPostgreSqlTests.cs`):
    - Persistencia atómica de anulación en PostgreSQL (`anulada_por_coordinador = true`, `coordinador_anulador_id`, `justificacion_anulacion`, `fecha_anulacion`, estado `EN_VERIFICACION`, fila en `historial_estados_postulacion`) y lectura completa posterior.
    - Concurrencia optimista real en PostgreSQL: dos contextos cargan la misma postulación en `NO_ELEGIBLE` y ambos intentan anularla; el primero guarda y el segundo lanza `ExcepcionConflictoConcurrencia`.
  - En `tests/Ascenso.Postulaciones.IntegrationTests/Mensajeria/PublicadorEventosPostulacionMassTransitTests.cs`:
    - Agregar prueba para `PublicarElegibilidadAnuladaPorExcepcionAsync` verificando el sobre `EventoIntegracion<ElegibilidadAnuladaPorExcepcionPayload>` publicado en memoria.
  - Ejecutar dichas pruebas en `Release`.

---

## 4. API, OpenAPI, auditoría de TODAS las fábricas de prueba y verificación integral

- [x] 4.1 **Agregar política de autorización, opción 2FA y endpoint `POST /api/v1/postulaciones/{postulacionId:guid}/anular-elegibilidad`:**
  - Crear `Ascenso.Postulaciones.Api/Seguridad/PoliticasAutorizacionElegibilidad.cs` con constante `AnulacionElegibilidad = "AnulacionElegibilidad"` y clase `OpcionesSeguridadElegibilidad` (`Seccion = "Seguridad"`, `Validar2FaEnAnulacion = false`).
  - Registrar política `AnulacionElegibilidad` (`COORDINADOR_PROGRAMA` o `DIRECCION`) y `OpcionesSeguridadElegibilidad` en `Ascenso.Postulaciones.Api/Program.cs`.
  - En `Ascenso.Postulaciones.Api/Controllers/v1/PostulacionesController.cs`:
    - Inyectar `AnularElegibilidadCommandHandler` y `OpcionesSeguridadElegibilidad`.
    - Agregar request `AnularElegibilidadRequest(string Justificacion, int? VersionEsperada = null)`.
    - En `ObtenerVerificacionElegibilidad`: pasar `PuedeEvaluarAnulacion = User.IsInRole(RolCoordinadorPrograma) || User.IsInRole(RolDireccion)`.
    - Exponer `POST /api/v1/postulaciones/{postulacionId:guid}/anular-elegibilidad` con `[Authorize(Policy = PoliticasAutorizacionElegibilidad.AnulacionElegibilidad)]` y `[ProducesResponseType]` para `200`, `400`, `401`, `403`, `404`, `409`, `503`.
    - Si `_opcionesSeguridad.Validar2FaEnAnulacion` es `true`, validar claim `amr` (`otp`/`totp`/`mfa`) o `acr` (`2fa`/`aal2`/`urn:ascenso:loa:2fa`), lanzando `SegundoFactorRequeridoException` (`401 SEGUNDO_FACTOR_REQUERIDO`) si falta.
    - Extraer claims `programa_ids` del JWT (soportando múltiples claims o valores separados por coma) y pasar `EsDireccion` + `ProgramasAutorizados` al comando.

- [x] 4.2 **Auditar TODAS las fábricas de pruebas de integración (regla `.agents/rules/ms-postulaciones-verificacion-y-ci.md`):**
  - Revisar los 18 archivos con `WebApplicationFactory<Program>`, `IClassFixture<WebApplicationFactory<Program>>`, `ConfigureTestServices` y `WithWebHostBuilder` para confirmar que todos resuelven `AnularElegibilidadCommandHandler`, `ObtenerVerificacionElegibilidadQueryHandler` (`IVerificadorConflictoInteresDecisor`) y `OpcionesSeguridadElegibilidad` sin errores.

- [x] 4.3 **Agregar pruebas HTTP y aserciones OpenAPI:**
  - En `tests/Ascenso.Postulaciones.IntegrationTests/Controllers/PostulacionesControllerTests.cs`:
    - `GET .../verificacion-elegibilidad` como coordinador sin conflicto -> `PuedeAnularElegibilidad = true`; con conflicto -> `PuedeAnularElegibilidad = false`.
    - `POST .../anular-elegibilidad` con justificación `< 10` caracteres -> `400 JUSTIFICACION_REQUERIDA`.
    - `POST .../anular-elegibilidad` con conflicto de interés -> `403 CONFLICTO_INTERES_ANULACION_ELEGIBILIDAD`.
    - `POST .../anular-elegibilidad` sobre `DOCUMENTACION_NO_SUBSANADA` -> `409 TRANSICION_INVALIDA`.
    - `POST .../anular-elegibilidad` con versión desactualizada -> `409 CONCURRENCY_CONFLICT`.
    - `POST .../anular-elegibilidad` válido como coordinador (con `programa_ids` válido) -> `200 OK`, `EN_VERIFICACION`, `VerificacionElegibilidad.AnuladaPorCoordinador = true`, `HistorialEstados` con 1 registro, evento publicado; y prueba con `programa_ids` de otro programa -> `403 PROGRAMA_NO_AUTORIZADO`.
    - `POST .../anular-elegibilidad` como `DIRECCION` (delegado) -> `200 OK`.
    - `POST .../anular-elegibilidad` con `Seguridad:Validar2FaEnAnulacion = true` sin claim 2FA -> `401 SEGUNDO_FACTOR_REQUERIDO`; con `amr=otp` -> `200 OK`.
  - En `tests/Ascenso.Postulaciones.IntegrationTests/Controllers/SwaggerApiTests.cs`:
    - Verificar `/api/v1/postulaciones/{postulacionId}/anular-elegibilidad` (`post` -> `"200"`, `["200", "400", "401", "403", "404", "409", "503"]`, `"PostulacionDto"`) y esquemas `AnularElegibilidadRequest` e `HistorialEstadoPostulacionDto`.

- [x] 4.4 **Verificación integral final (CI local):**
  - Ejecutar `dotnet restore Apps\services\ms-postulaciones\Ascenso.Postulaciones.sln --locked-mode`.
  - Ejecutar `dotnet format` solo sobre archivos `.cs` modificados/nuevos y confirmar `--verify-no-changes --no-restore` (`EXIT=0`).
  - Ejecutar `dotnet build Apps\services\ms-postulaciones\Ascenso.Postulaciones.sln --no-restore --configuration Release /p:TreatWarningsAsErrors=true` (0 advertencias, 0 errores).
  - Ejecutar **toda** la suite en `Release --no-build` con `Mensajeria__Habilitada="false"` y Docker activo (`ArchitectureTests`, `Domain.Tests`, `Application.Tests`, `IntegrationTests` -> 0 fallos, 0 omitidas).
  - Ejecutar `openspec validate rf4-3-int1-mspos --strict`.
