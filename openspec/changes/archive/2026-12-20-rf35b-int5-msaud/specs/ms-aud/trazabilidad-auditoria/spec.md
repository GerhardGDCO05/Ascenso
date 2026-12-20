# Spec Delta: MS-AUD Búsqueda y Verificación de la Bitácora (HU-35B)

## Purpose

Permitir que Dirección y Auditoría Interna reconstruyan cronológicamente las decisiones de un expediente y verifiquen que la bitácora no fue alterada (`RF-35`, `HU-35B`, `RN-AUD-01`).

## ADDED Requirements

### Requirement: Búsqueda de la bitácora por personal autorizado

Solo los usuarios con el permiso `auditoria:leer` (asignado a `DIRECCION` y `AUDITOR_INTERNO`) SHALL consultar la bitácora de decisiones, de forma paginada (de 1 a 100 registros por página) y filtrable por rango de fechas, postulante o becario, beca, programa y usuario resolutor, ordenada cronológicamente por `secuencia`. Cada registro SHALL mostrar fecha, hora, responsable, estado asignado y justificación.

#### Scenario: Reconstrucción cronológica de un expediente

- **GIVEN** un usuario con el permiso `auditoria:leer` y varias decisiones registradas sobre un mismo becario
- **WHEN** consulta la bitácora filtrando por ese becario
- **THEN** obtiene todas sus decisiones en orden cronológico, cada una con fecha, hora, responsable, estado asignado y justificación

#### Scenario: Búsqueda por usuario resolutor y rango de fechas

- **GIVEN** un usuario con el permiso `auditoria:leer`
- **WHEN** consulta la bitácora filtrando por un coordinador resolutor y un rango de fechas
- **THEN** obtiene únicamente las decisiones de ese coordinador dentro del rango, paginadas

#### Scenario: Paginación inválida

- **GIVEN** un usuario autorizado
- **WHEN** solicita una página menor que 1, un tamaño de página fuera del rango de 1 a 100 o un rango de fechas invertido
- **THEN** la consulta es rechazada con `400 CONSULTA_INVALIDA`

#### Scenario: Usuario sin permiso

- **GIVEN** un usuario autenticado sin el permiso `auditoria:leer`
- **WHEN** intenta consultar la bitácora
- **THEN** el acceso es denegado con `403`, y sin autenticación con `401`

### Requirement: Verificación de integridad de la cadena

`MS-AUD` SHALL permitir a los usuarios con `auditoria:leer` verificar la integridad de toda la cadena recalculando cada `hashRegistro` y su encadenamiento con el eslabón anterior, e informar la primera `secuencia` comprometida si existe una discrepancia.

#### Scenario: Cadena íntegra

- **GIVEN** una cadena de registros sin alteraciones
- **WHEN** un auditor interno solicita la verificación de integridad
- **THEN** el resultado indica que la cadena es íntegra y la cantidad de registros verificados

#### Scenario: Manipulación directa en la base de datos

- **GIVEN** un administrador que desactiva el trigger de inmutabilidad y reescribe la justificación de un registro
- **WHEN** un auditor interno solicita la verificación de integridad
- **THEN** el resultado indica que la cadena está comprometida e identifica la `secuencia` alterada

### Requirement: Bitácora de solo lectura en la API

La API de `MS-AUD` SHALL exponer la bitácora únicamente para lectura y verificación, sin ninguna operación de creación, modificación ni eliminación de registros.

#### Scenario: Intento de editar la bitácora por la API

- **GIVEN** un usuario autorizado
- **WHEN** envía una petición `POST`, `PUT`, `PATCH` o `DELETE` sobre la bitácora
- **THEN** la API responde `405` y la bitácora no cambia
