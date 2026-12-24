# ms-plt/rbac Specification

## Purpose
TBD - created by archiving change rf37-1-int1-msplt. Update Purpose after archive.

## Requirements

### Requirement: Catálogo oficial de permisos atómicos y roles base protegidos

`MS-PLT` SHALL mantener un catálogo sembrado de **31 permisos atómicos** en formato `recurso:accion` (incluyendo los 5 permisos de evaluaciones `comites:gestionar`, `asignaciones:autorizar_excepcion`, `evaluaciones:leer_resultados`, `evaluaciones:consolidar` y `conflictos_interes:gestionar`, conservando intactos `rubricas:gestionar`, `evaluaciones:calificar`, `evaluaciones:registrar_propia`, `evaluaciones:aprobar_beca`, `evaluaciones:rechazar_beca`, `calendario:gestionar` y `calendario:activar_periodo`) y los 9 roles base de sistema (`DIRECCION`, `COORDINADOR_PROGRAMA`, `MIEMBRO_COMITE`, `ADMIN_FINANCIERO`, `AUDITOR_INTERNO`, `AUDITOR_EXTERNO`, `ENLACE_UNIVERSIDAD`, `POSTULANTE`, `BECARIO`), prohibiendo eliminar roles de sistema (`409 ROL_SISTEMA_PROTEGIDO`), excluyendo `rubricas:gestionar` de `ADMIN_FINANCIERO` (`RN-PLT-02`) y aplicando la siguiente matriz inicial para los 5 permisos de evaluaciones:

- `comites:gestionar` (sensible): asignado exclusivamente a `COORDINADOR_PROGRAMA` (no asignado a `DIRECCION`).
- `asignaciones:autorizar_excepcion` (sensible): asignado a `COORDINADOR_PROGRAMA` y `DIRECCION` (alineado con `RN-POS-04` y `RN-POS-06`).
- `evaluaciones:leer_resultados` (no sensible): asignado a `COORDINADOR_PROGRAMA`, `DIRECCION` y `AUDITOR_INTERNO`.
- `evaluaciones:consolidar` (sensible): asignado a `COORDINADOR_PROGRAMA` y `DIRECCION`.
- `conflictos_interes:gestionar` (sensible): asignado a `COORDINADOR_PROGRAMA` y `DIRECCION`.
- Ninguno de estos 5 permisos SHALL asignarse por defecto a `ADMIN_FINANCIERO`, `MIEMBRO_COMITE`, `AUDITOR_EXTERNO`, `ENLACE_UNIVERSIDAD`, `POSTULANTE` ni `BECARIO`.

Además, la siembra inicial SHALL ser evolutiva e idempotente sobre bases de datos existentes: al incorporarse nuevos permisos al catálogo oficial, SHALL insertarlos y propagarlos únicamente a los roles de sistema correspondientes sin sobrescribir personalizaciones ni revocaciones previas sobre permisos ya sembrados.

#### Scenario: Protección de roles de sistema e invariantes de matriz inicial

- **GIVEN** el catálogo RBAC sembrado en `MS-PLT` con los 31 permisos oficiales y 9 roles base
- **WHEN** se consulta la matriz inicial o se intenta eliminar un rol de sistema como `ADMIN_FINANCIERO`
- **THEN** el catálogo contiene exactamente 31 permisos únicos con identificadores UUIDv7, `ADMIN_FINANCIERO` no posee `rubricas:gestionar` ni ninguno de los 5 nuevos permisos de evaluaciones, `MIEMBRO_COMITE` conserva únicamente `convocatorias:leer`, `programas:leer`, `evaluaciones:calificar` y `evaluaciones:registrar_propia` (sin acceso a resultados de terceros, comités, excepciones, consolidación ni gestión de conflictos), `COORDINADOR_PROGRAMA` posee los 5 nuevos permisos, `DIRECCION` posee 4 de ellos (`asignaciones:autorizar_excepcion`, `evaluaciones:leer_resultados`, `evaluaciones:consolidar`, `conflictos_interes:gestionar`) sin `comites:gestionar`, `AUDITOR_INTERNO` posee `evaluaciones:leer_resultados` pero no permisos de mutación de evaluaciones, únicamente `DIRECCION` posee por defecto `calendario:activar_periodo` y la eliminación de cualquier rol de sistema es rechazada con `409 ROL_SISTEMA_PROTEGIDO`.

