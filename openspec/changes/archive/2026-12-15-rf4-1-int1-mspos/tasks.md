# Tasks — HU 4.1: Validación Automática de Reglas Básicas de Elegibilidad (`RF-04`)

> **Reglas globales obligatorias para todas las tareas:**
> - Todas las rutas de código son relativas a `Apps/services/ms-postulaciones/`.
> - Usar siempre *file-scoped namespaces* (`namespace X;`), nombres de dominio en español, sin setters públicos (`private set` o solo `get`), y directivas `using` ordenadas alfabéticamente (`System.*` primero, luego `Ascenso.*`, luego externos).
> - Todo método asíncrono recibe y propaga `CancellationToken cancellationToken = default`.
> - Compilación con `TreatWarningsAsErrors` (`--configuration Release --warnaserror`).
> - Pruebas alineadas al estándar AAA (`Metodo_Escenario_ResultadoEsperado`, una regla por prueba, `Fake` en memoria en `Application.Tests`, relojes deterministas `RelojFijo` / `FakeTimeProvider` sin usar `DateTimeOffset.UtcNow` ni `TimeProvider.System`).
> - **Opción A (Defensa en profundidad):** `EnviarPostulacionCommandHandler` conserva el bloqueo previo `422 DOBLE_BENEFICIO` de HU 3.3, y además `MotorElegibilidadBasica` evalúa y registra explícitamente la regla `NO_DOBLE_BENEFICIO` en `VerificacionElegibilidad`.
> - **Regla de fábricas DI:** Antes de cerrar el Grupo 4, revisar **todas** las fábricas de pruebas de integración según `.agents/rules/ms-postulaciones-verificacion-y-ci.md` y ejecutar la suite completa en `Release`.

---

## 1. Dominio: enums, `DetalleReglaEvaluada`, `VerificacionElegibilidad`, `FechaNacimiento` en `Postulante`, `MotorElegibilidadBasica` y eventos

- [x] 1.1 **Crear enums de elegibilidad en `Ascenso.Postulaciones.Domain/Enums/`:**
  - Crear `CodigoReglaElegibilidad.cs` con los 7 valores exactos: `UniversidadConvenioVigente`, `CarreraElegible`, `CondicionAcademica`, `PromedioMinimo`, `EdadRango`, `TopeIngresoFamiliar`, `NoDobleBeneficio` (que con `CodigoEnum.ACodigo()` producen `UNIVERSIDAD_CONVENIO_VIGENTE`, `CARRERA_ELEGIBLE`, `CONDICION_ACADEMICA`, `PROMEDIO_MINIMO`, `EDAD_RANGO`, `TOPE_INGRESO_FAMILIAR`, `NO_DOBLE_BENEFICIO`).
  - Crear `ResultadoElegibilidad.cs` con los 2 valores exactos: `Elegible`, `NoElegible`.

- [x] 1.2 **Agregar `FechaNacimiento` opcional a `Postulante` (`Ascenso.Postulaciones.Domain/Postulantes/Agregados/Postulante.cs`):**
  - Agregar propiedad `public DateOnly? FechaNacimiento { get; private set; }`.
  - Agregar parámetro opcional `DateOnly? fechaNacimiento = null` al final de `Postulante.Crear(...)` (y al constructor privado) para mantener 100% retrocompatibilidad con llamadas existentes. Validar que si `fechaNacimiento.HasValue`, no sea una fecha futura respecto a `fechaRegistro` en UTC-4 (si lo es, lanzar `DatosPersonalesInvalidosException`).
  - Agregar método `public int? CalcularEdadEn(DateTimeOffset fechaReferenciaUtc)` que convierte `fechaReferenciaUtc` a `UTC-4` (`TimeSpan.FromHours(-4)`), toma `DateOnly.FromDateTime(fechaLocal.DateTime)` y calcula años cumplidos exactos (restando 1 si el cumpleaños aún no ocurrió en ese año).

- [x] 1.3 **Crear Value Object `DetalleReglaEvaluada` (`Ascenso.Postulaciones.Domain/Postulaciones/ObjetosValor/DetalleReglaEvaluada.cs`):**
  - `public sealed record class DetalleReglaEvaluada : ValueObject` (constructor sin parámetros `private` para EF Core si se usa `OwnsMany`, y constructor público validado).
  - Propiedades inmutables: `CodigoReglaElegibilidad Codigo`, `bool Cumple`, `bool EsExcluyente`, `string ValorEsperado`, `string ValorObtenido`, `string Mensaje`.
  - Validar que `ValorEsperado`, `ValorObtenido` y `Mensaje` no sean nulos ni vacíos (recortar con `.Trim()`).

