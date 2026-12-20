# Tareas de Implementación: `rf32-2-int1-msplt` (HU 32.2 — Bandeja, Respuesta en Tiempo Real y Cierre de Consultas Lado Fundación)

> **Guía obligatoria para el agente ejecutor:**
> - Ejecutar **Grupo 1 → Grupo 2 → Grupo 3 → Grupo 4** en orden estricto sin pausas intermedias.
> - Reglas de compilación y analizadores de `MS-PLT` (`TreatWarningsAsErrors=true`, `AnalysisMode=Recommended`, `EnforceCodeStyleInBuild=true`):
>   - Campos privados (incluidos `private static readonly`) con prefijo `_` (`IDE1006`).
>   - Usar `partial class` + `[LoggerMessage]` para logs (`CA1848`, `CA1873`).
>   - Extraer arrays literales a `private static readonly string[] _...` en migraciones y pruebas (`CA1861`).
>   - Usar `file-scoped namespaces` y sin `using` innecesarios en migraciones (`IDE0161`, `IDE0005`).
>   - **Cero** `DateTimeOffset.UtcNow`, `DateTime.UtcNow` o `DateTime.Now` (usar `TimeProvider` y `UuidV7.Nuevo(ahoraUtc)`).
>   - **Cero** setters públicos o colecciones mutables expuestas en `Domain/` (`EncapsulamientoTests`).
>   - `Application/` **no** puede referenciar `Microsoft.AspNetCore.*`, `Microsoft.EntityFrameworkCore.*`, `MassTransit`, `Hangfire` ni `Npgsql` (`DependenciasEntreCapasTests`).
> - Estándar de pruebas (`docs/est_ndar_de_testing_net_ddd_hexagonal .md`):
>   - Una sola regla por prueba (`Metodo_Escenario_ResultadoEsperado`), sin `if`/`for`/`try/catch` en tests, valores literales fijos en aserciones de fechas (nunca `.AddMinutes(...)` en el `Assert`), bordes exactos (antes/en/pasando el límite), prioridad entre reglas (`403` antes que `409`), Fakes/Stubs para lecturas (sin `Verify`) y Spies solo para comandos salientes.
> - Si una compilación, migración o prueba falla tras **2 intentos de corrección** dentro del mismo grupo, detenerse y reportar el error exacto.

---

## Grupo 1 — Dominio (`Ascenso.Plataforma.Domain` + `Domain.Tests`)

- [x] **1.1** Crear evento de dominio `Apps/services/ms-plt/Ascenso.Plataforma.Domain/Mensajeria/Eventos/ConsultaCerradaEvento.cs` (heredando de `EventoDominio`):
  - Propiedades inmutables: `ConsultaId`, `UsuarioSolicitanteId`, `UsuarioCierreId`, `TipoReferencia`, `ReferenciaId`, `ProgramaId`, `EstadoAnterior`, `TieneNotaInterna` (`bool`), `VersionConsulta` (`int`), `FechaCierreUtc` (`DateTimeOffset`). Sin texto de nota interna ni PII.
- [x] **1.2** Extender el agregado raíz `Apps/services/ms-plt/Ascenso.Plataforma.Domain/Mensajeria/Agregados/Consulta.cs`:
  - Agregar constante `public const int LongitudMaximaNotaInternaCierre = 500;`.
  - Agregar propiedades con `private set`: `UsuarioCierreId` (`Guid?`), `FechaCierreUtc` (`DateTimeOffset?`), `NotaInternaCierre` (`string?`).
  - Actualizar `Cerrar(Guid actorId, DateTimeOffset ahoraUtc, string? notaInterna = null)`:
    - Validar `actorId != Guid.Empty` y `ahoraUtc != default` (`MensajeConsultaInvalidoException`).
    - Si `Estado == EstadoConsulta.Cerrada` → lanzar `ConsultaCerradaException(Id)`.
    - Normalizar `notaInterna`: si `!string.IsNullOrWhiteSpace(notaInterna)`, `.Trim()` y validar `<= LongitudMaximaNotaInternaCierre` (`MensajeConsultaInvalidoException`); si es nula/espacios → `null`.
    - Guardar `estadoAnterior = Estado`, asignar `Estado = EstadoConsulta.Cerrada`, `UsuarioCierreId = actorId`, `FechaCierreUtc = ahoraUtc.ToUniversalTime()`, `NotaInternaCierre = notaNormalizada`, llamar `ActualizarAuditoria(actorId, ahoraUtc)` y registrar `ConsultaCerradaEvento`.
