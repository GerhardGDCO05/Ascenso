# Propuesta: HU 37.2 — Alta, Asignación de Alcance, 2FA Obligatorio y Desactivación de Usuarios Internos (`MS-PLT` — RF-37)

## Why

Tras haber implementado el catálogo dinámico de roles y permisos granulares RBAC en `MS-PLT` (HU 37.1, `rf37-1-int1-msplt`), Dirección necesita gestionar el ciclo de vida completo de las cuentas del personal interno de la Fundación y enlaces institucionales (`Persona`, `Usuario` y `AsignacionRol`) garantizando:
- Exigencia automática de segundo factor (2FA/TOTP en Keycloak) para cualquier usuario con roles internos `RN-PLT-01` o permisos financieros/de decisión (`EsSensible == true`).
- Asignación explícita de alcance por programa (`programaIds` en `AsignacionRol` y atributo `programa_ids` en Keycloak), evitando IDs fantasma mediante validación opcional contra `MS-PRG`.
- Desactivación lógica (sin borrado físico) con revocación inmediata de sesiones/refresh tokens en Keycloak, protegiendo contra auto-desactivación y contra desactivar al último usuario activo de `DIRECCION`.
- Emisión asíncrona de eventos para notificación de bienvenida e instrucciones 2FA y trazabilidad inmutable en `MS-AUD` (`RF-35`).

## What Changes

- **Dominio (`Ascenso.Plataforma.Domain`):**
  - Nuevos enums (`TipoUsuario`, `EstadoUsuario`, `AlcanceRol`), entidad `Persona`, entidad `AsignacionRol` y agregado raíz `Usuario` (vinculado a `KeycloakSubjectId`, sin setters públicos).
  - Nuevas excepciones de dominio (`UsuarioNoEncontradoException` `404`, `UsuarioDuplicadoException` `409`, `AutoDesactivacionNoPermitidaException` `409`, `UltimoDireccionActivoException` `409`, `AlcanceProgramaRequeridoException` `400`, `ProgramaNoEncontradoException` `400`, `TransicionEstadoUsuarioInvalidaException` `409`).
  - Eventos de dominio `UsuarioInternoCreadoEvento`, `UsuarioInternoRolesActualizadosEvento` y `UsuarioInternoDesactivadoEvento` con `EventId` UUIDv7.
  - Puertos `IUsuarioRepository`, `ISincronizadorUsuariosKeycloak` e `IValidadorProgramasClient`, además de ampliar `IPublicadorEventosPlataforma`.
- **Aplicación (`Ascenso.Plataforma.Application`):**
  - Consultas (`ListarUsuariosInternos`, `ObtenerUsuarioInterno`) y comandos (`RegistrarUsuarioInterno`, `ActualizarAsignacionesUsuario`, `DesactivarUsuarioInterno`, `ActivarUsuarioInterno`) con validadores `FluentValidation`, control de concurrencia optimista (`Version`) y orden transaccional seguro (PostgreSQL -> Keycloak).
  - Sobres de integración `UsuarioInternoCreadoPayload`, `UsuarioInternoRolesActualizadosPayload` y `UsuarioInternoDesactivadoPayload` (`Producer = "ms-plt"`, sin secretos ni contraseñas) + auditoría `RF-35`.
- **Infraestructura (`Ascenso.Plataforma.Infrastructure`):**
  - Configuraciones EF Core (`personas`, `usuarios`, `asignaciones_roles` en esquema `plataforma`), índices únicos (`ux_usuarios_email_normalizado`, `ux_usuarios_keycloak_subject`), concurrencia optimista `Version` y nueva migración `AgregarUsuariosInternosYAsignaciones`.
  - Adaptador HTTP real `SincronizadorUsuariosKeycloakHttp` (`KeycloakAdmin:Habilitado`, fail-closed `503`: crea usuario con `requiredActions` `UPDATE_PASSWORD` / `CONFIGURE_TOTP`, asigna roles de realm y atributo `programa_ids`; al desactivar aplica `enabled = false` + `logout` inmediato) y `ValidadorProgramasHttpClient` (`ServiciosExternos:Programas:Habilitado`, consulta `GET /internal/v1/programas/{id}/disponibilidad` en `MS-PRG`, fail-closed `503` y `400 PROGRAMA_NO_ENCONTRADO` si devuelve `404`).
  - Extensión de `PublicadorEventosPlataformaMassTransit` para los eventos de usuarios internos.
- **API (`Ascenso.Plataforma.Api`):**
  - `UsuariosInternosController` (`/api/v1/usuarios-internos`) protegido con autorización PBAC `PoliticasPermisosPlataforma.AsignacionRoles` (`usuarios:asignar_roles`) y `FiltroSegundoFactorRequerido` (`401 SEGUNDO_FACTOR_REQUERIDO` conforme a `RN-PLT-01`).

## Capabilities

### New Capabilities
- `ms-plt/usuarios-internos`: Gestión del ciclo de vida de usuarios internos y enlaces institucionales (`Persona`, `Usuario`, `AsignacionRol`), 2FA obligatorio, alcance por programa (`programa_ids`), desactivación lógica con revocación inmediata en Keycloak y trazabilidad asíncrona.

### Modified Capabilities
- Ninguna (no se modifican otros microservicios ni `deploy/keycloak/ascenso-realm.json`).

## Impact

- **Alcance exclusivo:** `Apps/services/ms-plt/` y `openspec/`.
- **Integración externa (desacoplada por puertos y banderas):**
  - `KeycloakAdmin:Habilitado` (`false` por defecto en desarrollo aislado; probado contra `WireMock.Net`).
  - `ServiciosExternos:Programas:Habilitado` (`false` por defecto en desarrollo aislado; apunta a `GET /internal/v1/programas/{id}/disponibilidad` de `MS-PRG`, probado contra `WireMock.Net`).
  - `Mensajeria:Habilitada` (MassTransit RabbitMQ; probado con `MassTransit.Testing`).
- **Base de datos:** nueva migración EF Core en esquema `plataforma` (`personas`, `usuarios`, `asignaciones_roles`).
