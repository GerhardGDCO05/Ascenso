# Tareas de Implementación: HU 37.2 — Ciclo de Vida de Usuarios Internos, Alcance por Programa y 2FA Obligatorio (`rf37-2-int1-msplt`)

> **Regla operativa:** ejecutar estrictamente grupo por grupo. No tocar `ms-postulaciones`, `ms-prg`, `ms-becas` ni `deploy/keycloak/ascenso-realm.json`. Seguir `docs/est_ndar_de_testing_net_ddd_hexagonal .md`, `docs/est_ndar_de_permisos_y_realm.md` y el estándar de verificación CI.

---

## 1. Dominio de Usuarios Internos: `Persona`, `Usuario`, `AsignacionRol`, excepciones, eventos, puertos y pruebas puras

- [x] 1.1 **Crear excepciones de dominio (`Ascenso.Plataforma.Domain/Excepciones/`):**
  - `UsuarioNoEncontradoException` (`404 USUARIO_NO_ENCONTRADO`).
  - `UsuarioDuplicadoException` (`409 USUARIO_DUPLICADO`).
  - `AutoDesactivacionNoPermitidaException` (`409 AUTO_DESACTIVACION_NO_PERMITIDA`).
  - `UltimoDireccionActivoException` (`409 ULTIMO_DIRECCION_ACTIVO`).
  - `AlcanceProgramaRequeridoException` (`400 ALCANCE_PROGRAMA_REQUERIDO`).
  - `ProgramaNoEncontradoException` (`400 PROGRAMA_NO_ENCONTRADO`).
  - `TransicionEstadoUsuarioInvalidaException` (`409 TRANSICION_ESTADO_INVALIDA`).

- [x] 1.2 **Crear enums, entidades, agregado `Usuario` y eventos (`Ascenso.Plataforma.Domain/Identidad/`):**
  - `Enums/TipoUsuario.cs` (`Interno`, `EnlaceInstitucional`), `Enums/EstadoUsuario.cs` (`PendienteActivacion`, `Activo`, `Inactivo`), `Enums/AlcanceRol.cs` (`Global`, `Programa`).
  - `Entidades/Persona.cs` (`EntidadAuditable`, sin setters públicos: `Nombres`, `Apellidos`, `Email`, `TipoDocumento`, `NumeroDocumento`, `Telefono`).
  - `Entidades/AsignacionRol.cs` (sin setters públicos: `Id`, `UsuarioId`, `RolId`, `CodigoRol`, `Alcance`, `ProgramaBecaId`, `FechaAsignacionUtc`).
  - `Eventos/UsuarioInternoCreadoEvento.cs`, `Eventos/UsuarioInternoRolesActualizadosEvento.cs` y `Eventos/UsuarioInternoDesactivadoEvento.cs` (`EventoDominio` con `EventId` UUIDv7, sin secretos ni contraseñas).
  - `Agregados/Usuario.cs` (`AggregateRoot`, sin setters públicos):
    - `RegistrarInterno(...)`: valida email normalizado, al menos un rol asignado, exige al menos un `ProgramaBecaId` cuando el rol requiere alcance por programa (`COORDINADOR_PROGRAMA` / `MIEMBRO_COMITE`), calcula `Requiere2FA = solicitar2FA || roles.Any(r => r.Exige2FA || tienePermisoSensible)`, crea en `EstadoUsuario.PendienteActivacion`, `Version = 1` y registra `UsuarioInternoCreadoEvento`.
    - `VincularKeycloakSubject(string keycloakSubjectId)`: guarda `KeycloakSubjectId` devuelto por Keycloak sin duplicar eventos.
    - `ActualizarAsignaciones(...)`: valida roles + alcance por programa, recalcula `Requiere2FA`, actualiza `_asignaciones` incrementalmente, llama `ActualizarAuditoria` (incrementa `Version`) y emite `UsuarioInternoRolesActualizadosEvento` (con `RequiereRevocacionSesiones = true` si se revocaron roles/programas o cambió `Requiere2FA`).
    - `Desactivar(Guid actorId, string? motivo, DateTimeOffset ahoraUtc)`: rechaza si `Id == actorId` (`AutoDesactivacionNoPermitidaException`) o si ya está `Inactivo` (`TransicionEstadoUsuarioInvalidaException`), cambia a `EstadoUsuario.Inactivo` sin borrar datos, incrementa `Version` y emite `UsuarioInternoDesactivadoEvento`.
    - `Activar(Guid actorId, DateTimeOffset ahoraUtc)`: permite pasar de `PendienteActivacion` o `Inactivo` a `Activo`, incrementa `Version`.
    - `PoseeRol(string codigoRol)` y `ObtenerProgramasAsignados()`.

