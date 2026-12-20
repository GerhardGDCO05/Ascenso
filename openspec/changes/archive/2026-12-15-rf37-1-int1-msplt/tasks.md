# Tareas de Implementación: HU 37.1 — Gestión Dinámica de Roles y Permisos Granulares (`rf37-1-int1-msplt`)

> **Regla operativa:** ejecutar estrictamente grupo por grupo. No tocar `ms-postulaciones`, `ms-prg`, `ms-becas` ni `deploy/keycloak/ascenso-realm.json`. Seguir `docs/est_ndar_de_testing_net_ddd_hexagonal .md`, `docs/est_ndar_de_permisos_y_realm.md` y el estándar de verificación CI.

---

## 1. Dominio RBAC: `Permiso`, `Rol`, `CatalogoRbacSistema`, excepciones, puertos y pruebas puras

- [x] 1.1 **Crear excepciones de dominio RBAC (`Ascenso.Plataforma.Domain/Excepciones/`):**
  - `RolNoEncontradoException` (`404 ROL_NO_ENCONTRADO`).
  - `RolDuplicadoException` (`409 ROL_DUPLICADO`).
  - `RolSistemaProtegidoException` (`409 ROL_SISTEMA_PROTEGIDO`).
  - `PermisosInvalidosException` (`400 PERMISOS_INVALIDOS`).

- [x] 1.2 **Crear entidades, agregado `Rol` y evento `RolPermisosActualizadoEvento` (`Ascenso.Plataforma.Domain/Rbac/`):**
  - `Entidades/Permiso.cs` (`EntidadAuditable`, sin setters públicos: `Codigo` formato `recurso:accion`, `Nombre`, `Descripcion`, `Modulo`, `EsSensible`).
  - `Entidades/RolPermiso.cs` (asociación inmutable `RolId`, `PermisoId`, `CodigoPermiso`, `FechaAsignacionUtc`).
  - `Eventos/RolPermisosActualizadoEvento.cs` (`EventoDominio` con `EventId` UUIDv7: `RolId`, `CodigoRol`, `NombreRol`, `TipoOperacion` (`"CREADO"` / `"ACTUALIZADO"` / `"ELIMINADO"`), `ActorId`, `VersionAgregado`, `PermisosAntes`, `PermisosDespues`, `PermisosAgregados`, `PermisosRevocados`, `RequiereRevocacionSesiones`, `FechaCambio`).
  - `Agregados/Rol.cs` (`AggregateRoot`, sin setters públicos):
    - Propiedades: `Codigo`, `Nombre`, `NombreNormalizado`, `Descripcion`, `EsSistema`, `Exige2FA`, `Activo`, `Permisos` (`IReadOnlyCollection<RolPermiso>`).
    - `CrearPersonalizado(...)`: valida nombre no vacío (máx. 100), genera/normaliza `Codigo` en `MAYUSCULAS_CON_GUION_BAJO`, exige al menos 1 permiso (`PermisosInvalidosException`), crea con `EsSistema = false`, `Version = 1` y registra `RolPermisosActualizadoEvento` (`"CREADO"`).
    - `CrearDeSistema(...)`: fábrica para semilla oficial con `Id` determinista y `EsSistema = true`.
    - `Actualizar(...)`: valida nombre/descripción y al menos 1 permiso; protege `Exige2FA` en los 6 roles `RN-PLT-01` (`RolSistemaProtegidoException` si intenta desactivar 2FA en un rol interno obligatorio); calcula `PermisosAntes`, `PermisosDespues`, `PermisosAgregados`, `PermisosRevocados` y `RequiereRevocacionSesiones` (si algún permiso revocado tiene `EsSensible == true`); llama `ActualizarAuditoria(actorId, ahoraUtc)` (incrementa `Version`) y emite `RolPermisosActualizadoEvento` (`"ACTUALIZADO"`).
    - `AsegurarEliminable()`: lanza `RolSistemaProtegidoException` si `EsSistema == true`; de lo contrario registra `RolPermisosActualizadoEvento` (`"ELIMINADO"`).

