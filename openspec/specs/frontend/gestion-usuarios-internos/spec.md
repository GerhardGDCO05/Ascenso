# frontend/gestion-usuarios-internos Specification

## Purpose
TBD - created by archiving change pantallas-plt-admin-int1-frontend. Update Purpose after archive.

## Requirements

### Requirement: Listado paginado y filtrable de usuarios internos
El portal SHALL mostrar en `/administracion/usuarios` el directorio paginado de usuarios internos y enlaces institucionales con filtros por estado, código de rol y programa de beca, exigiendo el permiso `usuarios:asignar_roles`.

#### Scenario: Consulta filtrada por estado, rol y programa
- **GIVEN** un operador con permiso `usuarios:asignar_roles` en `/administracion/usuarios`
- **WHEN** selecciona un estado (`PendienteActivacion`, `Activo` o `Inactivo`), un rol o un programa y navega entre páginas
- **THEN** el portal invoca `GET /api/v1/usuarios-internos` con los parámetros seleccionados y renderiza nombre completo, correo, tipo de cuenta, estado, indicador 2FA, roles asignados y controles de paginación.

### Requirement: Registro de usuario interno con alcance por programa y 2FA obligatorio
El portal SHALL permitir dar de alta usuarios internos o enlaces institucionales con uno o más roles, exigiendo al menos un `programaId` válido cuando se asigne `COORDINADOR_PROGRAMA` o `MIEMBRO_COMITE` y marcando 2FA obligatorio para roles que lo requieran.

#### Scenario: Alta de coordinador con programas asignados
- **GIVEN** el modal de registro de usuario abierto por un operador autorizado
- **WHEN** selecciona el rol `COORDINADOR_PROGRAMA`, elige uno o más programas de beca, completa nombres, apellidos y correo institucional y confirma
- **THEN** el portal valida en cliente la presencia de programas requeridos, envía `POST /api/v1/usuarios-internos` y actualiza la tabla tras `201 Created`.

#### Scenario: Bloqueo preventivo si falta programa en rol con alcance obligatorio
- **GIVEN** un formulario de registro o edición de asignaciones donde está marcado `COORDINADOR_PROGRAMA` o `MIEMBRO_COMITE`
- **WHEN** el operador intenta guardar sin haber seleccionado ningún programa de beca
- **THEN** el formulario bloquea el envío y muestra validación explícita indicando que el rol exige al menos un programa asignado.

### Requirement: Actualización de asignaciones, desactivación inmediata y reactivación
El portal SHALL permitir editar los roles, programas y exigencia 2FA de un usuario existente, desactivar lógicamente su cuenta con motivo opcional y reactivar cuentas inactivas, enviando `versionEsperada` en cada mutación.

#### Scenario: Desactivación con motivo y reactivación posterior
- **GIVEN** un usuario interno en estado `ACTIVO` o `PENDIENTE_ACTIVACION` dentro del directorio
- **WHEN** el operador confirma su desactivación ingresando un motivo opcional y posteriormente ejecuta la acción de reactivar
- **THEN** el portal invoca `POST /api/v1/usuarios-internos/{usuarioId}/desactivar` pasando `motivo` y `versionEsperada` (transicionando el registro a `INACTIVO`) y luego `POST /api/v1/usuarios-internos/{usuarioId}/activar`, reflejando el estado actualizado y mostrando errores RFC 7807 (`409` o `503`) si ocurren.

### Requirement: Modo solo lectura en usuarios inactivos, prevención de auto-desactivación, confirmación en reactivación y errores humanizados
Las vistas `/administracion/usuarios` y su modal de asignaciones SHALL renderizarse en modo solo lectura (con banner superior y controles deshabilitados) para usuarios `INACTIVO`, ocultar o deshabilitar la acción **Desactivar** sobre la propia cuenta autenticada, exigir confirmación y estado de carga al **Reactivar**, usar `noValidate`, y aplicar `humanizarErrorServidor` con `ocultarMetadatosTecnicos` en todas sus alertas.

#### Scenario: Edición bloqueada para usuario inactivo
- **WHEN** un administrador abre las asignaciones de un usuario en estado `INACTIVO`
- **THEN** la interfaz muestra un banner superior de solo lectura y deshabilita la modificación de roles y alcances

#### Scenario: Auto-desactivación bloqueada y confirmación al reactivar
- **WHEN** el administrador visualiza su propia fila o presiona **Reactivar** en un usuario inactivo
- **THEN** no puede desactivar su propia cuenta y la reactivación solicita confirmación explícita mostrando estado de carga mientras se procesa
