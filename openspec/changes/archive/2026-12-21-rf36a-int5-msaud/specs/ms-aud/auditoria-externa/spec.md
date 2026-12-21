# Spec Delta: MS-AUD Parámetros de Exportación para Auditoría Externa (HU-36A)

## Purpose

Permitir que el personal autorizado defina qué información entregar a entes reguladores o auditorías externas (`RF-36`, `HU-36A`).

## ADDED Requirements

### Requirement: Acceso con permiso y segundo factor

Las plantillas de exportación SHALL requerir el permiso `auditoria:exportar_externa` y un token emitido tras completar el segundo factor (claim `amr` con `otp`, `totp` o `mfa`, o claim `acr` de nivel 2FA). Sin segundo factor SHALL responderse `401` con el código `SEGUNDO_FACTOR_REQUERIDO`; sin el permiso, `403`.

#### Scenario: Token sin segundo factor

- **GIVEN** un usuario con el permiso cuyo token solo registra contraseña
- **WHEN** consulta las plantillas
- **THEN** recibe `401` con el código `SEGUNDO_FACTOR_REQUERIDO`

#### Scenario: Usuario sin permiso

- **GIVEN** un usuario con segundo factor pero sin `auditoria:exportar_externa`
- **WHEN** consulta las plantillas
- **THEN** recibe `403`

### Requirement: Definición de parámetros de exportación

Un usuario autorizado SHALL crear, actualizar, listar y desactivar plantillas con: nombre único entre las activas, al menos un periodo académico, filtros opcionales de programas, donantes y universidades (vacío significa todos), al menos un contenido (resumen de fondos desembolsados, nóminas de becarios o respaldos contables) y formato preferido PDF o XLSX. Una plantilla desactivada no SHALL modificarse.

#### Scenario: Ciclo de vida de una plantilla

- **GIVEN** un usuario autorizado con segundo factor
- **WHEN** crea una plantilla, la actualiza y luego la desactiva
- **THEN** recibe `201`, `200` y `204`; la plantilla deja de aparecer en la lista de activas y un nuevo intento de modificarla responde `409`

#### Scenario: Nombre repetido

- **GIVEN** una plantilla activa con un nombre
- **WHEN** se crea otra con el mismo nombre
- **THEN** se responde `409` con el código `PLANTILLA_EXPORTACION_DUPLICADA`

#### Scenario: Parámetros inválidos

- **GIVEN** una plantilla sin periodos académicos o con un formato desconocido
- **WHEN** se intenta crear
- **THEN** se responde `400` con `PLANTILLA_EXPORTACION_INVALIDA` o `FORMATO_EXPORTACION_INVALIDO`

### Requirement: Conservación de las plantillas

Las plantillas no SHALL borrarse: PostgreSQL SHALL rechazar `DELETE` y `TRUNCATE` sobre la tabla, para que los paquetes generados mantengan su referencia.

#### Scenario: Intento de borrado directo

- **GIVEN** una plantilla registrada
- **WHEN** se ejecuta un `DELETE` directo sobre ella
- **THEN** PostgreSQL rechaza la operación
