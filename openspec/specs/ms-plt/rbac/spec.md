# ms-plt/rbac Specification

## Purpose
TBD - created by archiving change rf37-1-int1-msplt. Update Purpose after archive.

## Requirements

### Requirement: Catálogo oficial de permisos atómicos y roles base protegidos

`MS-PLT` SHALL mantener un catálogo sembrado de permisos atómicos en formato `recurso:accion` (incluyendo `calendario:gestionar` y el permiso sensible `calendario:activar_periodo` asignado por defecto únicamente a `DIRECCION`) y los 9 roles base de sistema (`DIRECCION`, `COORDINADOR_PROGRAMA`, `MIEMBRO_COMITE`, `ADMIN_FINANCIERO`, `AUDITOR_INTERNO`, `AUDITOR_EXTERNO`, `ENLACE_UNIVERSIDAD`, `POSTULANTE`, `BECARIO`), prohibiendo eliminar roles de sistema (`409 ROL_SISTEMA_PROTEGIDO`) y excluyendo `rubricas:gestionar` de `ADMIN_FINANCIERO`.

#### Scenario: Protección de roles de sistema e invariantes de matriz inicial

- **GIVEN** el catálogo RBAC sembrado en `MS-PLT`
- **WHEN** se consulta la matriz inicial o se intenta eliminar un rol de sistema como `ADMIN_FINANCIERO`
- **THEN** `ADMIN_FINANCIERO` no posee `rubricas:gestionar`, `MIEMBRO_COMITE` posee únicamente evaluación propia, únicamente `DIRECCION` posee por defecto `calendario:activar_periodo` y la eliminación de cualquier rol de sistema es rechazada con `409 ROL_SISTEMA_PROTEGIDO`.

### Requirement: Creación y actualización dinámica de roles con sincronización Keycloak y auditoría

Un usuario autenticado con 2FA y permiso `roles:gestionar` SHALL poder crear y actualizar roles asignando permisos válidos del catálogo, sincronizando el rol y sus permisos con Keycloak (revocando sesiones si se quitan permisos sensibles) y publicando `RolPermisosActualizado` hacia `MS-AUD` con actor, fecha UTC y detalle antes/después.

#### Scenario: Creación exitosa de un rol personalizado con 2FA y permiso granular

- **GIVEN** un administrador autenticado con 2FA y permiso `roles:gestionar`
- **WHEN** envía `POST /api/v1/roles` con nombre único "Asistente de Seguimiento" y un subconjunto válido de permisos del catálogo
- **THEN** el sistema responde `201 Created`, persiste el rol en `MS-PLT`, lo sincroniza con Keycloak y publica `RolPermisosActualizado` con `eventId` UUIDv7 y detalle antes/después.

### Requirement: Aislamiento PBAC estricto, verificación 2FA y concurrencia optimista

Los endpoints de gestión RBAC de `MS-PLT` SHALL rechazar con `401 SEGUNDO_FACTOR_REQUERIDO` peticiones sin 2FA activo y con `403 Forbidden` a usuarios sin `roles:gestionar`; además SHALL rechazar roles vacíos o con permisos inválidos (`400`), nombres o códigos duplicados (`409 ROL_DUPLICADO`) y ediciones concurrentes con versión obsoleta (`409 CONCURRENCY_CONFLICT`).

#### Scenario: Bloqueo por ausencia de permiso o 2FA y conflicto de concurrencia optimista

- **GIVEN** un usuario `ADMIN_FINANCIERO` sin `roles:gestionar`, un usuario sin 2FA, y dos ediciones simultáneas sobre un mismo rol
- **WHEN** intentan operar sobre `/api/v1/roles`
- **THEN** el usuario sin `roles:gestionar` recibe `403 Forbidden`, el usuario sin 2FA recibe `401 SEGUNDO_FACTOR_REQUERIDO`, un rol duplicado recibe `409 ROL_DUPLICADO`, un rol sin permisos recibe `400 Bad Request` y la edición concurrente recibe `409 CONCURRENCY_CONFLICT`.