- [x] 1.4 **Crear entidad inmutable `VerificacionElegibilidad` (`Ascenso.Postulaciones.Domain/Postulaciones/Entidades/VerificacionElegibilidad.cs`):**
  - Hereda de `EntidadInmutable` (`Id`, `FechaCreacion` como fecha de verificación, `UsuarioAutorId`, `CorrelacionId = postulacionId`).
  - Backing field `private readonly List<DetalleReglaEvaluada> _reglasEvaluadas = [];` y propiedad `public IReadOnlyCollection<DetalleReglaEvaluada> ReglasEvaluadas => _reglasEvaluadas.AsReadOnly();`.
  - Propiedades: `Guid PostulacionId`, `DateTimeOffset FechaVerificacion` (o reutilizar `FechaCreacion` mapeada a `fecha_verificacion` — exponer propiedad `FechaVerificacion => FechaCreacion` para lectura clara), `ResultadoElegibilidad Resultado`, `bool EsElegible`, `string? MotivoNoElegibilidad`, y campos preparados para HU 4.3 (`bool AnuladaPorCoordinador`, `Guid? CoordinadorAnuladorId`, `string? JustificacionAnulacion`, `DateTimeOffset? FechaAnulacion`).
  - Método de fábrica `internal static VerificacionElegibilidad Crear(Guid postulacionId, IReadOnlyCollection<DetalleReglaEvaluada> reglasEvaluadas, Guid usuarioActorId, DateTimeOffset fechaVerificacion)`:
    - Valida que `reglasEvaluadas` no esté vacía.
    - Calcula `esElegible = !reglasEvaluadas.Any(r => r.EsExcluyente && !r.Cumple)`.
    - Calcula `resultado = esElegible ? ResultadoElegibilidad.Elegible : ResultadoElegibilidad.NoElegible`.
    - Construye `motivoNoElegibilidad` concatenando con `"; "` los mensajes de todas las reglas excluyentes incumplidas (o `null` si `esElegible == true`).

- [x] 1.5 **Crear eventos de dominio y extender puerto `IPublicadorEventosPostulacion`:**
  - Crear `Domain/Postulaciones/Eventos/PostulacionDictaminadaNoElegibleEvento.cs` (hereda de `EventoDominio`): `PostulacionId`, `CodigoPostulacion`, `PostulanteId`, `ConvocatoriaId`, `CausaNoElegibilidad`, `MotivoNoElegibilidad`, `FechaDictamen`.
  - Crear `Domain/Postulaciones/Eventos/PostulacionElegibleParaEvaluacionEvento.cs` (hereda de `EventoDominio`): `PostulacionId`, `CodigoPostulacion`, `PostulanteId`, `ConvocatoriaId`, `ProgramaBecaId`, `PeriodoAcademicoId`, `FechaTransicion`.
  - Extender `Domain/Interfaces/IPublicadorEventosPostulacion.cs` agregando:
    - `Task PublicarPostulacionDictaminadaNoElegibleAsync(PostulacionDictaminadaNoElegibleEvento evento, CancellationToken cancellationToken = default);`
    - `Task PublicarPostulacionElegibleParaEvaluacionAsync(PostulacionElegibleParaEvaluacionEvento evento, CancellationToken cancellationToken = default);`