- [x] **1.3** Extender puertos de dominio en `Apps/services/ms-plt/Ascenso.Plataforma.Domain/Interfaces/`:
  - En `IConsultaRepository.cs`, agregar:
    - `Task<(IReadOnlyList<Consulta> Elementos, int Total)> ListarBandejaEquipoAsync(IReadOnlyCollection<TipoReferenciaConsulta> tiposPermitidos, IReadOnlyCollection<Guid>? programaIdsPermitidos, EstadoConsulta? estado, Guid? programaIdFiltro, int pagina, int tamanoPagina, CancellationToken ct = default);`
    - `Task<IReadOnlyDictionary<Guid, string>> ObtenerNombresSolicitantesAsync(IReadOnlyCollection<Guid> usuarioIds, CancellationToken ct = default);`
  - En `IPublicadorEventosPlataforma.cs`, agregar:
    - `Task PublicarConsultaCerradaAsync(ConsultaCerradaEvento evento, CancellationToken ct = default);`
- [x] **1.4** Agregar pruebas unitarias de dominio en `Apps/services/ms-plt/tests/Ascenso.Plataforma.Domain.Tests/Mensajeria/ConsultaDominioTests.cs` (una regla por prueba, valores literales en fechas):
  - `Cerrar_EnConsultaAbiertaConNotaValida_CambiaACerradaRegistraMetadatosYEvento` (verifica `UsuarioCierreId`, `FechaCierreUtc`, `NotaInternaCierre` trimmed, `Version == 2`, `ConsultaCerradaEvento`).
  - `Cerrar_ConNotaEnElBordeExacto500Caracteres_AceptaCierre`.
  - `Cerrar_ConNotaSuperando500Caracteres_LanzaMensajeConsultaInvalido400SinCambiarEstado`.
  - `Cerrar_CuandoYaEstaCerrada_LanzaConsultaCerrada409`.
  - `RegistrarRespuestaEquipo_EnConsultaAbierta_TransicionaARespondidaAsignaCoordinadorYRegistraEvento`.
  - `RegistrarRespuestaEquipo_EnConsultaCerrada_LanzaConsultaCerrada409`.
- [x] **1.5** Compuerta Grupo 1:
  - `dotnet build Apps/services/ms-plt/tests/Ascenso.Plataforma.Domain.Tests/Ascenso.Plataforma.Domain.Tests.csproj -c Release --warnaserror --no-restore`
  - `dotnet test Apps/services/ms-plt/tests/Ascenso.Plataforma.Domain.Tests/Ascenso.Plataforma.Domain.Tests.csproj -c Release --no-build`

---

## Grupo 2 — Aplicación (`Ascenso.Plataforma.Application` + `Application.Tests`)

- [x] **2.1** Extender `Apps/services/ms-plt/Ascenso.Plataforma.Application/Interfaces/IUsuarioActual.cs` agregando:
  - `IReadOnlyCollection<string> Permisos { get; }`
  - `IReadOnlyCollection<Guid> ProgramaIds { get; }`
  - Actualizar inmediatamente `Apps/services/ms-plt/Ascenso.Plataforma.Api/Seguridad/UsuarioActualJwt.cs` (leyendo `"permissions"` normalizado a minúsculas y `"programa_ids"` parseando GUIDs válidos, soportando arrays JSON y claims repetidos vía `VerificadorSegundoFactorJwt.ExtraerValores`) y los 4 fakes existentes en `Application.Tests` (`GestionUsuariosInternosApplicationTests.cs`, `GestionRolesApplicationTests.cs`, `ComunicacionAplicacionMother.cs`, `MensajeriaConsultasApplicationTests.cs`).
