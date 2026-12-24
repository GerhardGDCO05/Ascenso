# ms-plt/usuarios-internos Specification

## Purpose
TBD - created by archiving change rf37-2-int1-msplt. Update Purpose after archive.

## Requirements

### Requirement: Alta de usuarios internos con roles, alcance por programa y 2FA obligatorio

Un administrador autenticado con 2FA y permiso `usuarios:asignar_roles` SHALL poder registrar usuarios internos y enlaces institucionales con correo único, roles válidos y alcance por programa (`programaIds`), creando la cuenta en `MS-PLT` (`PENDIENTE_ACTIVACION`) y en Keycloak (con `CONFIGURE_TOTP` cuando `Requiere2FA == true`, roles y atributo `programa_ids`) y publicando el evento asíncrono `UsuarioInternoCreado` para bienvenida y auditoría (`RF-35`).

#### Scenario: Alta exitosa de coordinador con alcance por programa y 2FA automático

- **GIVEN** un administrador autenticado con 2FA y permiso `usuarios:asignar_roles`
- **WHEN** envía `POST /api/v1/usuarios-internos` con correo único, nombres, apellidos, rol `COORDINADOR_PROGRAMA` y al menos un `programaId` válido
- **THEN** el sistema responde `201 Created`, persiste `Persona`, `Usuario` (`PENDIENTE_ACTIVACION`, `Requiere2FA = true`) y `AsignacionRol` (`PROGRAMA`), crea el usuario en Keycloak con `CONFIGURE_TOTP` y atributo `programa_ids`, y publica `UsuarioInternoCreado` hacia mensajería y auditoría.

#### Scenario: Rechazo por correo duplicado, alcance faltante o programa inexistente

- **GIVEN** un correo ya registrado, o un rol acotado (`COORDINADOR_PROGRAMA` / `MIEMBRO_COMITE`) sin `programaIds`, o un `programaId` rechazado con `404` por `MS-PRG`
- **WHEN** se envía la solicitud de alta o actualización de asignaciones
- **THEN** el servidor responde `409 USUARIO_DUPLICADO`, `400 ALCANCE_PROGRAMA_REQUERIDO` o `400 PROGRAMA_NO_ENCONTRADO` respectivamente, sin persistir cambios ni mutar Keycloak.

### Requirement: Exigencia estricta de PBAC y 2FA en gestión de usuarios internos

Los endpoints `/api/v1/usuarios-internos` SHALL exigir permiso atómico `usuarios:asignar_roles` (`403 Forbidden` si falta) y evidencia de segundo factor activo (`amr`/`acr`, retornando `401 SEGUNDO_FACTOR_REQUERIDO` conforme a `RN-PLT-01` si falta). Además, cualquier rol personalizado con permisos sensibles (`EsSensible == true`) o `Exige2FA == true` SHALL activar `Usuario.Requiere2FA = true`.

#### Scenario: Bloqueo de peticiones sin 2FA o sin permiso de asignación de roles

- **GIVEN** un usuario sin 2FA activo o un usuario interno sin el permiso `usuarios:asignar_roles`
- **WHEN** intenta consultar, registrar o desactivar usuarios internos
- **THEN** el servidor rechaza la petición con `401 SEGUNDO_FACTOR_REQUERIDO` (sin 2FA) o `403 Forbidden` (sin permiso).

### Requirement: Desactivación lógica, revocación inmediata de sesiones y protección de continuidad

La desactivación de un usuario interno SHALL ser lógica (`INACTIVO`, sin borrado físico), deshabilitando la cuenta y revocando sus sesiones en Keycloak, y publicando `UsuarioInternoDesactivado`. El servidor SHALL bloquear auto-desactivación (`409 AUTO_DESACTIVACION_NO_PERMITIDA`), desactivar o retirar el rol al último `DIRECCION` activo (`409 ULTIMO_DIRECCION_ACTIVO`) y conflictos de concurrencia (`409 CONCURRENCY_CONFLICT`).

#### Scenario: Desactivación válida y protección contra auto-bloqueo y último usuario de Dirección

- **GIVEN** un administrador autenticado que intenta desactivar a otro usuario activo, desactivarse a sí mismo o desactivar al último usuario activo con rol `DIRECCION`
- **WHEN** invoca `POST /api/v1/usuarios-internos/{id}/desactivar`
- **THEN** para el tercero válido el usuario pasa a `INACTIVO` conservando su registro en BD, se revocan sus sesiones en Keycloak y se publica `UsuarioInternoDesactivado`; para auto-desactivación responde `409 AUTO_DESACTIVACION_NO_PERMITIDA`; y para el último `DIRECCION` activo responde `409 ULTIMO_DIRECCION_ACTIVO`.

### Requirement: Guarda anti-auto-desactivación por identidad federada, máquina de estados, evento de activación y seguridad transaccional
El sistema `MS-PLT` SHALL impedir la auto-desactivación comparando tanto `Usuario.Id` como `KeycloakSubjectId` contra el actor autenticado, centralizar las transiciones del agregado `Usuario` en `MaquinaEstadosUsuario` + `TransicionarEstado(...)` (con prueba de arquitectura), emitir el evento simétrico `UsuarioInternoActivado` al reactivar, y aplicar compensación explícita cuando falle la persistencia tras invocar al proveedor de identidad.

#### Scenario: Bloqueo de auto-desactivación cuando el token identifica al usuario por `KeycloakSubjectId`
- **WHEN** el actor autenticado intenta desactivar su propia cuenta identificada por `KeycloakSubjectId` aunque difiera del `Usuario.Id` interno
- **THEN** el sistema rechaza la operación indicando que no puede desactivar su propia cuenta

#### Scenario: Reactivación emite evento simétrico y pasa por máquina de estados
- **WHEN** se reactiva un usuario interno `INACTIVO`
- **THEN** la transición ocurre mediante `TransicionarEstado(...)` validada por `MaquinaEstadosUsuario` y emite el evento `UsuarioInternoActivado`

#### Scenario: Fallo de persistencia tras crear o modificar cuenta en proveedor de identidad
- **WHEN** la llamada externa al proveedor de identidad tiene éxito pero el commit en PostgreSQL falla
- **THEN** el manejador ejecuta la compensación correspondiente y registra el resultado estructurado sin dejar la base inconsistente