- [x] 1.6 **Crear servicio de dominio `MotorElegibilidadBasica` (`Ascenso.Postulaciones.Domain/Postulaciones/Servicios/MotorElegibilidadBasica.cs`):**
  - Método estático `Evaluar(Guid postulacionId, Postulante postulante, ConvocatoriaInformacion convocatoria, UniversidadAliadaCatalogo universidad, ProgramaBecaPolitica politicaPrograma, IReadOnlyList<BecaActivaInformacion> becasActivas, Guid usuarioActorId, DateTimeOffset fechaVerificacion)` que retorna `VerificacionElegibilidad`.
  - Evaluar las 7 reglas (todas con `EsExcluyente = true`):
    1. `UniversidadConvenioVigente`: cumple si `universidad.Id == postulante.UniversidadAliadaId && universidad.Estado == EstadoUniversidadAliada.Activa && universidad.TieneConvenioVigente` y, si `convocatoria.CriteriosElegibilidad.UniversidadesPermitidasIds.Count > 0`, contiene `postulante.UniversidadAliadaId`.
    2. `CarreraElegible`: cumple si `universidad.Carreras.Any(c => c.Id == postulante.CarreraId && c.Activa)` y, si `convocatoria.CriteriosElegibilidad.CarrerasPermitidasIds.Count > 0`, contiene `postulante.CarreraId`.
    3. `CondicionAcademica`: cumple si `postulante.CondicionAcademica is CondicionAcademicaIngreso.Admitido or CondicionAcademicaIngreso.Matriculado`.
    4. `PromedioMinimo`: cumple si `postulante.PromedioActual.HasValue && postulante.PromedioActual.Value >= convocatoria.CriteriosElegibilidad.PromedioMinimo`.
    5. `EdadRango`: si `EdadMinima == 0 && EdadMaxima == 0` cumple automáticamente; si no, calcula `edad = postulante.CalcularEdadEn(fechaVerificacion)` y cumple si `edad.HasValue && edad.Value >= EdadMinima && (EdadMaxima == 0 || edad.Value <= EdadMaxima)`.
    6. `TopeIngresoFamiliar`: cumple si `postulante.IngresoFamiliarMensualTotal.HasValue && (convocatoria.CriteriosElegibilidad.TopeIngresoFamiliar <= 0 || postulante.IngresoFamiliarMensualTotal.Value <= convocatoria.CriteriosElegibilidad.TopeIngresoFamiliar)`.
    7. `NoDobleBeneficio`: invoca internamente `ValidadorNoDobleBeneficio.Validar(politicaPrograma, convocatoria.PeriodoAcademicoId, becasActivas)` dentro de un `try/catch (DobleBeneficioException ex)` para producir `Cumple = true` o `Cumple = false` con `Mensaje = ex.Message` (sin duplicar la lógica de DEC-05).

- [x] 1.7 **Integrar `VerificacionElegibilidad` en el agregado `Postulacion` (`Ascenso.Postulaciones.Domain/Postulaciones/Agregados/Postulacion.cs`):**
  - Agregar backing field `private readonly List<VerificacionElegibilidad> _verificacionesElegibilidad = [];`, propiedad `public IReadOnlyCollection<VerificacionElegibilidad> VerificacionesElegibilidad => _verificacionesElegibilidad.AsReadOnly();` y propiedad calculada `public VerificacionElegibilidad? UltimaVerificacionElegibilidad => _verificacionesElegibilidad.OrderByDescending(v => v.FechaCreacion).FirstOrDefault();`.
  - Agregar método `public VerificacionElegibilidad AplicarVerificacionElegibilidad(VerificacionElegibilidad verificacion, bool requiereRevisionDocumentalPrevia, Guid usuarioSistemaId, DateTimeOffset ahora)`:
    - Valida que `Estado == EstadoPostulacion.Recibida` (si no, lanza `PostulacionNoEnVerificacionException`).
    - Valida `verificacion.PostulacionId == Id`.
    - Agrega `verificacion` a `_verificacionesElegibilidad`.
    - Transiciona primero `Estado = EstadoPostulacion.EnVerificacion`.
    - Si `!verificacion.EsElegible`:
      - Fija `EstadoElegibilidadAutomatica = EstadoElegibilidadAutomatica.Rechazada`, `Estado = EstadoPostulacion.NoElegible`, `CausaNoElegibilidad = CausaNoElegibilidad.ReglaElegibilidad`.
      - Registra `PostulacionDictaminadaNoElegibleEvento`.
    - Si `verificacion.EsElegible && requiereRevisionDocumentalPrevia`:
      - Fija `EstadoElegibilidadAutomatica = EstadoElegibilidadAutomatica.Aprobada`, `Estado = EstadoPostulacion.EnVerificacion`, `CausaNoElegibilidad = null`.
    - Si `verificacion.EsElegible && !requiereRevisionDocumentalPrevia`:
      - Fija `EstadoElegibilidadAutomatica = EstadoElegibilidadAutomatica.Aprobada`, `Estado = EstadoPostulacion.EnEvaluacion`, `CausaNoElegibilidad = null`.
      - Registra `PostulacionElegibleParaEvaluacionEvento`.
    - Llama `ActualizarAuditoria(usuarioSistemaId, ahora)` y retorna `verificacion`.

