# Spec Delta: MS-AUD Hitos de Pausa en el Historial (RF-27)

## Purpose

Mostrar en la línea de tiempo del becario los hitos de pausa o aplazamiento que publica `MS-BEC` (`RF-27`, aporte de `MS-AUD` a `RF-28`).

## ADDED Requirements

### Requirement: Hitos de pausa en la línea de tiempo

`MS-AUD` SHALL proyectar `PausaBecaSolicitada`, `PausaBecaAprobada` y `BecaReactivadaTrasPausa` de `MS-BEC` como hechos con tipo de entidad `PAUSA_APLAZAMIENTO`, asociados al becario por el último hecho de la beca, una sola vez por `eventId`, sin texto libre y sin cambiar el estado vigente de la beca.

#### Scenario: Ciclo de una pausa

- **GIVEN** una beca con hechos en el historial
- **WHEN** `MS-BEC` publica la solicitud, la aprobación y la reactivación de su pausa
- **THEN** la línea de tiempo del becario muestra `SOLICITADA`, `APROBADA_ACTIVA` y `REACTIVADA` con el identificador de la pausa

#### Scenario: Reentrega del hito

- **GIVEN** un hito de pausa ya proyectado
- **WHEN** RabbitMQ lo entrega de nuevo con el mismo `eventId`
- **THEN** no se agrega otra fila

#### Scenario: Hito antes que los hechos de su beca

- **GIVEN** una beca sin hechos en el historial
- **WHEN** llega un hito de pausa
- **THEN** no se proyecta y la entrega se reintenta

#### Scenario: Estado vigente de la beca

- **GIVEN** una beca suspendida por una pausa aprobada
- **WHEN** la Fundación consulta la ficha del becario
- **THEN** el estado vigente de la beca es `SUSPENDIDA` y los hitos de pausa aparecen solo en la línea de tiempo