- [x] **2.2** Extender interfaces, DTOs, mapeador y payloads de mensajería en `Ascenso.Plataforma.Application/`:
  - En `Mensajeria/Interfaces/INotificadorTiempoRealConsulta.cs`, agregar `Task NotificarConsultaCerradaAsync(Guid consultaId, EstadoConsulta estadoAnterior, int versionConsulta, DateTimeOffset fechaCierreUtc, CancellationToken ct = default);`.
  - En `Mensajeria/Interfaces/IRegistroPresenciaConsultas.cs`, actualizar `RegistrarConexion(string connectionId, Guid consultaId, Guid usuarioId, bool esEquipoFundacion)` y agregar `bool HaySolicitanteConectadoEnConsulta(Guid consultaId, Guid usuarioSolicitanteId);`.
  - Crear `Mensajeria/Interfaces/IDespachadorAvisoRespuestaOffline.cs` con `SolicitudAvisoRespuestaOffline(Guid ConsultaId, Guid UsuarioSolicitanteId, TipoReferenciaConsulta TipoReferencia, Guid ReferenciaId, string UrlConsulta, DateTimeOffset FechaRespuestaUtc)` y `Task DespacharAsync(SolicitudAvisoRespuestaOffline solicitud, CancellationToken ct = default);`.
  - En `Mensajeria/DTOs/ConsultaDtos.cs`, agregar `ConsultaBandejaEquipoDto` (incluye `NombreSolicitante`, `UrlEntidadAsociada`, `UsuarioCierreId`, `FechaCierreUtc`, `TieneNotaInternaCierre`) y `ConsultaDetalleEquipoDto` (incluye `NombreSolicitante`, `UrlEntidadAsociada`, `UsuarioCierreId`, `FechaCierreUtc`, `NotaInternaCierre`, `Mensajes`). No agregar `NotaInternaCierre` a `ConsultaDetalleDto` (vista del postulante).
  - En `Mensajeria/Servicios/ConsultaMapeador.cs`, agregar `ConstruirUrlEntidadAsociada(string urlBaseFrontend, TipoReferenciaConsulta tipo, Guid referenciaId)`, `ConstruirUrlConsulta(string urlBaseFrontend, Guid consultaId)`, `MapearBandejaEquipo(...)` y `MapearDetalleEquipo(...)`.
  - En `IntegracionEventos/MensajeriaConsultaEventosPayloads.cs`, agregar `ConsultaCerradaPayload` + `CrearSobreIntegracion(ConsultaCerradaEvento)`.
- [x] **2.3** Crear servicio de autorización de alcance `Apps/services/ms-plt/Ascenso.Plataforma.Application/Mensajeria/Servicios/ValidadorAlcanceEquipoConsultas.cs`:
  - `ObtenerTiposPermitidos(IUsuarioActual)`: `Postulacion` si tiene `mensajeria:atender_postulaciones`, `Beca` si tiene `mensajeria:atender_becas`.
  - `ObtenerProgramasRestringidos(IUsuarioActual)`: si `ProgramaIds.Count > 0` retorna `ProgramaIds`; si `ProgramaIds.Count == 0` y tiene rol `COORDINADOR_PROGRAMA` sin `DIRECCION`, retorna `Array.Empty<Guid>()` (sin programas asignados); en otro caso retorna `null` (alcance global).
  - `ValidarAccesoConsulta(IUsuarioActual, Consulta)`: valida que `consulta.TipoReferencia` esté permitido y que `consulta.ProgramaId` cumpla el alcance; si falla lanza `AccesoConsultaDenegadoException` (`403 ACCESO_CONSULTA_DENEGADO`).
  - `ResolverRolOperador(IUsuarioActual)`: prioriza `DIRECCION`, `COORDINADOR_PROGRAMA`, `ADMIN_FINANCIERO`, o primer rol normalizado del JWT, con fallback `"EQUIPO_FUNDACION"`.