- [x] 1.8 **Crear pruebas unitarias de dominio y verificar `Domain.Tests`:**
  - Crear `tests/Ascenso.Postulaciones.Domain.Tests/Postulaciones/MotorElegibilidadBasicaTests.cs` (1 regla por test, reloj fijo):
    - Todas las 7 reglas cumplidas -> `EsElegible = true`, `Resultado = Elegible`, `MotivoNoElegibilidad = null`, 7 detalles.
    - Universidad sin convenio vigente o no listada en `UniversidadesPermitidasIds` -> falla `UNIVERSIDAD_CONVENIO_VIGENTE`.
    - Carrera inactiva o no listada en `CarrerasPermitidasIds` -> falla `CARRERA_ELEGIBLE`.
    - Promedio justo en borde (`PromedioMinimo` cumple; `PromedioMinimo - 0.01m` falla `PROMEDIO_MINIMO`).
    - Edad en bordes exactos (`EdadMinima`, `EdadMaxima`, un día antes de cumplir `EdadMinima`, un año por encima de `EdadMaxima`, y `FechaNacimiento == null`).
    - Ingreso familiar en bordes (`TopeIngresoFamiliar` cumple; `TopeIngresoFamiliar + 0.01m` falla `TOPE_INGRESO_FAMILIAR`).
    - Doble beneficio (beca TOTAL activa simultánea o beca activa mismo periodo sin acumulación -> falla `NO_DOBLE_BENEFICIO`).
  - Crear `tests/Ascenso.Postulaciones.Domain.Tests/Postulaciones/VerificacionElegibilidadPostulacionTests.cs`:
    - `AplicarVerificacionElegibilidad` con fallo excluyente -> `NO_ELEGIBLE` + `REGLA_ELEGIBILIDAD` + `PostulacionDictaminadaNoElegibleEvento`.
    - `AplicarVerificacionElegibilidad` elegible con `requiereRevisionDocumentalPrevia = true` -> `EN_VERIFICACION` + `EstadoElegibilidadAutomatica.Aprobada` (sin evento de evaluación).
    - `AplicarVerificacionElegibilidad` elegible con `requiereRevisionDocumentalPrevia = false` -> `EN_EVALUACION` + `PostulacionElegibleParaEvaluacionEvento`.
    - `AplicarVerificacionElegibilidad` sobre postulación que no está `RECIBIDA` -> lanza `PostulacionNoEnVerificacionException`.
  - Ejecutar: `dotnet test Apps\services\ms-postulaciones\tests\Ascenso.Postulaciones.Domain.Tests\Ascenso.Postulaciones.Domain.Tests.csproj --configuration Release --warnaserror`.

---

## 2. Aplicación: integración síncrona en envío, política fail-closed `503`, consulta de dictamen, auditoría y pruebas

- [x] 2.1 **Agregar acción de auditoría RF-35 y DTOs de verificación:**
  - En `Application/Auditoria/Eventos/EventoAuditoriaRevisionDocumental.cs`, agregar constante `public const string AccionElegibilidadDictaminada = "VERIFICACION_ELEGIBILIDAD_DICTAMINADA";` (o crear evento dedicado si se prefiere; reutilizar `EventoAuditoriaRevisionDocumental` evita modificar firmas de `IPublicadorAuditoria` innecesariamente!).
  - En `Application/Postulaciones/DTOs/PostulacionDtos.cs`:
    - Agregar `DetalleReglaEvaluadaDto(string Codigo, bool Cumple, bool EsExcluyente, string ValorEsperado, string ValorObtenido, string Mensaje)`.
    - Agregar `VerificacionElegibilidadDto(Guid Id, Guid PostulacionId, DateTimeOffset FechaVerificacion, string Resultado, bool EsElegible, string? MotivoNoElegibilidad, bool AnuladaPorCoordinador, Guid? CoordinadorAnuladorId, string? JustificacionAnulacion, DateTimeOffset? FechaAnulacion, IReadOnlyList<DetalleReglaEvaluadaDto> ReglasEvaluadas)`.
    - Agregar `VerificacionElegibilidadDto? VerificacionElegibilidad` al final de `PostulacionDto`.
  - En `Application/Postulaciones/DTOs/PostulacionMapeador.cs`, agregar `ADto(this DetalleReglaEvaluada)` y `ADto(this VerificacionElegibilidad)` y poblar `postulacion.UltimaVerificacionElegibilidad?.ADto()` en `Postulacion.ADto(...)`.

