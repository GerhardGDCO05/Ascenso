# Diseño Técnico: HU 37.2 — Ciclo de Vida de Usuarios Internos, Alcance por Programa y 2FA Obligatorio (`MS-PLT` — RF-37)

## 1. Decisiones de Alineación Cerradas
1. **Respuesta ante falta de 2FA (`RN-PLT-01`):** se mantiene `401 SEGUNDO_FACTOR_REQUERIDO` (coherente con el DDD V7, HU 37.1 `FiltroSegundoFactorRequerido` y `MS-POS`), reservando `403 Forbidden` exclusivamente para falta de permiso atómico PBAC (`usuarios:asignar_roles`).
2. **Nombre oficial del comité y cálculo automático de `Requiere2FA`:** se utiliza `MIEMBRO_COMITE` (no `COMITE_EVALUADOR`). Un usuario tiene `Requiere2FA = true` automáticamente si **al menos uno** de sus roles asignados tiene `Exige2FA == true` (los 6 roles internos de `RN-PLT-01` o roles personalizados marcados `Exige2FA`) **o** incluye algún permiso con `EsSensible == true` (financieros o de decisión). Si un usuario únicamente tiene `ENLACE_UNIVERSIDAD` sin permisos sensibles, queda `Requiere2FA = false` salvo que el administrador solicite explícitamente `requiere2FA = true`.
3. **Modelo `Persona` + `Usuario` + `AsignacionRol` y alcance `programa_ids`:**
   - `Persona`: `Id` (UUIDv7), `Nombres` (obligatorio, máx. 100), `Apellidos` (obligatorio, máx. 100), `Email` (obligatorio, máx. 200), `TipoDocumento` (opcional, máx. 30), `NumeroDocumento` (opcional, máx. 40), `Telefono` (opcional, máx. 30).
   - `Usuario` (`AggregateRoot`): `PersonaId`, `Persona` (navegación), `TipoUsuario` (`INTERNO` | `ENLACE_INSTITUCIONAL`), `EmailLogin`, `EmailNormalizado` (único), `KeycloakSubjectId` (opcional hasta sincronizar con Keycloak; único si no nulo), `Estado` (`PENDIENTE_ACTIVACION` | `ACTIVO` | `INACTIVO`), `Requiere2FA`, `UltimoAcceso`, `FechaDesactivacionUtc`, `MotivoDesactivacion`, colección `_asignaciones` (`IReadOnlyCollection<AsignacionRol>`).
   - `AsignacionRol`: `Id` (UUIDv7), `UsuarioId`, `RolId`, `CodigoRol`, `Alcance` (`GLOBAL` | `PROGRAMA`), `ProgramaBecaId` (`Guid?`, obligatorio cuando `Alcance == PROGRAMA`, `null` cuando `Alcance == GLOBAL`), `FechaAsignacionUtc`.
   - Roles con alcance acotado obligatorio: `COORDINADOR_PROGRAMA` y `MIEMBRO_COMITE` exigen al menos un `ProgramaBecaId` válido (`400 ALCANCE_PROGRAMA_REQUERIDO`).
4. **Validación de existencia de programas (`IValidadorProgramasClient`) desacoplada:**
   - Controlada por `ServiciosExternos:Programas:Habilitado` (`UrlBase`, `TimeoutSegundos = 3`).
   - Cuando `Habilitado == true`: `ValidadorProgramasHttpClient` consulta `GET /internal/v1/programas/{programaId}/disponibilidad` en `MS-PRG` (endpoint existente en `ProgramasInternosController`). Si responde `404`, lanza `ProgramaNoEncontradoException` (`400 PROGRAMA_NO_ENCONTRADO`). Si falla por HTTP 5xx/red/timeout, falla cerrado con `DependenciaNoDisponibleException` (`503 DEPENDENCIA_NO_DISPONIBLE`).
   - Cuando `Habilitado == false`: `ValidadorProgramasSinOperacion` omite la llamada HTTP y valida únicamente formato GUID no vacío.

## 2. Reglas de Ciclo de Vida y Protecciones
- **Alta (`RegistrarUsuarioInterno`):**
  - Valida unicidad de `EmailNormalizado` (`409 USUARIO_DUPLICADO`), existencia de todos los roles solicitados (activos) y existencia de `programaIds` vía `IValidadorProgramasClient`.
  - Crea `Persona` + `Usuario` en estado `PENDIENTE_ACTIVACION`, calcula `Requiere2FA`, construye las `AsignacionRol` y registra `UsuarioInternoCreadoEvento`.
  - Dentro de `EjecutarEnTransaccionAsync`: persiste en PostgreSQL (`GuardarCambiosAsync`), sincroniza creación en Keycloak (`SincronizarCreacionUsuarioAsync` enviando `requiredActions`: `["UPDATE_PASSWORD", "CONFIGURE_TOTP"]` si `Requiere2FA == true`, o `["UPDATE_PASSWORD"]` si `false`; asigna roles de realm y atributo `programa_ids`), guarda el `keycloakSubjectId` devuelto y confirma la transacción. Si Keycloak falla (`503`), la transacción hace rollback automático.
  - Post-commit (best-effort): publica auditoría `RF-35` (`USUARIO_INTERNO_CREADO`) y evento de integración `UsuarioInternoCreadoPayload` (sin contraseñas ni secretos) para notificación de bienvenida e instrucciones 2FA y auditoría `MS-AUD`.