- [x] **2.4** Implementar comandos del equipo en `Apps/services/ms-plt/Ascenso.Plataforma.Application/Mensajeria/Comandos/`:
  - `ResponderConsultaEquipo/` (`ResponderConsultaEquipoCommand(Guid ConsultaId, string Contenido, int? VersionEsperada = null)`, `ResponderConsultaEquipoCommandValidator`, `ResponderConsultaEquipoCommandHandler`):
    - Valida autenticación (`NoAutenticadoException`) y comando (`FluentValidation`, código `MENSAJE_CONSULTA_INVALIDO`).
    - En `_unitOfWork.EjecutarEnTransaccionAsync`: carga `Consulta` (`404 CONSULTA_NO_ENCONTRADA`), valida alcance/permiso con `ValidadorAlcanceEquipoConsultas.ValidarAccesoConsulta` (**prioridad `403` antes de `409`**), si `VersionEsperada.HasValue && consulta.Version != VersionEsperada.Value` lanza `ExcepcionConflictoConcurrencia` (`409 CONCURRENCY_CONFLICT`), invoca `consulta.RegistrarRespuestaEquipo(...)`, llama `_consultaRepository.AgregarMensajeAsync(mensaje, token)` y `_unitOfWork.GuardarCambiosAsync(token)`.
    - **Post-commit (tolerante a fallos con `_registradorFallos`):**
      1. `_notificadorTiempoReal.NotificarMensajeRecibidoAsync(...)`.
      2. Publica `MensajeConsultaEnviadoEvento` vía `_publicadorEventos.PublicarMensajeConsultaEnviadoAsync(...)`.
      3. Si `!_registroPresencia.HaySolicitanteConectadoEnConsulta(consulta.Id, consulta.UsuarioSolicitanteId)`: invoca `_despachadorAvisoOffline.DespacharAsync(...)` con `UrlConsulta` construida con `OpcionesComunicaciones.UrlBaseFrontend`.
  - `CerrarConsulta/` (`CerrarConsultaCommand(Guid ConsultaId, int? VersionEsperada = null, string? NotaInterna = null)`, `CerrarConsultaCommandValidator` validando `NotaInterna <= 500`, `CerrarConsultaCommandHandler`):
    - Valida autenticación y comando.
    - En `_unitOfWork.EjecutarEnTransaccionAsync`: carga `Consulta` (`404`), valida alcance/permiso (`403`), valida `VersionEsperada` (`409 CONCURRENCY_CONFLICT`), llama `consulta.Cerrar(usuarioId, ahoraUtc, command.NotaInterna)` (`409 CONSULTA_CERRADA` si ya estaba cerrada) y `_unitOfWork.GuardarCambiosAsync(token)`.
    - **Post-commit (tolerante a fallos con `_registradorFallos`):**
      1. `_notificadorTiempoReal.NotificarConsultaCerradaAsync(consulta.Id, estadoAnterior, consulta.Version, fechaCierreUtc, ct)`.
      2. `_publicadorEventos.PublicarConsultaCerradaAsync(eventoCerrada, ct)`.
    - Retorna `ConsultaDetalleEquipoDto`.
- [x] **2.5** Implementar consultas del equipo en `Apps/services/ms-plt/Ascenso.Plataforma.Application/Mensajeria/Consultas/`:
  - `ListarBandejaConsultasEquipo/` (`ListarBandejaConsultasEquipoQuery(string? Estado = null, string? TipoReferencia = null, Guid? ProgramaId = null, int Pagina = 1, int TamanoPagina = 10)`, `ListarBandejaConsultasEquipoQueryValidator`, `ListarBandejaConsultasEquipoQueryHandler`):
    - Valida autenticación, query y permisos (`403` si no tiene ningún permiso de mensajería, si pide `TipoReferencia` no permitido o si pide `ProgramaId` fuera de su alcance).
    - Si es `COORDINADOR_PROGRAMA` sin programas asignados (`programasRestringidos.Count == 0`) y no pidió un `ProgramaId` específico, retorna página vacía sin error.
    - Llama `ListarBandejaEquipoAsync` + `ObtenerNombresSolicitantesAsync` y retorna `ListaPaginadaDto<ConsultaBandejaEquipoDto>`.
  - `ObtenerConsultaEquipo/` (`ObtenerConsultaEquipoQuery(Guid ConsultaId)`, `ObtenerConsultaEquipoQueryHandler`):
    - Valida autenticación, carga `Consulta` con mensajes (`404`), valida alcance/permiso (`403`), resuelve nombre del solicitante y retorna `ConsultaDetalleEquipoDto`.