- [x] 2.2 **Agregar soporte opcional de `FechaNacimiento` en registro de postulante:**
  - En `Application/Postulantes/Comandos/RegistrarPostulante/RegistrarPostulanteCommand.cs`, agregar parámetro opcional `DateOnly? FechaNacimiento = null` al final del record.
  - En `RegistrarPostulanteCommandHandler.cs`, pasar `command.FechaNacimiento` a `Postulante.Crear(...)`.
  - En `Application/Postulantes/DTOs/PostulanteDto.cs` y `PostulanteMapeador.cs`, exponer `DateOnly? FechaNacimiento` si corresponde (sin romper serialización existente).

- [x] 2.3 **Integrar `MotorElegibilidadBasica` síncrono y fail-closed en `EnviarPostulacionCommandHandler` (`Application/Postulaciones/Comandos/EnviarPostulacion/EnviarPostulacionCommandHandler.cs`):**
  - Inyectar `ICatalogoAcademicoClient` en el constructor de `EnviarPostulacionCommandHandler`.
  - Mantener el orden síncrono y fail-closed (`C8`) ANTES de `GuardarCambiosAsync`:
    1. Obtener `convocatoria` desde `_convocatoriasClient` (si timeout/error -> `DependenciaNoDisponibleException` `503`).
    2. Obtener `politicaPrograma` desde `_programasClient` y `becasActivas` desde `_becasActivasClient` (conservar validación previa `ValidadorNoDobleBeneficio.Validar(...)` -> `422 DOBLE_BENEFICIO`, Opción A).
    3. Obtener `universidad` desde `_catalogoAcademicoClient.ObtenerUniversidadAsync(postulante.UniversidadAliadaId, cancellationToken)` (si falla/timeout -> `DependenciaNoDisponibleException` `503`, abortando sin crear postulación ni cerrar borrador).
    4. Crear `postulacion = Postulacion.CrearDesdeBorrador(...)` (nace en `RECIBIDA`).
    5. Ejecutar `var verificacion = MotorElegibilidadBasica.Evaluar(postulacion.Id, postulante, convocatoria, universidad, politicaPrograma, becasActivas, UsuarioSistema.Id, ahora);`.
    6. Ejecutar `postulacion.AplicarVerificacionElegibilidad(verificacion, convocatoria.RequiereRevisionDocumentalPrevia, UsuarioSistema.Id, ahora);`.
    7. Marcar `borrador.MarcarComoEnviado(usuarioId, ahora)`, agregar `postulacion` y confirmar ambos en una sola transacción `await _unitOfWork.GuardarCambiosAsync(cancellationToken);`.
  - Post-commit (best-effort, capturando errores en `_registradorFalloAuditoria`):
    - Publicar `EventoAuditoriaPostulacionRecibida` + `EventoAuditoriaRevisionDocumental` (`AccionElegibilidadDictaminada`) en `_publicadorAuditoria`.
    - Publicar `PostulacionRecibidaEvento` y, según el dictamen, `PostulacionDictaminadaNoElegibleEvento` o `PostulacionElegibleParaEvaluacionEvento` en `_publicadorEventos`.
  - Retornar `postulacion.ADto(ahora)`.

- [x] 2.4 **Crear consulta `ObtenerVerificacionElegibilidadQuery` y registrar en DI:**
  - Crear en `Application/Postulaciones/Consultas/ObtenerVerificacionElegibilidad/`:
    - `ObtenerVerificacionElegibilidadQuery(Guid PostulacionId, bool PermitirAccesoCoordinador = false)`
    - `ObtenerVerificacionElegibilidadQueryValidator` (`PostulacionId` no vacío)
    - `ObtenerVerificacionElegibilidadQueryHandler` (si `!PermitirAccesoCoordinador`, valida que el `Postulante` dueño del `UsuarioId` sea el propietario de la `Postulacion`, lanzando `404 POSTULACION_NO_ENCONTRADA` si no; si `PermitirAccesoCoordinador`, permite la consulta al coordinador; retorna `VerificacionElegibilidadDto` o lanza `PostulacionNoEncontradaException` si no existe dictamen).
  - Registrar `ObtenerVerificacionElegibilidadQueryHandler` en `Application/DependencyInjection.cs` (con `using` ordenados alfabéticamente) y verificar su resolución en `tests/Ascenso.Postulaciones.Application.Tests/Configuracion/InyeccionDependenciasTests.cs`.