- [x] 1.3 **Crear puertos (`Ascenso.Plataforma.Domain/Interfaces/`):**
  - `IUsuarioRepository.cs`: `ListarInternosAsync` (con filtros `estado`, `codigoRol`, `programaId` y paginación), `ObtenerPorIdAsync`, `ObtenerPorEmailNormalizadoAsync`, `ExisteConEmailNormalizadoAsync`, `ContarActivosConRolAsync(string codigoRol, Guid? excluirUsuarioId = null)`, `AgregarAsync`.
  - `ISincronizadorUsuariosKeycloak.cs`: records `SolicitudCreacionUsuarioKeycloak`, `SolicitudActualizacionUsuarioKeycloak`, `ResultadoUsuarioKeycloak` (`KeycloakSubjectId`), y métodos `CrearUsuarioAsync`, `ActualizarUsuarioAsync`, `DesactivarUsuarioAsync`, `ActivarUsuarioAsync`.
  - `IValidadorProgramasClient.cs`: `ValidarExistenciaProgramasAsync(IReadOnlyCollection<Guid> programaIds, CancellationToken ct = default)`.
  - Extender `IPublicadorEventosPlataforma.cs` con `PublicarUsuarioInternoCreadoAsync`, `PublicarUsuarioInternoRolesActualizadosAsync` y `PublicarUsuarioInternoDesactivadoAsync`.

- [x] 1.4 **Crear pruebas puras de dominio (`Domain.Tests/Identidad/UsuarioInternoDominioTests.cs`) y verificar `Domain.Tests` + `ArchitectureTests`:**
  - Alta de coordinador con `programaIds` -> `PendienteActivacion`, `Requiere2FA == true`, `Version == 1`, emite `UsuarioInternoCreadoEvento` con `EventId` UUIDv7.
  - Alta con rol personalizado que incluye permiso sensible (`desembolsos:confirmar` o `rubricas:gestionar`) -> `Requiere2FA == true` automáticamente aunque `Exige2FA == false`.
  - Alta de `ENLACE_UNIVERSIDAD` sin permisos sensibles -> `Requiere2FA == false`.
  - Alta de `COORDINADOR_PROGRAMA` o `MIEMBRO_COMITE` sin `programaIds` -> `AlcanceProgramaRequeridoException` (`400`).
  - Auto-desactivación (`usuario.Id == actorId`) -> `AutoDesactivacionNoPermitidaException` (`409`); desactivar usuario ya inactivo -> `TransicionEstadoUsuarioInvalidaException` (`409`).
  - Actualización de asignaciones revocando un programa o rol -> incrementa `Version` y marca `RequiereRevocacionSesiones == true`.
  - Ejecutar `Domain.Tests` y `ArchitectureTests` en `Release --warnaserror`.

---

## 2. Aplicación: DTOs, payloads de integración, queries, comandos y pruebas unitarias

- [x] 2.1 **Crear DTOs, mapeador y payloads de integración (`Ascenso.Plataforma.Application/`):**
  - `Identidad/DTOs/UsuarioInternoDtos.cs` (`AsignacionRolSolicitudDto`, `AsignacionRolDto`, `UsuarioInternoResumenDto`, `UsuarioInternoDto`, `ListaPaginadaDto<T>`) y `Identidad/DTOs/UsuarioInternoMapeador.cs`.
  - `IntegracionEventos/UsuarioInternoEventosPayloads.cs`: `UsuarioInternoCreadoPayload`, `UsuarioInternoRolesActualizadosPayload`, `UsuarioInternoDesactivadoPayload` con métodos `CrearSobreIntegracion(...)` (`Producer = "ms-plt"`, camelCase, cero contraseñas/secretos).