- [x] **2.6** Registrar los 4 nuevos handlers en `Apps/services/ms-plt/Ascenso.Plataforma.Application/DependencyInjection.cs`.
- [x] **2.7** Crear pruebas unitarias de aplicación en `Apps/services/ms-plt/tests/Ascenso.Plataforma.Application.Tests/Mensajeria/BandejaEquipoConsultasApplicationTests.cs` (alineadas 100% al estándar: una regla por prueba, valores literales, bordes exactos, Fakes/Stubs/Spies):
  - `ListarBandejaEquipo`: Coordinador solo ve sus `programa_ids`; Finanzas (solo `mensajeria:atender_becas`) solo ve `BECA`; Dirección ve todo; `MIEMBRO_COMITE` sin permisos recibe `403`; Coordinador filtrando por programa ajeno recibe `403`; Finanzas filtrando por `POSTULACION` recibe `403`.
  - `ObtenerConsultaEquipo`: incluye `NotaInternaCierre` y `UrlEntidadAsociada`; rechaza `403` fuera de alcance o sin permiso; rechaza `404` inexistente.
  - `ResponderConsultaEquipo`: orden estricto `PERSISTIDO → TIEMPO_REAL → BUS → AVISO_OFFLINE`; transición `ABIERTA → RESPONDIDA`; cuando solicitante está **desconectado** despacha aviso offline con `UrlConsulta` y sin PII; cuando solicitante está **conectado** NO despacha aviso offline; fallo del despachador offline no revierte BD; `VersionEsperada` desactualizada lanza `409 CONCURRENCY_CONFLICT`; prioridad `403` sobre `409` para operador sin acceso en consulta cerrada; rechazo `409 CONSULTA_CERRADA` y validación de borde `2000`/`2001`.
  - `CerrarConsulta`: cambia a `CERRADA`, guarda `UsuarioCierreId`/`FechaCierreUtc`/`NotaInternaCierre`, emite `NotificarConsultaCerradaAsync` y `PublicarConsultaCerradaAsync`; rechaza `409 CONCURRENCY_CONFLICT` con `VersionEsperada` desactualizada; prioridad `403` sobre `409`; rechaza nota `501` caracteres (`400`) y acepta `500`.
- [x] **2.8** Compuerta Grupo 2:
  - `dotnet build Apps/services/ms-plt/tests/Ascenso.Plataforma.Application.Tests/Ascenso.Plataforma.Application.Tests.csproj -c Release --warnaserror --no-restore`
  - `dotnet test Apps/services/ms-plt/tests/Ascenso.Plataforma.Application.Tests/Ascenso.Plataforma.Application.Tests.csproj -c Release --no-build`

---

## Grupo 3 — Infraestructura (`Ascenso.Plataforma.Infrastructure` + `IntegrationTests` de BD/Bus/Correo)

- [x] **3.1** Actualizar `Apps/services/ms-plt/Ascenso.Plataforma.Infrastructure/Persistence/Configuraciones/ConsultaConfiguracion.cs` mapeando `UsuarioCierreId` (`usuario_cierre_id`), `FechaCierreUtc` (`fecha_cierre_utc`) y `NotaInternaCierre` (`nota_interna_cierre`, `HasMaxLength(500)`).
- [x] **3.2** Generar migración aditiva EF Core:
  - `dotnet ef migrations add AgregarMetadatosCierreConsulta --project Apps/services/ms-plt/Ascenso.Plataforma.Infrastructure/Ascenso.Plataforma.Infrastructure.csproj --startup-project Apps/services/ms-plt/Ascenso.Plataforma.Api/Ascenso.Plataforma.Api.csproj --output-dir Persistence/Migrations`
  - Limpiar `IDE0005`, `IDE0161` y `CA1861` en el archivo `.cs` generado.