- [x] 1.3 **Crear catálogo semilla oficial (`Rbac/Servicios/CatalogoRbacSistema.cs`) y puertos (`Domain/Interfaces/`):**
  - `CatalogoRbacSistema`: define constantes y semillas deterministas (UUIDs fijos) de permisos atómicos en formato `recurso:accion` (`convocatorias:*`, `programas:*`, `postulaciones:*`, `evaluaciones:calificar`, `evaluaciones:registrar_propia`, `evaluaciones:aprobar_beca`, `evaluaciones:rechazar_beca`, `rubricas:gestionar`, `mensajeria:atender_postulaciones`, `mensajeria:atender_becas`, `desembolsos:confirmar`, `calendario:gestionar`, `auditoria:leer`, `roles:gestionar`, `usuarios:asignar_roles`) y los **9 roles base** (`DIRECCION`, `COORDINADOR_PROGRAMA`, `MIEMBRO_COMITE`, `ADMIN_FINANCIERO`, `AUDITOR_INTERNO`, `AUDITOR_EXTERNO` con `Exige2FA = true`; `ENLACE_UNIVERSIDAD`, `POSTULANTE`, `BECARIO` con `Exige2FA = false`).
  - `IRolRepository.cs`, `IPermisoRepository.cs`, `ISincronizadorRolesKeycloak.cs` (con record `SolicitudSincronizacionRolKeycloak`), `IPublicadorEventosPlataforma.cs`.

- [x] 1.4 **Crear pruebas unitarias puras (`Domain.Tests/Rbac/RolPermisosDominioTests.cs`) y ejecutar `Domain.Tests` + `ArchitectureTests`:**
  - Creación de rol personalizado con permisos válidos -> `EsSistema == false`, `Version == 1`, código normalizado, emite `RolPermisosActualizadoEvento` (`CREADO`, `EventId` UUIDv7).
  - Creación sin permisos -> `PermisosInvalidosException` (`400`).
  - Actualización agregando y revocando permiso sensible -> incrementa `Version`, calcula diff exacto `PermisosAgregados`/`PermisosRevocados`, `RequiereRevocacionSesiones == true`.
  - Intento de eliminar rol de sistema o desactivar 2FA en rol `RN-PLT-01` -> `RolSistemaProtegidoException` (`409`).
  - Invariantes de `CatalogoRbacSistema`: 9 roles de sistema, 6 con `Exige2FA == true` y 3 con `Exige2FA == false`, `ADMIN_FINANCIERO` sin `rubricas:gestionar`, `MIEMBRO_COMITE` con `evaluaciones:registrar_propia` y sin `roles:gestionar` ni `rubricas:gestionar`.
  - Ejecutar `Domain.Tests` y `ArchitectureTests` en `Release --warnaserror`.

---

## 2. Aplicación: DTOs, consultas, comandos RBAC, sobre de integración y pruebas unitarias

- [x] 2.1 **Crear DTOs, mapeador y payload de integración (`Ascenso.Plataforma.Application/`):**
  - `Rbac/DTOs/RbacDtos.cs` (`PermisoDto`, `RolDto`, `RolResumenDto`) y `Rbac/DTOs/RbacMapeador.cs`.
  - `IntegracionEventos/RolPermisosActualizadoPayload.cs` con `CrearSobreIntegracion(RolPermisosActualizadoEvento)` (`Producer = "ms-plt"`, `AccionEsperada = "REGISTRAR_AUDITORIA_ROL_PERMISOS"`, propiedades camelCase `rolId`, `codigoRol`, `nombreRol`, `tipoOperacion`, `actorId`, `permisosAntes`, `permisosDespues`, `permisosAgregados`, `permisosRevocados`, `requiereRevocacionSesiones`, `fechaCambioUtc`).

- [x] 2.2 **Implementar consultas y comandos CQRS-Lite (`Ascenso.Plataforma.Application/Rbac/`) y registrar en `DependencyInjection.cs`:**
  - `Consultas/ListarPermisos/ListarPermisosQueryHandler.cs`
  - `Consultas/ListarRoles/ListarRolesQueryHandler.cs`
  - `Consultas/ObtenerRol/ObtenerRolQuery.cs` + `ObtenerRolQueryHandler.cs` (`404 ROL_NO_ENCONTRADO`)
  - `Comandos/CrearRol/CrearRolCommand.cs` + `Validator` (nombre obligatorio, al menos 1 código de permiso) + `Handler`: valida unicidad por nombre/código (`409 ROL_DUPLICADO`), resuelve permisos contra `IPermisoRepository` (`400 PERMISOS_INVALIDOS` si alguno no existe), sincroniza con `ISincronizadorRolesKeycloak`, persiste en `IUnitOfWork` y publica auditoría `RF-35` + `RolPermisosActualizadoEvento`.
  - `Comandos/ActualizarRol/ActualizarRolCommand.cs` + `Validator` + `Handler`: valida `VersionEsperada` (`409 CONCURRENCY_CONFLICT`), unicidad si cambió el nombre (`409 ROL_DUPLICADO`), permisos válidos (`400`), actualiza el agregado, sincroniza con `ISincronizadorRolesKeycloak` (propagando `RequiereRevocacionSesiones`), persiste traduciendo `ExcepcionConflictoConcurrencia` a `CONCURRENCY_CONFLICT` (`409`) y publica auditoría + evento.
  - `Comandos/EliminarRol/EliminarRolCommand.cs` + `Validator` + `Handler`: protege roles base (`409 ROL_SISTEMA_PROTEGIDO`), sincroniza eliminación en Keycloak, elimina en repositorio y publica auditoría + evento.
  - Registrar todos los handlers en `Application/DependencyInjection.cs` y verificar resolución en `InyeccionDependenciasTests.cs`.