- [x] 2.5 **Crear y actualizar pruebas unitarias en `Application.Tests`:**
  - Actualizar `tests/Ascenso.Postulaciones.Application.Tests/Postulaciones/EnvioPostulacionTests.cs`:
    - Proveer `ICatalogoAcademicoClient` configurado y `FechaNacimiento` válida en `CrearEscenario` para los tests existentes de HU 3.3, y actualizar el estado esperado tras envío (`EN_VERIFICACION` cuando `RequiereRevisionDocumentalPrevia = true`, con `EstadoElegibilidadAutomatica = APROBADA` y `VerificacionElegibilidad != null`).
  - Crear `tests/Ascenso.Postulaciones.Application.Tests/Postulaciones/ValidacionElegibilidadApplicationTests.cs` (AAA, `Fake` en memoria, reloj fijo):
    - Envío con perfil que incumple promedio -> `NO_ELEGIBLE`, `causaNoElegibilidad = REGLA_ELEGIBILIDAD`, auditoría + `PostulacionDictaminadaNoElegibleEvento`, detalle con `PROMEDIO_MINIMO` incumplido.
    - Envío elegible con `RequiereRevisionDocumentalPrevia = true` -> permanece `EN_VERIFICACION` + `EstadoElegibilidadAutomatica = APROBADA`, no publica `PostulacionElegibleParaEvaluacionEvento`.
    - Envío elegible con `RequiereRevisionDocumentalPrevia = false` -> transiciona a `EN_EVALUACION` y publica `PostulacionElegibleParaEvaluacionEvento`.
    - Fallo `DependenciaNoDisponibleException` en `ICatalogoAcademicoClient` (`MS-PRG`) -> aborta con `503`, borrador sigue `EN_PROGRESO`, `PostulacionRepository` vacío.
    - Fallo `DependenciaNoDisponibleException` en `IBecasActivasClient` (`MS-BEC`) -> aborta con `503`, borrador sigue `EN_PROGRESO`, `PostulacionRepository` vacío.
    - `ObtenerVerificacionElegibilidadQuery` por propietario (`OK`), por otro postulante (`404`) y por coordinador (`OK`).
  - Ejecutar: `dotnet test Apps\services\ms-postulaciones\tests\Ascenso.Postulaciones.Application.Tests\Ascenso.Postulaciones.Application.Tests.csproj --configuration Release --warnaserror`.

---

## 3. Infraestructura: persistencia PostgreSQL, migración EF Core, publicadores y pruebas reales

- [x] 3.1 **Actualizar `PostulanteConfiguracion.cs` y crear `VerificacionElegibilidadConfiguracion.cs`:**
  - En `Infrastructure/Persistence/Configuraciones/PostulanteConfiguracion.cs`: mapear `FechaNacimiento` a columna `fecha_nacimiento` con tipo `date` (nullable).
  - Crear `Infrastructure/Persistence/Configuraciones/VerificacionElegibilidadConfiguracion.cs`:
    - Tabla `verificaciones_elegibilidad` en esquema `postulaciones`, PK `pk_verificaciones_elegibilidad`.
    - Columnas: `id` (`uuid`, `ValueGeneratedNever`), `postulacion_id` (`uuid`), `fecha_verificacion` (`timestamptz`, mapeada a `FechaCreacion`), `usuario_actor_id` (`uuid`, mapeada a `UsuarioAutorId`), `correlacion_id` (`uuid`), `resultado` (`varchar(20)`, `ComoCodigoEnum`, `CHECK`), `es_elegible` (`boolean`), `motivo_no_elegibilidad` (`varchar(2000)`), `anulada_por_coordinador` (`boolean`), `coordinador_anulador_id` (`uuid`), `justificacion_anulacion` (`varchar(1000)`), `fecha_anulacion` (`timestamptz`).
    - Configurar `OwnsMany(v => v.ReglasEvaluadas, ...)` hacia tabla `detalles_reglas_evaluadas` (FK `verificacion_elegibilidad_id`, PK shadow `id` `int`/`uuid` o clave compuesta `(verificacion_elegibilidad_id, codigo_regla)` — usar clave compuesta `HasKey("VerificacionElegibilidadId", nameof(DetalleReglaEvaluada.Codigo))` para garantizar unicidad de cada regla por verificación sin columnas sobrantes!). Columnas: `codigo_regla` (`varchar(40)`, `ComoCodigoEnum`), `cumple` (`boolean`), `es_excluyente` (`boolean`), `valor_esperado` (`varchar(255)`), `valor_obtenido` (`varchar(255)`), `mensaje` (`varchar(500)`).
  - En `PostulacionConfiguracion.cs`, configurar relación `HasMany(p => p.VerificacionesElegibilidad).WithOne().HasForeignKey(v => v.PostulacionId).HasConstraintName("fk_verificaciones_elegibilidad_postulaciones").OnDelete(DeleteBehavior.Cascade)` con backing field `_verificacionesElegibilidad`.
  - En `PostulacionesDbContext.cs`, agregar `public DbSet<VerificacionElegibilidad> VerificacionesElegibilidad => Set<VerificacionElegibilidad>();`.