- [x] **3.3** Implementar `ListarBandejaEquipoAsync` y `ObtenerNombresSolicitantesAsync` en `Apps/services/ms-plt/Ascenso.Plataforma.Infrastructure/Persistence/Repositorios/ConsultaRepository.cs`:
  - `ListarBandejaEquipoAsync`: `AsNoTracking()`, filtra por `tiposPermitidos`, por `programaIdsPermitidos` (si no es `null`), por `estado` y `programaIdFiltro`, ordena `OrderByDescending(c => c.FechaUltimoMensaje).ThenByDescending(c => c.Id)` y pagina.
  - `ObtenerNombresSolicitantesAsync`: consulta en lote `_dbContext.Usuarios.AsNoTracking().Include(u => u.Persona)` resolviendo por `KeycloakSubjectId` o `Id` sin fallar si faltan registros.
- [x] **3.4** Implementar `Apps/services/ms-plt/Ascenso.Plataforma.Infrastructure/Adapters/Correo/DespachadorAvisoRespuestaOffline.cs` (con `[LoggerMessage]` en `partial class`):
  - Reutiliza `IResolvedorDestinatarioCorreo` + `IServicioCorreoElectronico` existentes.
  - Compone asunto y cuerpo genéricos **sin PII ni datos socioeconómicos**, indicando únicamente que el equipo respondió la consulta sobre su postulación/beca e incluyendo `solicitud.UrlConsulta`.
  - Si el destinatario no existe o está inactivo, registra log `Information` sin lanzar excepción.
- [x] **3.5** Extender `PublicadorEventosPlataformaMassTransit.cs` y `PublicadorEventosPlataformaSinOperacion.cs` con `PublicarConsultaCerradaAsync(ConsultaCerradaEvento evento, CancellationToken ct = default)`.
- [x] **3.6** Registrar `IDespachadorAvisoRespuestaOffline` → `DespachadorAvisoRespuestaOffline` en `Apps/services/ms-plt/Ascenso.Plataforma.Infrastructure/DependencyInjection.cs`.
- [x] **3.7** Agregar pruebas de integración de infraestructura:
  - En `Persistencia/MensajeriaConsultasPostgreSqlTests.cs`: probar `ListarBandejaEquipoAsync` (filtros por tipo, programa, estado y paginación), persistencia de metadatos de cierre (`UsuarioCierreId`, `FechaCierreUtc`, `NotaInternaCierre`), `ObtenerNombresSolicitantesAsync` (con usuario existente e inexistente), y concurrencia optimista (`409 CONCURRENCY_CONFLICT`) entre dos operadores cerrando/respondiendo la misma consulta en PostgreSQL 17 real.
  - En `Mensajeria/PublicadorEventosPlataformaMassTransitTests.cs`: probar publicación de `EventoIntegracion<ConsultaCerradaPayload>` sin PII.
- [x] **3.8** Compuerta Grupo 3:
  - `dotnet build Apps/services/ms-plt/Ascenso.Plataforma.sln -c Release --warnaserror --no-restore`
  - `dotnet test Apps/services/ms-plt/tests/Ascenso.Plataforma.ArchitectureTests/Ascenso.Plataforma.ArchitectureTests.csproj -c Release --no-build`
  - `dotnet test Apps/services/ms-plt/tests/Ascenso.Plataforma.IntegrationTests/Ascenso.Plataforma.IntegrationTests.csproj -c Release --no-build --filter "FullyQualifiedName~MensajeriaConsultasPostgreSqlTests|FullyQualifiedName~PublicadorEventosPlataformaMassTransitTests"`

---

## Grupo 4 — API REST Equipo + SignalR + Auditoría de Fábricas + CI (`Ascenso.Plataforma.Api` + `IntegrationTests`)

- [x] **4.1** Actualizar `Apps/services/ms-plt/Ascenso.Plataforma.Api/Seguridad/PoliticasPermisosPlataforma.cs` y `Program.cs`:
  - Agregar `PermisoMensajeriaAtenderBecas = "mensajeria:atender_becas"`, `AtencionMensajeria = "PoliticaAtencionMensajeria"` y helper `RequerirAlgunoDePermisos(params string[] permisos)` (registrando `AtencionMensajeria` en `Program.cs`).