- [x] 2.2 **Implementar queries y comandos CQRS-Lite (`Ascenso.Plataforma.Application/Identidad/`) y registrar en `DependencyInjection.cs`:**
  - `Consultas/ListarUsuariosInternos/ListarUsuariosInternosQuery.cs` + `Handler` (paginación estricta `Pagina`, `TamanoPagina`).
  - `Consultas/ObtenerUsuarioInterno/ObtenerUsuarioInternoQuery.cs` + `Handler` (`404 USUARIO_NO_ENCONTRADO`).
  - `Comandos/RegistrarUsuarioInterno/RegistrarUsuarioInternoCommand.cs` + `Validator` + `Handler`: valida email único (`409 USUARIO_DUPLICADO`), resuelve roles en `IRolRepository` + códigos sensibles en `IPermisoRepository`, valida `programaIds` vía `IValidadorProgramasClient`, crea `Persona` + `Usuario`, persiste en transacción (BD primero -> Keycloak después -> guardar `keycloakSubjectId`), y publica auditoría `RF-35` + `UsuarioInternoCreadoEvento`.
  - `Comandos/ActualizarAsignacionesUsuario/ActualizarAsignacionesUsuarioCommand.cs` + `Validator` + `Handler`: valida `VersionEsperada` (`409 CONCURRENCY_CONFLICT`), roles y `programaIds`, protege contra quitar `DIRECCION` al último usuario activo de `DIRECCION` (`409 ULTIMO_DIRECCION_ACTIVO`), actualiza BD primero -> sincroniza Keycloak después, y publica auditoría + evento.
  - `Comandos/DesactivarUsuarioInterno/DesactivarUsuarioInternoCommand.cs` + `Validator` + `Handler`: valida `VersionEsperada`, auto-desactivación (`409`), último `DIRECCION` activo (`409`), persiste `INACTIVO` primero -> desactiva + revoca sesiones en Keycloak después, y publica auditoría + evento.
  - `Comandos/ActivarUsuarioInterno/ActivarUsuarioInternoCommand.cs` + `Validator` + `Handler`: activa cuenta en BD y Keycloak con control optimista `VersionEsperada` y auditoría `RF-35`.
  - Registrar todos los handlers en `Application/DependencyInjection.cs` y actualizar `InyeccionDependenciasTests.cs`.

- [x] 2.3 **Crear pruebas unitarias en `Application.Tests/Identidad/GestionUsuariosInternosApplicationTests.cs`:**
  - Fakes en memoria para `IUsuarioRepository`, `IRolRepository`, `IPermisoRepository` y `IUnitOfWork` transaccional, `RelojFijo`, y Spies para `ISincronizadorUsuariosKeycloak`, `IValidadorProgramasClient`, `IPublicadorAuditoria` e `IPublicadorEventosPlataforma`.
  - Casos: alta exitosa de coordinador con `programaIds` y 2FA, alta con correo duplicado `409`, alta con programa inexistente `400 PROGRAMA_NO_ENCONTRADO`, fallo de Keycloak `503` con rollback sin persistir, actualización de asignaciones quitando rol `DIRECCION` al último activo `409 ULTIMO_DIRECCION_ACTIVO`, concurrencia `VersionEsperada` `409 CONCURRENCY_CONFLICT`, auto-desactivación `409`, desactivación del último `DIRECCION` activo `409`, desactivación válida revocando sesiones en Keycloak y conservando registro en BD, activación OK, y serialización sin secretos de payloads.
  - Ejecutar `Application.Tests` y `ArchitectureTests` en `Release --warnaserror`.

---

## 3. Infraestructura: EF Core + migración + Keycloak Usuarios HTTP + Validador Programas HTTP + MassTransit + pruebas reales