- [x] 2.3 **Crear pruebas unitarias en `Application.Tests/Rbac/GestionRolesApplicationTests.cs`:**
  - Fakes en memoria para `IRolRepository` e `IPermisoRepository`, `RelojFijo` determinista, Spy para `ISincronizadorRolesKeycloak`, `IPublicadorAuditoria` e `IPublicadorEventosPlataforma`.
  - Casos: crear rol personalizado OK, nombre duplicado `409`, permiso inexistente `400`, lista vacía `ValidationException`, actualizar rol agregando/revocando permiso sensible (verifica `RequiereRevocacionSesiones == true` en Keycloak y diff en evento), edición con `VersionEsperada` obsoleta o concurrencia en `UnitOfWork` → `409 CONCURRENCY_CONFLICT`, eliminar rol sistema → `409 ROL_SISTEMA_PROTEGIDO`, eliminar rol personalizado OK, fallo de Keycloak → `503 DEPENDENCIA_NO_DISPONIBLE` sin persistir, y serialización sin secretos de `RolPermisosActualizadoPayload`.
  - Ejecutar `Application.Tests` en `Release --warnaserror`.

---

## 3. Infraestructura: EF Core + migración inicial + semilla + Keycloak HTTP + MassTransit + pruebas reales

- [x] 3.1 **Configurar persistencia PostgreSQL y migración inicial (`Ascenso.Plataforma.Infrastructure/Persistence/`):**
  - Configuraciones EF Core (`Configuraciones/PermisoConfiguracion.cs`, `RolConfiguracion.cs`, `RolPermisoConfiguracion.cs`) en esquema `plataforma`: índices únicos `ux_permisos_codigo`, `ux_roles_codigo`, `ux_roles_nombre_normalizado`, `Version` como `IsConcurrencyToken()`, y `ValueGeneratedNever()` en IDs UUIDv7.
  - Agregar `DbSet<Permiso>`, `DbSet<Rol>`, `DbSet<RolPermiso>` en `PlataformaDbContext.cs` y traducción de `ux_roles_codigo` / `ux_roles_nombre_normalizado` → `RolDuplicadoException` en `TraductorExcepcionesPersistencia.cs`.
  - Implementar `Repositorios/PermisoRepository.cs`, `Repositorios/RolRepository.cs` y `Semilla/InicializadorSemillaRbac.cs` (siembra idempotente de permisos y los 9 roles base).
  - Generar migración EF Core inicial (`dotnet ef migrations add InicialRbacPlataforma ...`) en `Persistence/Migrations/`.

- [x] 3.2 **Implementar adaptadores de Keycloak Admin HTTP y MassTransit (`Ascenso.Plataforma.Infrastructure/Adapters/`):**
  - `Keycloak/OpcionesKeycloakAdmin.cs` (`KeycloakAdmin:Habilitado`, `UrlBase`, `Realm`, `ClientId`, `ClientSecret`, `ClientePermisos`, `TimeoutSegundos`), `SincronizadorRolesKeycloakHttp.cs` (obtiene token admin, crea/actualiza rol de realm, sincroniza composite client roles en `ascenso-permissions`, asocia `EXIGE_2FA` y cierra sesiones si `RequiereRevocacionSesiones == true`; fail-closed `503`), y `SincronizadorRolesKeycloakSinOperacion.cs`.
  - `Mensajeria/PublicadorEventosPlataformaMassTransit.cs` (publica `RolPermisosActualizadoPayload.CrearSobreIntegracion(evento)`) y `Mensajeria/PublicadorEventosPlataformaSinOperacion.cs`.
  - Registrar repositorios, semilla, Keycloak condicional y publicador en `Infrastructure/DependencyInjection.cs`.