- [x] 3.2 **Actualizar `PostulacionRepository.cs` y `PublicadorEventosPostulacionSinOperacion.cs`:**
  - En `PostulacionRepository.cs`, incluir `.Include(p => p.VerificacionesElegibilidad)` en `ObtenerPorIdAsync`, `ObtenerParaActualizarPorIdAsync`, `ObtenerPorPostulanteYConvocatoriaAsync` y `ListarPorPostulanteAsync` (EF Core carga automáticamente el `OwnsMany` `ReglasEvaluadas`).
  - En `PublicadorEventosPostulacionSinOperacion.cs`, implementar `PublicarPostulacionDictaminadaNoElegibleAsync` y `PublicarPostulacionElegibleParaEvaluacionAsync` usando `LoggerMessage.Define`.

- [x] 3.3 **Generar migración EF Core `VerificacionElegibilidadAutomatica` y verificar compilación:**
  - Ejecutar `dotnet ef migrations add VerificacionElegibilidadAutomatica --project Apps\services\ms-postulaciones\Ascenso.Postulaciones.Infrastructure\Ascenso.Postulaciones.Infrastructure.csproj --startup-project Apps\services\ms-postulaciones\Ascenso.Postulaciones.Api\Ascenso.Postulaciones.Api.csproj --output-dir Persistence\Migrations`.
  - Limpiar `IDE0161` (file-scoped namespace), `IDE0005` (usings innecesarios) y `CA1861` (`static readonly string[]`) en la migración generada.
  - Compilar solución en `Release --warnaserror`.

- [x] 3.4 **Crear pruebas de integración en PostgreSQL real (`tests/Ascenso.Postulaciones.IntegrationTests/Persistencia/VerificacionElegibilidadPostgreSqlTests.cs`):**
  - Persistencia atómica de `Postulacion` + `VerificacionElegibilidad` + sus 7 `DetalleReglaEvaluada` cuando es `NO_ELEGIBLE` (`REGLA_ELEGIBILIDAD`) y lectura posterior completa verificando todos los campos.
  - Persistencia atómica cuando es `EN_VERIFICACION` (`requiereRevisionDocumentalPrevia = true`) y cuando avanza a `EN_EVALUACION` (`requiereRevisionDocumentalPrevia = false`).
  - Persistencia y lectura de `Postulante.FechaNacimiento` (`DateOnly?`).
  - Ejecutar: `dotnet test Apps\services\ms-postulaciones\tests\Ascenso.Postulaciones.IntegrationTests\Ascenso.Postulaciones.IntegrationTests.csproj --configuration Release --no-build --filter "VerificacionElegibilidadPostgreSqlTests|PostulacionPostgreSqlTests"`.

---

## 4. API, OpenAPI, revisión de TODAS las fábricas de prueba y verificación integral