- [x] 3.1 **Configurar persistencia PostgreSQL y migración (`Ascenso.Plataforma.Infrastructure/Persistence/`):**
  - Configuraciones EF Core (`PersonaConfiguracion.cs`, `UsuarioConfiguracion.cs`, `AsignacionRolConfiguracion.cs`) en esquema `plataforma`: índices `ux_usuarios_email_normalizado`, `ux_usuarios_persona_id`, índice filtrado `ux_usuarios_keycloak_subject_id`, `Version` como `IsConcurrencyToken()`, `ValueGeneratedNever()` y enums como `VARCHAR` en MAYÚSCULAS (`PENDIENTE_ACTIVACION`, `ACTIVO`, `INACTIVO`, `INTERNO`, `ENLACE_INSTITUCIONAL`, `GLOBAL`, `PROGRAMA`).
  - Agregar `DbSet<Persona>`, `DbSet<Usuario>`, `DbSet<AsignacionRol>` en `PlataformaDbContext.cs` y traducir `ux_usuarios_email_normalizado` -> `UsuarioDuplicadoException` en `TraductorExcepcionesPersistencia.cs`.
  - Implementar `Repositorios/UsuarioRepository.cs`.
  - Generar migración EF Core `AgregarUsuariosInternosYAsignaciones` en `Persistence/Migrations/`.

- [x] 3.2 **Implementar adaptadores HTTP y MassTransit (`Ascenso.Plataforma.Infrastructure/Adapters/`):**
  - `Keycloak/SincronizadorUsuariosKeycloakHttp.cs` (token `client_credentials`, `POST /admin/realms/{realm}/users` con `requiredActions` `UPDATE_PASSWORD`/`CONFIGURE_TOTP` y `attributes.programa_ids`, asignación de realm roles, actualización de atributos/roles/logout en revocación, desactivación `enabled = false` + `POST .../logout`; fail-closed `503`) y `SincronizadorUsuariosKeycloakSinOperacion.cs`.
  - `Programas/OpcionesProgramasExternos.cs` (`ServiciosExternos:Programas`: `Habilitado`, `UrlBase`, `TimeoutSegundos = 3`), `ValidadorProgramasHttpClient.cs` (`GET /internal/v1/programas/{id}/disponibilidad`, `404` -> `ProgramaNoEncontradoException`, error/timeout -> `503`) y `ValidadorProgramasSinOperacion.cs`.
  - Actualizar `PublicadorEventosPlataformaMassTransit.cs` y `PublicadorEventosPlataformaSinOperacion.cs` con los 3 nuevos eventos de usuarios internos.
  - Registrar todo en `Infrastructure/DependencyInjection.cs` y agregar defaults seguros (`ServiciosExternos:Programas:Habilitado = false`) en `Ascenso.Plataforma.Api/appsettings.json`.

- [x] 3.3 **Crear pruebas reales en `IntegrationTests` (PostgreSQL 17, WireMock.Net y MassTransit.Testing):**
  - `Persistencia/UsuariosInternosPostgreSqlTests.cs`: migración aplicada, persistencia y recarga de `Persona` + `Usuario` + `AsignacionRol`, correo duplicado real -> `UsuarioDuplicadoException` (`409`), concurrencia optimista real con 2 contextos -> `ExcepcionConflictoConcurrencia` (`409`), conteo de `DIRECCION` activos y preservación lógica de registros `INACTIVO`.
  - `Adapters/SincronizadorUsuariosKeycloakHttpTests.cs` (`WireMock.Net`): creación con `CONFIGURE_TOTP` + `programa_ids` + roles, desactivación `enabled = false` + `logout`, y fallo HTTP `500` -> `503`.
  - `Adapters/ValidadorProgramasHttpClientTests.cs` (`WireMock.Net`): `200 OK` válido, `404` -> `ProgramaNoEncontradoException` (`400`), y `503`/error -> `DependenciaNoDisponibleException` (`503`).
  - Actualizar `Mensajeria/PublicadorEventosPlataformaMassTransitTests.cs` verificando publicación de `UsuarioInternoCreadoPayload` y `UsuarioInternoDesactivadoPayload`.
  - Ejecutar pruebas filtradas en `Release` con Docker activo.

