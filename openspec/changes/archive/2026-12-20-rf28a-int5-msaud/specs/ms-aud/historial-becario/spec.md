# Spec Delta: MS-AUD Historial del Becario (HU-28A)

## Purpose

Proyectar los hechos que publica `MS-BEC` en un historial inmutable y permitir que cada becario consulte su propia línea de tiempo (`RF-28`, `HU-28A`).

## ADDED Requirements

### Requirement: Proyección del historial desde MS-BEC

`MS-AUD` SHALL consumir `HechoHistorialBecario` del intercambio `Ascenso.Becas:HechoHistorialBecario` y guardar cada hecho en `audit.evento_historial_becario` con su `occurredAt` como fecha del hecho, una sola vez por `eventId`.

#### Scenario: Hecho nuevo

- **GIVEN** `MS-BEC` publica un `HechoHistorialBecario` válido con su propio tipo de mensaje
- **WHEN** `MS-AUD` lo recibe
- **THEN** se guarda un hecho con el postulante, la beca, la cadena, el periodo, los estados, el motivo controlado y la fecha `occurredAt`

#### Scenario: Reentrega del mismo hecho

- **GIVEN** un hecho ya proyectado
- **WHEN** llega de nuevo con el mismo `eventId`
- **THEN** la entrega se confirma sin crear otra fila

#### Scenario: Hecho incompleto

- **GIVEN** un `HechoHistorialBecario` sin `estadoNuevo` o sin un identificador obligatorio
- **WHEN** `MS-AUD` lo recibe
- **THEN** no se guarda, no se reintenta y pasa a la cola de error `ms-aud.historial-becario_error`

### Requirement: Historial inmutable

El historial del becario SHALL ser append-only: el motor de base de datos SHALL rechazar cualquier `UPDATE`, `DELETE` o `TRUNCATE` sobre `audit.evento_historial_becario`.

#### Scenario: Intento de alterar un hecho

- **GIVEN** un hecho guardado
- **WHEN** se ejecuta un `UPDATE` o `DELETE` directo sobre la tabla
- **THEN** PostgreSQL rechaza la operación

### Requirement: Línea de tiempo propia del becario

Un usuario autenticado con el permiso `historial:leer_propio` (asignado por defecto a `BECARIO`) y el claim `postulante_id` SHALL consultar su historial paginado, ordenado de forma descendente por fecha del hecho, mostrando el estado de cada hecho. El postulante consultado SHALL ser siempre el del token y la vista SHALL ser de solo lectura.

#### Scenario: Consulta del historial propio

- **GIVEN** un becario autenticado con varios hechos registrados
- **WHEN** consulta `GET /api/v1/historial/mi-historial`
- **THEN** recibe solo sus hechos, del más reciente al más antiguo, aunque envíe otro identificador en la URL

#### Scenario: Usuario sin rol de becario o sin postulante

- **GIVEN** un usuario sin el permiso `historial:leer_propio`, o sin el claim `postulante_id`
- **WHEN** consulta su historial
- **THEN** el acceso es denegado con `403`, y sin autenticación con `401`

#### Scenario: Intento de modificar el historial

- **GIVEN** un becario autenticado
- **WHEN** envía `DELETE` sobre su historial
- **THEN** la API responde `405`