- [x] 4.1 **Exponer consulta de dictamen y `FechaNacimiento` opcional en API:**
  - En `Ascenso.Postulaciones.Api/Controllers/v1/PostulacionesController.cs`:
    - Inyectar `ObtenerVerificacionElegibilidadQueryHandler`.
    - Exponer `GET /api/v1/postulaciones/{postulacionId:guid}/verificacion-elegibilidad` (`[ProducesResponseType(typeof(VerificacionElegibilidadDto), 200)]`, `400`, `401`, `404`), pasando `PermitirAccesoCoordinador: User.IsInRole(PoliticasAutorizacionRubricas.RolCoordinadorPrograma)`.
  - En `Ascenso.Postulaciones.Api/Controllers/v1/PostulantesController.cs`, agregar propiedad opcional `DateOnly? FechaNacimiento = null` en `RegistrarPostulanteRequest` y pasarla al comando `RegistrarPostulanteCommand`.

- [x] 4.2 **Auditar y actualizar TODAS las fábricas de pruebas de integración (regla `.agents/rules/ms-postulaciones-verificacion-y-ci.md`):**
  - Buscar todos los usos de `WebApplicationFactory<Program>`, `IClassFixture<WebApplicationFactory<Program>>`, `ConfigureTestServices` y `WithWebHostBuilder` en `tests/Ascenso.Postulaciones.IntegrationTests/`.
  - Confirmar que **todas** registren `ICatalogoAcademicoClient`, `IProgramasClient`, `IBecasActivasClient`, `IPostulacionRepository`, `IPublicadorEventosPostulacion` y cualquier otra dependencia de los handlers registrados.
  - En `PostulacionesControllerTests.cs`, actualizar el helper `CrearPostulanteCompleto` (con `FechaNacimiento` válida) y `ConfigurarEnvioExitoso` (con `ICatalogoAcademicoClient` configurado devolviendo universidad activa con convenio vigente y carrera activa) para que los tests existentes de envío pasen con la validación síncrona de HU 4.1.

- [x] 4.3 **Agregar pruebas HTTP y aserciones OpenAPI:**
  - En `tests/Ascenso.Postulaciones.IntegrationTests/Controllers/PostulacionesControllerTests.cs`, agregar pruebas HTTP para:
    - `POST /api/v1/borradores-postulacion/{id}/enviar` con incumplimiento de promedio -> `201 Created` con `Estado = "NO_ELEGIBLE"`, `CausaNoElegibilidad = "REGLA_ELEGIBILIDAD"` y `VerificacionElegibilidad.EsElegible = false`.
    - `POST /api/v1/borradores-postulacion/{id}/enviar` elegible con `RequiereRevisionDocumentalPrevia = true` -> `201 Created` con `Estado = "EN_VERIFICACION"`, `EstadoElegibilidadAutomatica = "APROBADA"`.
    - `POST /api/v1/borradores-postulacion/{id}/enviar` elegible con `RequiereRevisionDocumentalPrevia = false` -> `201 Created` con `Estado = "EN_EVALUACION"` y publicación de `PostulacionElegibleParaEvaluacionEvento`.
    - `POST /api/v1/borradores-postulacion/{id}/enviar` cuando `MS-PRG` o `MS-BEC` lanza `DependenciaNoDisponibleException` -> `503 Service Unavailable` (fail-closed, sin crear postulación).
    - `GET /api/v1/postulaciones/{id}/verificacion-elegibilidad` como propietario (`200`), como coordinador (`200`) y como otro postulante (`404`).
  - En `tests/Ascenso.Postulaciones.IntegrationTests/Controllers/SwaggerApiTests.cs`, agregar aserciones para `/api/v1/postulaciones/{postulacionId}/verificacion-elegibilidad` (`get` -> `200 VerificacionElegibilidadDto`, `400`, `401`, `404`) y esquemas `VerificacionElegibilidadDto` y `DetalleReglaEvaluadaDto`.

- [x] 4.4 **Verificación integral final (CI local):**
  - Ejecutar compilación `dotnet build Apps\services\ms-postulaciones\Ascenso.Postulaciones.sln --configuration Release --warnaserror` (0 advertencias, 0 errores).
  - Ejecutar `dotnet format Apps\services\ms-postulaciones\Ascenso.Postulaciones.sln --verify-no-changes --no-restore --verbosity minimal --include @changed` sobre todos los archivos `.cs` modificados/nuevos (`EXIT=0`).
  - Ejecutar **toda** la suite en `Release` (`Domain.Tests`, `Application.Tests`, `ArchitectureTests` e `IntegrationTests` con Docker y `Mensajeria__Habilitada=false`) confirmando 0 errores y 0 omitidas.
  - Ejecutar `openspec validate rf4-1-int1-mspos --strict`.
