# Spec Delta: MS-AUD Hitos de Seguimiento Académico en el Historial

## Purpose

Mostrar en la línea de tiempo del becario la entrega del reporte académico, la evaluación de permanencia y la consecuencia aplicada que publica `MS-BEC` (aporte de `MS-AUD` a `RF-28`).

## ADDED Requirements

### Requirement: Hitos de seguimiento académico en la línea de tiempo

`MS-AUD` SHALL proyectar `ReporteAcademicoEntregado`, `EvaluacionPermanenciaRegistrada` y `ConsecuenciaPermanenciaAplicada` de `MS-BEC` como hechos con tipo de entidad `REPORTE_ACADEMICO` o `EVALUACION_PERMANENCIA`, asociados al becario por el último hecho de la beca, una sola vez por `eventId`, sin calificaciones ni texto libre y sin cambiar el estado vigente de la beca.

#### Scenario: Seguimiento de un periodo

- **GIVEN** una beca con hechos en el historial
- **WHEN** `MS-BEC` publica la entrega tardía del reporte, una evaluación que no cumple y la consecuencia aplicada
- **THEN** la línea de tiempo muestra `ENTREGADO` con motivo `ENTREGA_TARDIA`, `NO_CUMPLE_CONDICIONES` y `CONSECUENCIA_APLICADA`

#### Scenario: Reentrega del hito

- **GIVEN** un hito académico ya proyectado
- **WHEN** RabbitMQ lo entrega de nuevo con el mismo `eventId`
- **THEN** no se agrega otra fila

#### Scenario: Hito antes que los hechos de su beca

- **GIVEN** una beca sin hechos en el historial
- **WHEN** llega un hito académico
- **THEN** no se proyecta y la entrega se reintenta

#### Scenario: Llamado de atención

- **GIVEN** una beca `ACTIVA`
- **WHEN** se aplica un llamado de atención por permanencia
- **THEN** el hito aparece en la línea de tiempo y el estado vigente de la beca sigue `ACTIVA`
