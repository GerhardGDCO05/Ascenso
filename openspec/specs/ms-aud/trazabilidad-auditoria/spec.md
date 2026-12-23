# ms-aud/trazabilidad-auditoria Specification

## Purpose

Garantizar que toda decisión que afecte a un postulante o becario quede registrada automáticamente de forma inmutable y encadenada, indicando quién la tomó, cuándo, sobre qué expediente y por qué (`RF-35`, `HU-35A`, `RN-AUD-01`).

## Requirements

### Requirement: Registro automático de decisiones con datos obligatorios

`MS-AUD` SHALL crear automáticamente un `RegistroAuditoria` por cada decisión de aprobación, rechazo, suspensión, revocación o renovación recibida, capturando obligatoriamente `usuarioAutorId`, `rolAutor`, `fechaHoraExacta`, `tipoAccion` y `motivoJustificado`, junto con `microservicioOrigen`, `entidadAfectada`, `idEntidadAfectada`, `estadoAnterior`, `estadoNuevo` y `eventoOrigenId`.

#### Scenario: Registro de la suspensión de una beca

- **GIVEN** un coordinador suspende una `Beca` indicando una justificación
- **WHEN** `MS-AUD` recibe la decisión
- **THEN** se crea un `RegistroAuditoria` con `tipoAccion` `SUSPENSION`, el identificador del coordinador, la fecha y hora exacta, `estadoNuevo` `SUSPENDIDA` y la justificación indicada

#### Scenario: Decisión sin justificación

- **GIVEN** una decisión recibida sin `motivoJustificado`
- **WHEN** `MS-AUD` intenta registrarla
- **THEN** la decisión es rechazada y no se crea ningún `RegistroAuditoria`

#### Scenario: Decisión sin usuario resolutor

- **GIVEN** una decisión recibida sin `usuarioAutorId`
- **WHEN** `MS-AUD` intenta registrarla
- **THEN** la decisión es rechazada y no se crea ningún `RegistroAuditoria`

### Requirement: Encadenamiento criptográfico por secuencia

Cada `RegistroAuditoria` SHALL tener una `secuencia` única y creciente, y su `hashRegistro` SHALL calcularse con SHA-256 a partir de su contenido y del `hashRegistro` del registro anterior (`hashAnterior`).

#### Scenario: Primer registro de la cadena

- **GIVEN** que no existe ningún `RegistroAuditoria`
- **WHEN** se registra la primera decisión
- **THEN** su `secuencia` es 1 y su `hashAnterior` es el valor génesis de 64 ceros

#### Scenario: Registro posterior encadenado

- **GIVEN** un último `RegistroAuditoria` con `secuencia` N y `hashRegistro` H
- **WHEN** se registra una nueva decisión
- **THEN** el nuevo registro tiene `secuencia` N + 1 y `hashAnterior` igual a H

#### Scenario: Decisiones simultáneas

- **GIVEN** dos decisiones recibidas al mismo tiempo
- **WHEN** ambas se registran
- **THEN** obtienen secuencias distintas y consecutivas sin bifurcar la cadena

### Requirement: Inmutabilidad del registro

Un `RegistroAuditoria` registrado no SHALL poder modificarse ni eliminarse: no SHALL existir ninguna operación de edición o borrado, y el almacenamiento SHALL rechazar cualquier intento directo.

#### Scenario: Intento de modificar o eliminar un registro en el almacenamiento

- **GIVEN** un `RegistroAuditoria` registrado
- **WHEN** se intenta actualizarlo o eliminarlo directamente en el almacenamiento
- **THEN** la operación es rechazada y el registro permanece sin cambios

### Requirement: Idempotencia ante eventos duplicados

`MS-AUD` SHALL registrar cada decisión una sola vez por `eventoOrigenId`, aunque el evento se reciba varias veces.

#### Scenario: Evento recibido dos veces

- **GIVEN** una decisión ya registrada con un `eventoOrigenId` determinado
- **WHEN** el mismo evento se recibe nuevamente
- **THEN** no se crea un segundo `RegistroAuditoria` y la cadena no cambia

### Requirement: Clasificación de cierres de oferta (DEC-03)

Las becas cerradas por oferta rechazada, expirada o anulada SHALL registrarse con `tipoAccion` `CIERRE_OFERTA` y no como `REVOCACION`.

#### Scenario: Oferta de beca expirada

- **GIVEN** una oferta cerrada con `tipoCierre` `OFERTA_EXPIRADA`
- **WHEN** `MS-AUD` registra la decisión
- **THEN** el `RegistroAuditoria` tiene `tipoAccion` `CIERRE_OFERTA`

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