- [x] **4.2** Actualizar componentes SignalR en `Apps/services/ms-plt/Ascenso.Plataforma.Api/Hubs/`:
  - `RegistroPresenciaConsultasEnMemoria.cs`: registrar `(Guid UsuarioId, bool EsEquipoFundacion)` por conexión e implementar `HaySolicitanteConectadoEnConsulta(Guid consultaId, Guid usuarioSolicitanteId)`.
  - `NotificadorTiempoRealConsultasSignalR.cs`: implementar `NotificarConsultaCerradaAsync(...)` emitiendo `EstadoConsultaActualizado` (`EstadoActual = "CERRADA"`) al grupo `consulta:{consultaId}`.
  - `ConsultasHub.cs`:
    - Inyectar `ObtenerConsultaEquipoQueryHandler`, `ResponderConsultaEquipoCommandHandler`, `CerrarConsultaCommandHandler`, `OpcionesSeguridadPlataforma`.
    - Actualizar `UnirseAConsulta(Guid consultaId)`: si el usuario es el titular (`ObtenerConsultaQueryHandler` exitoso), lo une sin exigir 2FA; si falla con `AccesoConsultaDenegadoException`, valida si tiene permiso de atención de mensajería → exige 2FA (`HubException("SEGUNDO_FACTOR_REQUERIDO")` si falta y `Validar2Fa == true`) y valida acceso con `ObtenerConsultaEquipoQueryHandler` antes de unirlo al grupo como `esEquipo = true`.
    - Agregar `ResponderComoEquipo(Guid consultaId, string contenido, int? versionEsperada = null)` y `CerrarConsultaComoEquipo(Guid consultaId, int? versionEsperada = null, string? notaInterna = null)` exigiendo 2FA + delegando en los handlers de Aplicación y traduciendo `DomainException`/`ValidationException` a `HubException(codigo)`.
- [x] **4.3** Crear controlador `Apps/services/ms-plt/Ascenso.Plataforma.Api/Controllers/v1/ConsultasEquipoController.cs`:
  - Atributos de clase: `[ApiController]`, `[Authorize(Policy = PoliticasPermisosPlataforma.AtencionMensajeria)]`, `[TypeFilter(typeof(FiltroSegundoFactorRequerido))]`, `[Route("api/v1/equipo/consultas")]`.
  - `GET /api/v1/equipo/consultas` (`estado?`, `tipoReferencia?`, `programaId?`, `pagina = 1`, `tamanoPagina = 10`) → `200 OK`, `400`, `401`, `403`.
  - `GET /api/v1/equipo/consultas/{consultaId:guid}` → `200 OK`, `401`, `403`, `404`.
  - `POST /api/v1/equipo/consultas/{consultaId:guid}/respuestas` (`ResponderConsultaEquipoSolicitud(string Contenido, int? VersionEsperada = null)`) → `201 Created`, `400`, `401`, `403`, `404`, `409`.
  - `POST /api/v1/equipo/consultas/{consultaId:guid}/cerrar` (`CerrarConsultaSolicitud(int? VersionEsperada = null, string? NotaInterna = null)`) → `200 OK`, `400`, `401`, `403`, `404`, `409`.
- [x] **4.4** Auditar **todas** las fábricas de pruebas en `IntegrationTests` (`PlataformaWebApplicationFactory.cs`, `SwaggerApiTests.cs`, `RolesControllerTests.cs`, `UsuariosInternosControllerTests.cs`, `ComunicacionComiteControllerTests.cs`, `ConsultasControllerYHubTests.cs`, `SeguridadPlataformaTests.cs`, `EnsambladoApiTests.cs`):
  - Registrar `Substitute.For<IDespachadorAvisoRespuestaOffline>()` en `PlataformaWebApplicationFactory.RegistrarDoblesInfraestructuraPorDefecto`.
  - Agregar aserciones de las rutas `/api/v1/equipo/consultas*` en `SwaggerApiTests.cs`.
