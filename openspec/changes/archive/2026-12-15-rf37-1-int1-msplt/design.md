# Diseño Técnico: HU 37.1 — Gestión Dinámica de Roles y Permisos Granulares (`MS-PLT` — RF-37)

## 1. Modelo de Dominio (`Ascenso.Plataforma.Domain`)
- **`Permiso` (`EntidadAuditable`):**
  - `Codigo` (único, formato `recurso:accion` en minúsculas, máx. 100), `Nombre` (máx. 120), `Descripcion` (máx. 300), `Modulo` (máx. 60), `EsSensible` (`bool`, por ejemplo `roles:gestionar`, `usuarios:asignar_roles`, `desembolsos:confirmar`, `rubricas:gestionar`).
- **`Rol` (`AggregateRoot`):**
  - `Codigo` (único en `MAYUSCULAS_CON_GUION_BAJO`, máx. 64), `Nombre` (único case-insensitive, máx. 100), `Descripcion` (máx. 300), `EsSistema` (`bool`), `Exige2FA` (`bool`), `Activo` (`bool`), colección `_permisos` (`IReadOnlyCollection<RolPermiso>`).
  - Invariantes:
    1. Todo rol activo debe tener **al menos 1 permiso válido** del catálogo (`400 PERMISOS_REQUERIDOS` si la lista está vacía o contiene permisos inexistentes).
    2. `Rol.CrearPersonalizado(...)` genera `Codigo` normalizado a partir del código provisto o del nombre (sin tildes, espacios a `_`, mayúsculas), marca `EsSistema = false`, agrega los permisos validados y registra `RolPermisosActualizadoEvento` (`TipoOperacion = "CREADO"`, `PermisosAntes = []`, `PermisosDespues = [...]`).
    3. `Rol.Actualizar(...)`: permite editar nombre (en roles personalizados; en roles de sistema se conserva el código oficial), descripción, `Exige2FA` (en roles de sistema marcados `RN-PLT-01` no se puede desactivar `Exige2FA`) y el conjunto completo de permisos. Calcula `PermisosAgregados`, `PermisosRevocados` y `RequiereRevocacionSesiones` (`true` si algún permiso revocado tiene `EsSensible == true`), llama `ActualizarAuditoria(actorId, ahoraUtc)` (incrementa `Version`) y emite `RolPermisosActualizadoEvento` (`TipoOperacion = "ACTUALIZADO"`).
    4. `Rol.AsegurarEliminable()`: si `EsSistema == true`, lanza `RolSistemaProtegidoException` (`409 ROL_SISTEMA_PROTEGIDO`).
- **Catálogo semilla oficial (`CatalogoRbacSistema`):**
  - Siembra todos los permisos de `deploy/keycloak/ascenso-realm.json` (`convocatorias:*`, `programas:*`, `postulaciones:*`, `evaluaciones:*`, `roles:gestionar`, `usuarios:asignar_roles`) más los permisos atómicos explícitos de la HU en formato oficial (`rubricas:gestionar`, `evaluaciones:registrar_propia`, `mensajeria:atender_postulaciones`, `mensajeria:atender_becas`, `desembolsos:confirmar`, `calendario:gestionar`, `auditoria:leer`).
  - Siembra los **9 roles base (`EsSistema = true`)** con sus permisos iniciales verificando explícitamente:
    - `ADMIN_FINANCIERO` (`Exige2FA = true`): incluye `desembolsos:confirmar`, **excluye** `rubricas:gestionar`.
    - `MIEMBRO_COMITE` (`Exige2FA = true`): incluye `evaluaciones:registrar_propia` / `evaluaciones:calificar`, **excluye** permisos administrativos o de lectura global de terceros.
    - `DIRECCION`, `COORDINADOR_PROGRAMA`, `AUDITOR_INTERNO`, `AUDITOR_EXTERNO`: `Exige2FA = true`.
    - `ENLACE_UNIVERSIDAD`, `POSTULANTE`, `BECARIO`: `Exige2FA = false`.

## 2. Sincronización con Keycloak y Eventos hacia `MS-AUD`
- **`ISincronizadorRolesKeycloak`:**
  - `SincronizarRolAsync(SolicitudSincronizacionRolKeycloak solicitud, CancellationToken ct)` — crea o actualiza el rol de realm en Keycloak, sincroniza los composite client roles del cliente `ascenso-permissions`, aplica la marca `EXIGE_2FA` si `Exige2FA == true`, y si `RequiereRevocacionSesiones == true` invoca revocación/logout de sesiones de los usuarios con ese rol.
  - `EliminarRolAsync(string codigoRol, CancellationToken ct)`.
  - Adaptador `SincronizadorRolesKeycloakHttp` activado con `KeycloakAdmin:Habilitado == true` (timeout configurable por defecto 5s, política *fail-closed* `503 DEPENDENCIA_NO_DISPONIBLE` si falla). Cuando `Habilitado == false`, usa `SincronizadorRolesKeycloakSinOperacion`.
- **Evento `RolPermisosActualizado`:**
  - Publicado tras confirmar la transacción local (best-effort para no revertir estado ya guardado) mediante `IPublicadorAuditoria` (`Accion = "ROL_PERMISOS_ACTUALIZADO"`) e `IPublicadorEventosPlataforma` (`EventoIntegracion<RolPermisosActualizadoPayload>` con `EventId` UUIDv7, `Producer = "ms-plt"`, `AccionEsperada = "REGISTRAR_AUDITORIA_ROL_PERMISOS"`, `permisosAntes`, `permisosDespues`, `permisosAgregados`, `permisosRevocados`, `requiereRevocacionSesiones`, `actorId`, `fechaUtc`).

## 3. Persistencia PostgreSQL (`plataforma`) y API PBAC+2FA
- Tablas en esquema `plataforma`:
  - `plataforma.permisos`: `id`, `codigo` (`UNIQUE ux_permisos_codigo`), `nombre`, `descripcion`, `modulo`, `es_sensible`, campos auditables + `version`.
  - `plataforma.roles`: `id`, `codigo` (`UNIQUE ux_roles_codigo`), `nombre`, `nombre_normalizado` (`UNIQUE ux_roles_nombre_normalizado`), `descripcion`, `es_sistema`, `exige_2fa`, `activo`, campos auditables + `version` (`IsConcurrencyToken()`).
  - `plataforma.roles_permisos`: clave compuesta `(rol_id, permiso_id)` con FK a `roles` (`CASCADE`) y `permisos` (`RESTRICT`).
- Endpoints REST protegidos con `[Authorize(Policy = PoliticasPermisosPlataforma.GestionRoles)]` (exige claim `permissions` con `roles:gestionar`, nunca roles quemados) + validación `VerificadorSegundoFactorJwt.TieneSegundoFactorActivo(User)` cuando `OpcionesSeguridadPlataforma.Validar2Fa == true` (`401 SEGUNDO_FACTOR_REQUERIDO`):
  - `GET /api/v1/permisos`
  - `GET /api/v1/roles`
  - `GET /api/v1/roles/{rolId:guid}`
  - `POST /api/v1/roles` (`201 Created`)
  - `PUT /api/v1/roles/{rolId:guid}` (`200 OK`, soporta `versionEsperada` → `409 CONCURRENCY_CONFLICT`)
  - `DELETE /api/v1/roles/{rolId:guid}` (`204 No Content`, `409 ROL_SISTEMA_PROTEGIDO` para roles de sistema)
