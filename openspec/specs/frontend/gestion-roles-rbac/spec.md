# frontend/gestion-roles-rbac Specification

## Purpose
TBD - created by archiving change pantallas-plt-admin-int1-frontend. Update Purpose after archive.

## Requirements

### Requirement: Consulta protegida de roles y catálogo oficial de permisos
El portal SHALL mostrar en `/administracion/roles` el listado de los 9 roles base de sistema y los roles personalizados registrados en `MS-PLT`, junto con el catálogo oficial de permisos atómicos agrupados por módulo y marca de sensibilidad, exigiendo el permiso `roles:gestionar`.

#### Scenario: Usuario con permiso roles:gestionar consulta roles y permisos
- **GIVEN** un usuario interno autenticado con 2FA y el permiso `roles:gestionar` en su sesión
- **WHEN** accede a `/administracion/roles`
- **THEN** el portal consulta `GET /api/v1/roles` y `GET /api/v1/permisos` a través del proxy BFF, muestra indicadores de roles de sistema, roles personalizados y permisos totales, y diferencia visualmente los roles con `esSistema: true` y los permisos con `esSensible: true`.

#### Scenario: Usuario sin permiso roles:gestionar accede a la vista
- **GIVEN** un usuario autenticado cuyo token no contiene `roles:gestionar`
- **WHEN** navega a `/administracion/roles`
- **THEN** el portal bloquea el contenido operativo y presenta un estado informativo indicando que carece del permiso `roles:gestionar` sin disparar mutaciones hacia `MS-PLT`.

### Requirement: Creación y edición de roles con matriz de permisos y concurrencia optimista
El portal SHALL permitir crear roles personalizados y actualizar la configuración y matriz de permisos atómicos de un rol enviando `versionEsperada` para control de concurrencia optimista, protegiendo el código inmutable de los roles existentes.

#### Scenario: Creación exitosa de un rol personalizado
- **GIVEN** un operador con permiso `roles:gestionar` en el formulario de nuevo rol
- **WHEN** ingresa nombre, código opcional, descripción, preferencia `exige2FA`, selecciona al menos un permiso del catálogo y confirma
- **THEN** el portal envía `POST /api/v1/roles`, cierra el modal al recibir `201 Created` y actualiza el listado mostrando el nuevo rol con su versión inicial.

#### Scenario: Edición concurrente rechazada con conflicto de versión
- **GIVEN** un operador editando la matriz de permisos de un rol cuya versión cambió previamente en el servidor
- **WHEN** envía `PUT /api/v1/roles/{rolId}` con `versionEsperada` desactualizada y el servidor responde `409`
- **THEN** el portal mantiene abierto el contexto de edición, muestra la alerta de error estructurada y ofrece recargar el estado vigente del rol.

### Requirement: Protección contra eliminación de roles base de sistema
El portal SHALL impedir en interfaz la acción de eliminación sobre cualquier rol con `esSistema: true` y exigir confirmación explícita antes de eliminar un rol personalizado mediante `DELETE /api/v1/roles/{rolId}`.

#### Scenario: Intento sobre rol base frente a eliminación de rol personalizado
- **GIVEN** el listado de roles en `/administracion/roles`
- **WHEN** el operador inspecciona un rol con `esSistema: true` y un rol personalizado con `esSistema: false`
- **THEN** la acción de eliminar permanece deshabilitada u oculta para el rol de sistema, mientras que en el rol personalizado abre un diálogo de confirmación y ejecuta `DELETE /api/v1/roles/{rolId}` refrescando la tabla tras `204 No Content`.

### Requirement: Bloqueo de 2FA en roles protegidos, validación de permisos obligatorios, refresco desde servidor y errores humanizados
La vista `/administracion/roles` SHALL bloquear la desactivación del requisito de 2FA en los 6 roles sistema protegidos, validar que todo rol conserve al menos un permiso antes de guardar, pedir confirmación al revocar permisos o 2FA, refrescar la lista desde servidor tras actualizar, usar `noValidate`, y presentar todos los errores mediante `humanizarErrorServidor` y `ProblemAlert` con `ocultarMetadatosTecnicos`.

#### Scenario: Intento de desactivar 2FA en un rol sistema protegido
- **WHEN** el administrador abre la edición de uno de los 6 roles sistema protegidos
- **THEN** el selector de verificación en dos pasos permanece bloqueado con una explicación clara de negocio

#### Scenario: Guardado de rol sin permisos o tras error de servidor
- **WHEN** el usuario intenta guardar un rol sin permisos seleccionados o el servidor devuelve un error de negocio
- **THEN** el formulario valida y explica en español el problema sin mostrar códigos internos, UUIDs ni metadatos técnicos
