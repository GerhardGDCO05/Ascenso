# Bitácora de Implementación: `rf37-1-int1-msplt` (HU 37.1 — RBAC Dinámico en `MS-PLT`)

- **Fecha:** 2026-12-15
- **Rama:** `feature/hu-37.1-msplt-roles-permisos-rbac` (creada desde `origin/develop` `4215211`)
- **Alcance:** `Apps/services/ms-plt/` y `openspec/` (sin tocar otros microservicios ni `deploy/keycloak/ascenso-realm.json`).

## Resumen de grupos ejecutados
1. **Grupo 1 — Dominio RBAC:** Excepciones (`404`, `409`, `409`, `400`), `Permiso`, `RolPermiso`, `RolPermisosActualizadoEvento` (`EventId` UUIDv7 + diff antes/después + `RequiereRevocacionSesiones`), agregado `Rol`, `CatalogoRbacSistema` (25 permisos `recurso:accion` y 9 roles base protegidos: 6 internos `RN-PLT-01` con `Exige2FA = true` y 3 con `Exige2FA = false`) y puertos (`IRolRepository`, `IPermisoRepository`, `ISincronizadorRolesKeycloak`, `IPublicadorEventosPlataforma`).
2. **Grupo 2 — Aplicación:** `RbacDtos`, `RbacMapeador`, `RolPermisosActualizadoPayload` (`Producer = "ms-plt"`, `AccionEsperada = "REGISTRAR_AUDITORIA_ROL_PERMISOS"`), consultas (`ListarPermisos`, `ListarRoles`, `ObtenerRol`), comandos (`CrearRol`, `ActualizarRol`, `EliminarRol`) con `FluentValidation` y control de concurrencia optimista, más pruebas con Fakes, `RelojFijo` y Spies.
3. **Grupo 3 — Infraestructura:** Configuraciones EF Core en esquema `plataforma`, migración inicial `InicialRbacPlataforma`, traducción de `ux_roles_codigo`/`ux_roles_nombre_normalizado` a `RolDuplicadoException` (`409`), repositorios, `InicializadorSemillaRbac` idempotente, `SincronizadorRolesKeycloakHttp` (fail-closed `503` + revocación de sesiones) y `PublicadorEventosPlataformaMassTransit`, probados contra PostgreSQL 17 real, `WireMock.Net` y `MassTransit.Testing`.
4. **Grupo 4 — API REST PBAC+2FA y CI:** `FiltroSegundoFactorRequerido`, `PermisosController`, `RolesController`, auditoría y actualización de `PlataformaWebApplicationFactory`, pruebas HTTP reales y validación OpenAPI/Swagger.

## Auditoría final y resultados CI (`Release --warnaserror`)
- Se refinó el orden transaccional (`GuardarCambiosAsync` antes de sincronizar con Keycloak dentro de `EjecutarEnTransaccionAsync`) y el diff incremental de `_permisos` en `Rol.Actualizar(...)`.
- `dotnet restore --locked-mode`: OK
- `dotnet build --no-restore -c Release --warnaserror`: 0 advertencias, 0 errores
- `dotnet format --verify-no-changes --no-restore`: OK
- Pruebas en `Release`: **89/89** pasadas (`26` Domain, `18` Application, `11` Architecture, `34` Integration con Docker PostgreSQL 17).