---

## 4. API REST PBAC+2FA, OpenAPI, auditoría de fábricas y verificación CI integral

- [x] 4.1 **Exponer `UsuariosInternosController` (`Ascenso.Plataforma.Api/Controllers/v1/UsuariosInternosController.cs`):**
  - `[Authorize(Policy = PoliticasPermisosPlataforma.AsignacionRoles)]` (`usuarios:asignar_roles`) + `[TypeFilter(typeof(FiltroSegundoFactorRequerido))]` (`401 SEGUNDO_FACTOR_REQUERIDO`).
  - Rutas: `GET /api/v1/usuarios-internos`, `GET /api/v1/usuarios-internos/{usuarioId:guid}`, `POST /api/v1/usuarios-internos`, `PUT /api/v1/usuarios-internos/{usuarioId:guid}/asignaciones`, `POST /api/v1/usuarios-internos/{usuarioId:guid}/desactivar`, `POST /api/v1/usuarios-internos/{usuarioId:guid}/activar`.

- [x] 4.2 **Actualizar `PlataformaWebApplicationFactory` y auditar todas las fábricas de `IntegrationTests`:**
  - Registrar dobles de `IUsuarioRepository`, `ISincronizadorUsuariosKeycloak` e `IValidadorProgramasClient` en `PlataformaWebApplicationFactory` y verificar todas las fábricas de `IntegrationTests`.

- [x] 4.3 **Crear pruebas HTTP (`Controllers/UsuariosInternosControllerTests.cs`) y actualizar `SwaggerApiTests.cs`:**
  - `POST /api/v1/usuarios-internos` con 2FA + `usuarios:asignar_roles` -> `201 Created`, persiste en PostgreSQL 17, llama a Keycloak con `CONFIGURE_TOTP` + `programa_ids` y publica auditoría + evento.
  - Sin 2FA (`amr`/`acr` ausente) -> `401 SEGUNDO_FACTOR_REQUERIDO`.
  - Usuario con 2FA pero sin `usuarios:asignar_roles` (`ADMIN_FINANCIERO` / `MIEMBRO_COMITE`) -> `403 Forbidden`.
  - Correo duplicado -> `409 USUARIO_DUPLICADO`; `COORDINADOR_PROGRAMA` sin `programaIds` -> `400 ALCANCE_PROGRAMA_REQUERIDO`; programa inexistente -> `400 PROGRAMA_NO_ENCONTRADO`.
  - `POST .../desactivar` sobre sí mismo -> `409 AUTO_DESACTIVACION_NO_PERMITIDA`; sobre último `DIRECCION` activo -> `409 ULTIMO_DIRECCION_ACTIVO`; sobre tercero válido -> `200 OK` (`INACTIVO`, revoca sesiones en Keycloak, registro intacto en `GET`).
  - `PUT .../asignaciones` con versión obsoleta -> `409 CONCURRENCY_CONFLICT`; con versión actual -> `200 OK`.
  - `SwaggerApiTests.cs`: verificar rutas `/api/v1/usuarios-internos`, `/api/v1/usuarios-internos/{usuarioId}`, `/api/v1/usuarios-internos/{usuarioId}/asignaciones`, `/api/v1/usuarios-internos/{usuarioId}/desactivar`, `/api/v1/usuarios-internos/{usuarioId}/activar` y sus esquemas de request/DTO.

- [x] 4.4 **Verificación CI completa:**
  - Ejecutar los 5 pasos exactos de `.github/workflows/ci-cd.yml` sobre `Apps/services/ms-plt/Ascenso.Plataforma.sln` (`restore --locked-mode`, `build Release --warnaserror`, `format --verify-no-changes --no-restore`, unit+arch tests, integration tests con Docker), más `git diff --check` y `openspec validate rf37-2-int1-msplt --strict`.
