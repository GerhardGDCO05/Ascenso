# Pausa y aplazamiento Specification

## Purpose

Definir la solicitud, evaluación, política oficial y reactivación académica de pausas y aplazamientos en `MS-BEC` para RF-27, reutilizando el ciclo de suspensión y reanudación de la beca.

## ADDED Requirements

### Requirement: Política oficial de duración máxima desde MS-PRG

`MS-BEC` SHALL consultar la política oficial de pausa en `MS-PRG` para el programa y periodo, y SHALL aceptar solo una respuesta vigente que repita ambas identidades, una duración máxima no negativa y `estado = ACTIVO`. La ausencia de configuración, un periodo distinto o un estado inactivo SHALL producir fallo cerrado diferenciable, sin valor sustituto ni tabla espejo local.

#### Scenario: Política vigente con duración máxima

- **GIVEN** que `MS-PRG` devuelve una política vigente para el programa y periodo con `duracionMaximaPausaPeriodos = 2` y `estado = ACTIVO`
- **WHEN** el becario solicita una pausa de dos periodos o menos
- **THEN** `MS-BEC` acepta la duración para las validaciones de la solicitud
- **AND** no persiste una copia local de la política

#### Scenario: Solicitud que excede la duración máxima

- **GIVEN** una política oficial con duración máxima de dos periodos
- **WHEN** el becario solicita una pausa de tres periodos
- **THEN** `MS-BEC` rechaza la solicitud sin persistir la pausa ni encolar eventos

#### Scenario: Política ausente, inactiva o de otro periodo

- **GIVEN** que `MS-PRG` responde `404` para un programa inexistente o sin política, devuelve otro periodo o informa estado no activo
- **WHEN** se intenta solicitar o aprobar una pausa
- **THEN** `MS-BEC` falla cerrado sin inventar duración máxima
- **AND** distingue la falta de configuración del error de dependencia no disponible

#### Scenario: Duración máxima cero

- **GIVEN** una política vigente con `duracionMaximaPausaPeriodos = 0`
- **WHEN** el becario solicita una pausa con duración positiva
- **THEN** `MS-BEC` rechaza la solicitud porque el programa no habilita pausas en ese periodo

### Requirement: Solicitud de pausa con soporte y periodo vigente

`MS-BEC` SHALL permitir al `BECARIO` propietario solicitar una pausa o aplazamiento con motivo, fechas, duración y soporte PDF de hasta 5 MB con hash SHA-256 válido. Antes de persistir, SHALL exigir que el periodo actual de `MS-PLT` coincida con el periodo vigente de la beca y que la duración no exceda la política oficial. Si falla una dependencia o validación, no SHALL persistir la pausa ni publicar eventos.

#### Scenario: Solicitud válida dentro de la duración oficial

- **GIVEN** una beca de un becario propietario, periodo actual coincidente y soporte PDF válido
- **WHEN** el becario solicita una pausa dentro de la duración máxima oficial
- **THEN** `MS-BEC` responde `201` con `pausaId` y `numeroSolicitud`
- **AND** encola `PausaBecaSolicitada` en la misma transacción local

#### Scenario: Periodo actual de MS-PLT no coincide

- **GIVEN** que `MS-PLT` informa un periodo actual distinto del periodo vigente de la beca o no responde
- **WHEN** el becario intenta solicitar la pausa
- **THEN** `MS-BEC` responde `503 DEPENDENCIA_NO_DISPONIBLE`
- **AND** no persiste la pausa ni publica sus eventos

#### Scenario: Dos pausas abiertas para la misma beca

- **GIVEN** una beca con una pausa en estado abierto
- **WHEN** se intenta registrar otra solicitud de pausa
- **THEN** `MS-BEC` rechaza con conflicto
- **AND** conserva únicamente la pausa original

#### Scenario: Fallo del comando tras subir el soporte

- **GIVEN** un PDF de soporte ya almacenado
- **WHEN** falla el comando de solicitud de pausa
- **THEN** `MS-BEC` elimina el archivo subido
- **AND** no deja una solicitud parcial

### Requirement: Evaluación y aprobación de pausa con suspensión

`MS-BEC` SHALL permitir a un `COORDINADOR_PROGRAMA` con 2FA y alcance del programa aprobar o rechazar una pausa con dictamen. Al aprobar, SHALL crear la suspensión de tipo `PAUSA_APLAZAMIENTO`, suspender las cuotas programadas de la beca y conservar la beca sin concluirla. El rechazo SHALL dejar la beca y sus cuotas sin cambio.

#### Scenario: Aprobación de pausa detiene desembolsos

- **GIVEN** una pausa solicitada y coordinación autorizada con 2FA
- **WHEN** el coordinador aprueba la pausa con `fechaRevisionObligatoria`
- **THEN** la beca pasa a `SUSPENDIDA` con `SuspensionDesembolso` de tipo `PAUSA_APLAZAMIENTO`
- **AND** las cuotas programadas quedan `SUSPENDIDO` y la beca no pasa a `CONCLUIDA`
- **AND** se encolan `PausaBecaAprobada` y los eventos de suspensión con el mismo `suspensionId` y `pausaId`