- [x] **4.5** Crear pruebas de integración HTTP + SignalR real en `Apps/services/ms-plt/tests/Ascenso.Plataforma.IntegrationTests/Controllers/ConsultasEquipoControllerYHubTests.cs` (PostgreSQL 17 real):
  - `GET /api/v1/equipo/consultas`: Coordinador con 2FA ve solo sus `programa_ids` con `urlEntidadAsociada`; Finanzas solo ve `BECA`; `MIEMBRO_COMITE` recibe `403`; operador sin 2FA recibe `401 SEGUNDO_FACTOR_REQUERIDO`.
  - Respuesta en tiempo real (`POST /respuestas` y Hub `ResponderComoEquipo`): persiste en BD, pasa `ABIERTA → RESPONDIDA`, difunde `MensajeRecibido` y `EstadoConsultaActualizado` simultáneamente al postulante y a un segundo operador conectados al grupo.
  - Notificación offline sin PII: cuando el postulante está desconectado, se invoca `IServicioCorreoElectronico` con enlace al portal y sin texto sensible/PII; cuando el postulante está conectado, no se envía correo offline.
  - Cierre con `NotaInterna` + concurrencia `409 CONCURRENCY_CONFLICT`: Operador A cierra con `versionEsperada = 1` (difunde `EstadoConsultaActualizado = CERRADA`), Operador B intenta cerrar/responder con `versionEsperada = 1` y recibe `409 CONCURRENCY_CONFLICT`; la vista del postulante (`GET /api/v1/consultas/{id}`) no expone `notaInternaCierre`.
  - Seguridad en Hub: evaluador sin permiso recibe `HubException("ACCESO_CONSULTA_DENEGADO")`; operador sin 2FA recibe `HubException("SEGUNDO_FACTOR_REQUERIDO")`.
- [x] **4.6** Verificación final obligatoria (5 pasos exactos de `.github/workflows/ci-cd.yml` + OpenSpec):
  - `dotnet restore Apps/services/ms-plt/Ascenso.Plataforma.sln --locked-mode`
  - `dotnet build Apps/services/ms-plt/Ascenso.Plataforma.sln --no-restore --configuration Release --warnaserror`
  - `dotnet format Apps/services/ms-plt/Ascenso.Plataforma.sln --verify-no-changes --no-restore --include <archivos-tocados> --verbosity minimal`
  - `dotnet test Apps/services/ms-plt/Ascenso.Plataforma.sln --no-build --no-restore --configuration Release --filter "FullyQualifiedName!~IntegrationTests"`
  - `dotnet test Apps/services/ms-plt/tests/Ascenso.Plataforma.IntegrationTests/Ascenso.Plataforma.IntegrationTests.csproj --no-build --no-restore --configuration Release`
  - `git diff --check` y `openspec validate rf32-2-int1-msplt --strict`

---

## Correcciones de Auditoría

- [x] **A.1** Dominio (`ConsultaDominioTests.cs`): agregar pruebas de borde inferior (`499` caracteres en nota interna), `actorId` vacío (`400`), prioridad `409 CONSULTA_CERRADA` sobre nota excedida (`> 500`) y `RegistrarRespuestaEquipo` en consulta ya `RESPONDIDA` preservando `CoordinadorAsignadoId`.
- [x] **A.2** Aplicación (`BandejaEquipoConsultasApplicationTests.cs`): agregar pruebas de borde inferior (`1999`/`499`), contenido vacío/espacios (`400`), consulta inexistente (`404`) en responder y cerrar, cierre sobre consulta ya `CERRADA` (`409 CONSULTA_CERRADA`), tolerancia a fallos post-commit en `CerrarConsulta`, y operador con roles `DIRECCION` + `COORDINADOR_PROGRAMA` sin `programa_ids` con alcance global.
- [x] **A.3** Infraestructura (`DespachadorAvisoRespuestaOfflineTests.cs`): cubrir destinatario inexistente/inactivo sin lanzar excepción y encolado vía `IBackgroundJobClient` cuando Hangfire está disponible.
- [x] **A.4** API (`ConsultasEquipoController.cs` + `SwaggerApiTests.cs`): permitir cuerpo vacío en `POST /api/v1/equipo/consultas/{consultaId}/cerrar` (`EmptyBodyBehavior.Allow`) y verificar esquemas OpenAPI de los 4 nuevos contratos.
- [x] **A.5** Integración (`ConsultasEquipoControllerYHubTests.cs`): validar explícitamente el filtro combinado `?estado=ABIERTA&programaId=P1` con consultas `ABIERTA` y `CERRADA` coexistentes en `P1` (Escenario 1 de `spec.md`).