- [x] 3.3 **Crear pruebas reales en `IntegrationTests` (PostgreSQL 17, WireMock.Net y MassTransit.Testing):**
  - `Persistencia/RbacPostgreSqlTests.cs`: migración aplicada + siembra idempotente (ejecutar 2 veces sin duplicar), persistencia y recarga de rol personalizado + permisos, violación real de unicidad → `RolDuplicadoException` (`409`), y concurrencia optimista real con 2 contextos simultáneos → `ExcepcionConflictoConcurrencia` (`409`).
  - `Adapters/SincronizadorRolesKeycloakHttpTests.cs`: pruebas con `WireMock.Net` verificando flujo exitoso (token + creación/actualización de rol + permisos + logout de sesiones ante revocación sensible) y fallo HTTP `500` → `DependenciaNoDisponibleException` (`503`).
  - `Mensajeria/PublicadorEventosPlataformaMassTransitTests.cs`: verifica publicación de `EventoIntegracion<RolPermisosActualizadoPayload>` en memoria con `MassTransit.Testing`.
  - Ejecutar pruebas filtradas en `Release` con Docker activo.

---

## 4. API REST PBAC+2FA, OpenAPI, auditoría de fábricas y verificación CI integral

- [x] 4.1 **Exponer `PermisosController` y `RolesController` (`Ascenso.Plataforma.Api/Controllers/v1/`):**
  - `PermisosController.cs`: `GET /api/v1/permisos` (`[Authorize(Policy = PoliticasPermisosPlataforma.GestionRoles)]`, exige 2FA cuando `Validar2Fa == true`).
  - `RolesController.cs`: `GET /api/v1/roles`, `GET /api/v1/roles/{rolId:guid}`, `POST /api/v1/roles` (`CrearRolRequest`), `PUT /api/v1/roles/{rolId:guid}` (`ActualizarRolRequest` con `VersionEsperada`), `DELETE /api/v1/roles/{rolId:guid}`, todos exigiendo permiso atómico `roles:gestionar` y verificación 2FA (`401 SEGUNDO_FACTOR_REQUERIDO`).

- [x] 4.2 **Actualizar `PlataformaWebApplicationFactory` y auditar todas las fábricas de `IntegrationTests`:**
  - Registrar dobles de `IRolRepository`, `IPermisoRepository`, `ISincronizadorRolesKeycloak` e `IPublicadorEventosPlataforma` en `PlataformaWebApplicationFactory` (y cualquier otra configuración de fábrica en `IntegrationTests`).

- [x] 4.3 **Crear pruebas HTTP (`Controllers/RolesControllerTests.cs`) y actualizar `SwaggerApiTests.cs`:**
  - `POST /api/v1/roles` con 2FA + `roles:gestionar` → `201 Created`, sincroniza con Keycloak y publica `RolPermisosActualizadoEvento`.
  - Sin 2FA (`amr`/`acr` ausente) → `401 SEGUNDO_FACTOR_REQUERIDO`.
  - Usuario `ADMIN_FINANCIERO` o `MIEMBRO_COMITE` (con 2FA, sin `roles:gestionar`) → `403 Forbidden`.
  - Rol sin permisos → `400 Bad Request`; nombre duplicado → `409 ROL_DUPLICADO`.
  - `PUT /api/v1/roles/{id}` con versión obsoleta → `409 CONCURRENCY_CONFLICT`; con versión actual → `200 OK`.
  - `DELETE /api/v1/roles/{id}` sobre rol de sistema → `409 ROL_SISTEMA_PROTEGIDO`.
  - `SwaggerApiTests.cs`: verificar rutas `/api/v1/permisos`, `/api/v1/roles`, `/api/v1/roles/{rolId}` y esquemas `CrearRolRequest`, `ActualizarRolRequest`, `RolDto`, `PermisoDto`.

- [x] 4.4 **Verificación CI completa:**
  - Ejecutar los 5 pasos exactos de `.github/workflows/ci-cd.yml` sobre `Apps/services/ms-plt/Ascenso.Plataforma.sln` (`restore --locked-mode`, `build Release --warnaserror`, `format --verify-no-changes --no-restore`, unit+arch tests, integration tests con Docker), más `git diff --check` y `openspec validate rf37-1-int1-msplt --strict`.