#### Scenario: Rechazo de pausa

- **GIVEN** una pausa solicitada
- **WHEN** coordinación la rechaza con justificación
- **THEN** la pausa queda rechazada
- **AND** la beca conserva su estado y sus cuotas no se suspenden

#### Scenario: Coordinador sin 2FA o sin alcance

- **GIVEN** un coordinador sin evidencia 2FA o sin el programa de la beca en `programa_ids`
- **WHEN** intenta evaluar una pausa
- **THEN** `MS-BEC` responde `401 SEGUNDO_FACTOR_REQUERIDO` o `403 PERMISO_DENEGADO`
- **AND** no modifica la pausa ni la beca

### Requirement: Coordinación financiera idempotente de pausa

La aprobación y la reactivación de pausa SHALL coordinar con `MS-PRG` los movimientos de suspensión y reanudación mediante claves idempotentes estables y una intención durable escrita antes de mutar el estado local. Un fallo remoto SHALL impedir el commit local y un reintento SHALL reutilizar la misma clave sin duplicar el movimiento.

#### Scenario: Fallo de movimiento de suspensión

- **GIVEN** que `MS-PRG` falla al registrar el movimiento de suspensión de la pausa
- **WHEN** se intenta aprobar la pausa
- **THEN** la beca, las cuotas y la pausa permanecen sin transición confirmada
- **AND** la intención durable queda disponible para reintento con la misma clave

#### Scenario: Reintento con la misma clave

- **GIVEN** una intención de movimiento de pausa pendiente tras una caída
- **WHEN** el reintento obtiene el acuse de `MS-PRG`
- **THEN** la transición local se confirma una sola vez
- **AND** no se registra un segundo movimiento financiero

### Requirement: Reactivación académica de la pausa

Para reactivar una pausa aprobada, `MS-BEC` SHALL exigir un nuevo `ReporteAcademico` aprobado con una `EvaluacionPermanencia` confirmada y `cumpleCondiciones = true`, además de coordinador con 2FA y alcance. Sin esa evidencia SHALL mantener la beca y sus cuotas suspendidas. Al reactivar, SHALL levantar la suspensión, reanudar las cuotas y confirmar el movimiento de reanudación en `MS-PRG`.

#### Scenario: Reactivación con reporte nuevo favorable

- **GIVEN** una pausa aprobada y un reporte académico nuevo con evaluación confirmada favorable
- **WHEN** coordinación reactiva la pausa indicando ese reporte y evaluación
- **THEN** la suspensión queda levantada, la beca vuelve a `ACTIVA` y las cuotas se reanudan
- **AND** `MS-PRG` confirma el movimiento de reanudación antes del commit
- **AND** se encola `BecaReactivadaTrasPausa` con `pausaId`, `suspensionId`, `reporteAcademicoId` y `evaluacionPermanenciaId`

#### Scenario: Reactivación sin evaluación favorable

- **GIVEN** una pausa aprobada sin reporte nuevo aprobado o con evaluación no confirmada o desfavorable
- **WHEN** se intenta reactivar
- **THEN** `MS-BEC` rechaza la reactivación
- **AND** la beca y las cuotas permanecen suspendidas

#### Scenario: Fallo del movimiento de reanudación

- **GIVEN** un reporte nuevo favorable y un fallo de `MS-PRG` al confirmar la reanudación
- **WHEN** se intenta reactivar la pausa
- **THEN** la beca permanece `SUSPENDIDA` y las cuotas no se reanudan
- **AND** la intención durable conserva la clave para reintento

### Requirement: Superficie HTTP y eventos de pausa sin datos sensibles

`MS-BEC` SHALL exponer `POST /api/v1/becas/{id}/pausas`, `POST /api/v1/pausas/{id}/evaluacion` y `POST /api/v1/pausas/{id}/reactivacion` con autorización de propiedad o alcance de programa, 2FA cuando corresponda y respuestas `200`, `201`, `400`, `403` y `409`. SHALL publicar `PausaBecaSolicitada`, `PausaBecaAprobada` y `BecaReactivadaTrasPausa` sin motivo libre, documento de soporte ni PII.

#### Scenario: Solicitud desde becario ajeno

- **GIVEN** un usuario autenticado que no es propietario de la beca
- **WHEN** intenta solicitar una pausa sobre esa beca
- **THEN** `MS-BEC` responde `403`
- **AND** no registra la solicitud ni publica eventos

#### Scenario: Evento de pausa sin datos sensibles

- **WHEN** se encola `PausaBecaSolicitada` o `PausaBecaAprobada`
- **THEN** el payload contiene solo identificadores, tipo, duración, fechas y, al aprobar, `suspensionId` y `fechaRevisionObligatoria`
- **AND** no contiene el motivo libre, el PDF ni datos personales
