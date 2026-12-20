# Bitácora de Implementación: `rf37-2-int1-msplt` (HU 37.2 — Ciclo de Vida de Usuarios Internos en `MS-PLT`)

- **Fecha:** 2026-12-15
- **Rama:** `feature/hu-37.2-msplt-usuarios-internos-ciclo-vida` (creada desde `origin/develop` `4645680`)
- **Alcance:** `Apps/services/ms-plt/` y `openspec/` (sin tocar otros microservicios ni `deploy/keycloak/ascenso-realm.json`).

## Resumen de grupos ejecutados
1. **Grupo 1 — Dominio Identidad:** Excepciones (`404`, `409` duplicado / auto-desactivación / último `DIRECCION` activo / transición inválida, `400` alcance requerido / programa no encontrado), enums (`TipoUsuario`, `EstadoUsuario`, `AlcanceRol`), entidades `Persona` y `AsignacionRol`, agregado `Usuario` (cálculo automático de `Requiere2FA`, exigencia de `programaIds` en `COORDINADOR_PROGRAMA` / `MIEMBRO_COMITE`, desactivación lógica y diff incremental de asignaciones), eventos con `EventId` UUIDv7 y puertos (`IUsuarioRepository`, `ISincronizadorUsuariosKeycloak`, `IValidadorProgramasClient`, extensión de `IPublicadorEventosPlataforma`).
2. **Grupo 2 — Aplicación:** DTOs, mapeador, payloads de integración sin secretos (`UsuarioInternoCreadoPayload`, `UsuarioInternoRolesActualizadosPayload`, `UsuarioInternoDesactivadoPayload`), consultas paginadas/filtradas (`ListarUsuariosInternos`, `ObtenerUsuarioInterno`), comandos (`RegistrarUsuarioInterno`, `ActualizarAsignacionesUsuario`, `DesactivarUsuarioInterno`, `ActivarUsuarioInterno`) con protección anti auto-desactivación y último `DIRECCION` activo y orden transaccional BD->Keycloak, verificados con Fakes, `RelojFijo` y Spies.
3. **Grupo 3 — Infraestructura:** Configuraciones EF Core (`personas`, `usuarios`, `asignaciones_roles` en esquema `plataforma`), migración `AgregarUsuariosInternosYAsignaciones`, `UsuarioRepository`, `SincronizadorUsuariosKeycloakHttp` (fail-closed `503`, `CONFIGURE_TOTP`, atributo `programa_ids`, preservación de atributos/roles técnicos de Keycloak y logout inmediato), `ValidadorProgramasHttpClient` contra `GET /internal/v1/programas/{id}/disponibilidad` de `MS-PRG`, y publicación MassTransit probados con PostgreSQL 17 real, `WireMock.Net` y `MassTransit.Testing`.
4. **Grupo 4 — API REST PBAC+2FA y CI:** `UsuariosInternosController` (`/api/v1/usuarios-internos`) protegido con `usuarios:asignar_roles` + `FiltroSegundoFactorRequerido` (`401 SEGUNDO_FACTOR_REQUERIDO`), auditoría y actualización de `PlataformaWebApplicationFactory`, pruebas HTTP reales y validación OpenAPI/Swagger.

## Auditoría final y resultados CI (`Release --warnaserror`)
- Se preservan atributos previos y roles técnicos nativos de Keycloak al actualizar usuarios, se simplificó `Usuario.CalcularRequisito2FA` y se verificó revocación de `AsignacionRol` y consulta filtrada sobre PostgreSQL 17 real.
- `dotnet restore --locked-mode`: OK
- `dotnet build --no-restore -c Release --warnaserror`: 0 advertencias, 0 errores
- `dotnet format --verify-no-changes --no-restore`: OK
- Pruebas en `Release`: **126/126** pasadas (`35` Domain, `29` Application, `11` Architecture, `51` Integration con Docker PostgreSQL 17).