- **Actualización de roles y alcance (`ActualizarAsignacionesUsuario`):**
  - Valida concurrencia optimista (`VersionEsperada` -> `409 CONCURRENCY_CONFLICT`), roles válidos, `programaIds` válidos y que **no se remueva el rol `DIRECCION` al último usuario activo de `DIRECCION`** (`409 ULTIMO_DIRECCION_ACTIVO`).
  - Recalcula `Requiere2FA`, actualiza asignaciones incrementalmente, incrementa `Version`, guarda en BD dentro de la transacción y sincroniza en Keycloak (roles, `programa_ids`, `CONFIGURE_TOTP` si pasó a requerir 2FA, y revocación de sesiones si se revocaron roles/programas o cambió `Requiere2FA`).
- **Desactivación lógica (`DesactivarUsuarioInterno`):**
  - Prohibido auto-desactivarse (`usuario.Id == actorId` -> `409 AUTO_DESACTIVACION_NO_PERMITIDA`).
  - Prohibido desactivar al último usuario activo/operativo con rol `DIRECCION` (`409 ULTIMO_DIRECCION_ACTIVO`).
  - Nunca borra físicamente: transiciona a `EstadoUsuario.Inactivo` (`MotivoDesactivacion`, `FechaDesactivacionUtc`), incrementa `Version`. Si ya estaba `INACTIVO`, lanza `TransicionEstadoUsuarioInvalidaException` (`409 TRANSICION_ESTADO_INVALIDA`).
  - Dentro de la transacción: guarda en PostgreSQL y llama `ISincronizadorUsuariosKeycloak.DesactivarUsuarioAsync` (`PUT .../users/{id}` con `enabled = false` + `POST .../users/{id}/logout`).
  - Post-commit: publica auditoría `USUARIO_INTERNO_DESACTIVADO` y `UsuarioInternoDesactivadoPayload`.
- **Activación (`ActivarUsuarioInterno`):**
  - Permite pasar un usuario `PENDIENTE_ACTIVACION` o `INACTIVO` a `ACTIVO`, habilitándolo en Keycloak (`enabled = true`) con control de concurrencia optimista (`VersionEsperada`) y auditoría `RF-35`.

## 3. Persistencia PostgreSQL (`plataforma`) y API PBAC+2FA
- Tablas en esquema `plataforma`:
  - `plataforma.personas`: `id`, `nombres`, `apellidos`, `email`, `tipo_documento`, `numero_documento`, `telefono`, auditoría + `version`.
  - `plataforma.usuarios`: `id`, `persona_id` (FK `personas.id`, `RESTRICT`, índice único `ux_usuarios_persona_id`), `tipo_usuario` (`VARCHAR`), `email_login`, `email_normalizado` (`UNIQUE ux_usuarios_email_normalizado`), `keycloak_subject_id` (índice único filtrado `ux_usuarios_keycloak_subject_id`), `estado` (`VARCHAR`), `requiere_2fa`, `ultimo_acceso`, `fecha_desactivacion_utc`, `motivo_desactivacion`, auditoría + `version` (`IsConcurrencyToken()`).
  - `plataforma.asignaciones_roles`: `id`, `usuario_id` (FK `usuarios.id` `CASCADE`), `rol_id` (FK `roles.id` `RESTRICT`), `codigo_rol`, `alcance` (`VARCHAR`), `programa_beca_id` (`UUID?`), `fecha_asignacion_utc`.
- Endpoints REST en `UsuariosInternosController` (`/api/v1/usuarios-internos`), protegidos con `[Authorize(Policy = PoliticasPermisosPlataforma.AsignacionRoles)]` (`usuarios:asignar_roles`) + `[TypeFilter(typeof(FiltroSegundoFactorRequerido))]`:
  - `GET /api/v1/usuarios-internos` (filtros opcionales `estado`, `codigoRol`, `programaId`, paginación `pagina`, `tamanoPagina`)
  - `GET /api/v1/usuarios-internos/{usuarioId:guid}`
  - `POST /api/v1/usuarios-internos` (`201 Created`)
  - `PUT /api/v1/usuarios-internos/{usuarioId:guid}/asignaciones` (`200 OK`)
  - `POST /api/v1/usuarios-internos/{usuarioId:guid}/desactivar` (`200 OK`)
  - `POST /api/v1/usuarios-internos/{usuarioId:guid}/activar` (`200 OK`)
