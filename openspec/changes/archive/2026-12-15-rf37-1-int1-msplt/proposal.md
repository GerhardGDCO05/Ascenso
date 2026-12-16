# Propuesta: HU 37.1 — Gestión Dinámica de Roles y Permisos Granulares RBAC (`MS-PLT` — RF-37)

## Why
La Dirección (o un administrador autorizado con 2FA) necesita crear, consultar y modificar roles internos asignándoles permisos atómicos del catálogo de la plataforma para aislar el acceso estrictamente por función (Principio Abierto/Cerrado, sin quemar nombres de rol en código) y permitir incorporar nuevos tipos de usuario interno sin cambios de código (`RF-37`, `RF-35`, `RN-PLT-01`, `RN-PLT-02`, `C1`).

## What Changes
- **Dominio (`Ascenso.Plataforma.Domain`):**
  - Entidad `Permiso` y entidad de asociación `RolPermiso` sobre un catálogo oficial en formato `recurso:accion` en minúsculas (alineado con `docs/est_ndar_de_permisos_y_realm.md` y `deploy/keycloak/ascenso-realm.json`), incluyendo `EsSensible` para permisos cuya revocación exige invalidar sesiones activas.
  - Agregado raíz `Rol : AggregateRoot` sin setters públicos, con `Codigo`, `Nombre`, `Descripcion`, `EsSistema`, `Exige2FA`, `Activo`, `Version` (bloqueo optimista) y evento `RolPermisosActualizadoEvento` (`EventId` UUIDv7, detalle antes/después, actor y fecha UTC).
  - Semilla oficial `CatalogoRbacSistema` con los **9 roles base protegidos (`EsSistema = true`)**: `DIRECCION`, `COORDINADOR_PROGRAMA`, `MIEMBRO_COMITE`, `ADMIN_FINANCIERO`, `AUDITOR_INTERNO`, `AUDITOR_EXTERNO` (`Exige2FA = true`), más `ENLACE_UNIVERSIDAD`, `POSTULANTE` y `BECARIO` (`Exige2FA = false`), garantizando el aislamiento por función (`ADMIN_FINANCIERO` sin `rubricas:gestionar` y `MIEMBRO_COMITE` limitado a evaluación propia).
  - Excepciones `RolNoEncontradoException` (`404`), `RolDuplicadoException` (`409`), `RolSistemaProtegidoException` (`409`) y `PermisosInvalidosException` (`400`), más puertos `IRolRepository`, `IPermisoRepository`, `ISincronizadorRolesKeycloak` e `IPublicadorEventosPlataforma`.
- **Aplicación (`Ascenso.Plataforma.Application`):**
  - Casos de uso CQRS-Lite: `ListarPermisosQuery`, `ListarRolesQuery`, `ObtenerRolQuery`, `CrearRolCommand`, `ActualizarRolCommand` (`409 CONCURRENCY_CONFLICT` por `VersionEsperada` o conflicto en persistencia) y `EliminarRolCommand` (`409 ROL_SISTEMA_PROTEGIDO` para roles de sistema).
  - Contrato `RolPermisosActualizadoPayload` sobre `EventoIntegracion<T>` (`Producer = "ms-plt"`) y publicación post-commit de auditoría `RF-35` e integración.
- **Infraestructura (`Ascenso.Plataforma.Infrastructure`):**
  - Mapeo EF Core en esquema `plataforma` (`permisos`, `roles`, `roles_permisos`), primera migración EF Core, `InicializadorSemillaRbac` idempotente, repositorios PostgreSQL y traducción de índices únicos a `RolDuplicadoException` (`409`).
  - Adaptador HTTP real `SincronizadorRolesKeycloakHttp` (`KeycloakAdmin:Habilitado`, probado con `WireMock.Net`) + `SincronizadorRolesKeycloakSinOperacion`, y publicador `PublicadorEventosPlataformaMassTransit` (probado con `MassTransit.Testing`) + `PublicadorEventosPlataformaSinOperacion`.
- **API (`Ascenso.Plataforma.Api`):**
  - `PermisosController` (`/api/v1/permisos`) y `RolesController` (`/api/v1/roles`) protegidos por permiso atómico `roles:gestionar` (`PoliticasPermisosPlataforma.GestionRoles`) y verificación 2FA (`401 SEGUNDO_FACTOR_REQUERIDO`), con cobertura HTTP y OpenAPI en `SwaggerApiTests`.

## Alcance
- Exclusivo a `Apps/services/ms-plt/` y `openspec/`. No modifica `ms-postulaciones`, `ms-prg`, `ms-becas` ni `deploy/keycloak/ascenso-realm.json` (adopción gradual acordada en `docs/est_ndar_de_permisos_y_realm.md`).