#### Scenario: Evolución idempotente de la semilla sobre una base previa con 26 permisos

- **GIVEN** una base de datos de `MS-PLT` previamente sembrada con el catálogo anterior de 26 permisos y con una revocación administrativa legítima sobre un permiso preexistente de un rol de sistema
- **WHEN** se ejecuta la siembra RBAC dos veces consecutivas con el catálogo ampliado de 31 permisos
- **THEN** se insertan exactamente los 5 permisos nuevos sin duplicados (total 31), se asignan únicamente a los roles de sistema previstos (`COORDINADOR_PROGRAMA`, `DIRECCION` según matriz y `AUDITOR_INTERNO` solo `evaluaciones:leer_resultados`), no se asignan a los 6 roles excluidos y se preserva intacta la revocación previa sobre el permiso preexistente.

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

### Requirement: Coherencia de permisos de evaluación entre `MS-PLT`, documentación estándar y realm de Keycloak

El realm compartido de Keycloak (`deploy/keycloak/ascenso-realm.json`) SHALL declarar en `ascenso-permissions` los 6 roles de cliente de evaluación (`rubricas:gestionar`, `comites:gestionar`, `asignaciones:autorizar_excepcion`, `evaluaciones:leer_resultados`, `evaluaciones:consolidar`, `conflictos_interes:gestionar`). El fixture local generado con `scripts/generar-realm-local.py` SHALL mantener paridad verificable para `coordinador.local`, `miembro-comite.local` y `direccion.local`, y `docs/est_ndar_de_permisos_y_realm.md` SHALL documentar los 5 códigos nuevos y aclarar el uso de `evaluaciones:calificar`.

#### Scenario: Disponibilidad de los 6 permisos de evaluación en `ascenso-permissions` y usuarios locales verificados

- **GIVEN** el archivo del realm compartido `deploy/keycloak/ascenso-realm.json` y el overlay local `Apps/services/ms-becas/deploy/local/keycloak-overlay.json`
- **WHEN** se regenera el fixture local con `scripts/generar-realm-local.py` y se ejecuta `scripts/generar-realm-local.py --check`
- **THEN** el cliente `ascenso-permissions` contiene `rubricas:gestionar`, `comites:gestionar`, `asignaciones:autorizar_excepcion`, `evaluaciones:leer_resultados`, `evaluaciones:consolidar` y `conflictos_interes:gestionar`, el realm compartido no contiene usuarios ni secretos, el fixture local contiene a `coordinador.local`, `miembro-comite.local` y `direccion.local` con sus roles de realm, acción `CONFIGURE_TOTP` y permisos `ascenso-permissions` esperados, y el comando de verificación finaliza con código de salida `0`.

### Requirement: Protección contra eliminación de roles en uso, permisos críticos de Dirección y consulta PBAC para asignación
El sistema `MS-PLT` SHALL impedir eliminar un rol personalizado con usuarios asignados devolviendo `409 Conflict` (`ROL_EN_USO`) tanto por verificación previa como por traducción de FK `23503`, proteger los permisos críticos de gobernanza de `DIRECCION` (`roles:gestionar`, `usuarios:asignar_roles`), y permitir lectura de `GET /api/v1/roles` a usuarios con `roles:gestionar` o `usuarios:asignar_roles`.

#### Scenario: Eliminación de rol personalizado con asignaciones activas
- **WHEN** un administrador intenta eliminar un rol personalizado que tiene al menos un usuario asignado (o colisiona con la restricción FK `23503`)
- **THEN** el sistema responde `409 Conflict` con `codigo = ROL_EN_USO` en lugar de `500 Internal Server Error`

#### Scenario: Protección contra auto-bloqueo de permisos en el rol DIRECCION
- **WHEN** se intenta remover `roles:gestionar` o `usuarios:asignar_roles` del rol base `DIRECCION`
- **THEN** el sistema rechaza la operación con error de regla de negocio en español

#### Scenario: Consulta de roles permitida para asignar roles a usuarios
- **WHEN** un usuario autenticado con `usuarios:asignar_roles` (sin `roles:gestionar`) consulta `GET /api/v1/roles`
- **THEN** el sistema responde `200 OK` con el listado de roles disponibles
