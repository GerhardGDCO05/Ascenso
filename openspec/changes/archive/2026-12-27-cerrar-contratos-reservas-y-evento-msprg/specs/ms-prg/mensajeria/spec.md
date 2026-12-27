# Delta Specification — ms-prg/mensajeria

## ADDED Requirements

### Requirement: Topología Explícita y Contrato Oficial de PresupuestoProgramaConfirmado
El sistema `MS-PRG` SHALL publicar el evento `PresupuestoProgramaConfirmado` en el exchange explícito `Ascenso.Programas:PresupuestoProgramaConfirmado` (tipo `fanout`, routing key `""`) tanto en `RabbitMq` como en `InMemory`, entregándolo vía Outbox transaccional con semántica *at-least-once* y deduplicación en eventuales consumidores por `eventId`, documentado en AsyncAPI 3.0 bajo `docs/contratos/ms-prg/`.

#### Scenario: Mapeo explícito del exchange de PresupuestoProgramaConfirmado en RabbitMq e InMemory
- **GIVEN** el bus de MassTransit de `MS-PRG` configurado con transporte `RabbitMq` o `InMemory`
- **WHEN** se resuelve la dirección de publicación para `PresupuestoProgramaConfirmado` en la topología del bus
- **THEN** la dirección de publicación termina exactamente en `/Ascenso.Programas:PresupuestoProgramaConfirmado` y no utiliza el nombre por defecto del namespace CLR

#### Scenario: Publicación atómica en Outbox sin consumidor acoplado en MS-BEC
- **GIVEN** una activación interna de reserva completada en `MS-PRG` mediante `POST /internal/v1/programas/{programaBecaId}/reservas/{reservaId}/activar`
- **WHEN** se confirma la transacción en PostgreSQL
- **THEN** el evento `PresupuestoProgramaConfirmado` queda persistido en `programas.outbox_message` con `eventId` único y `version = 1` para entrega *at-least-once*, mientras `MS-BEC` confirma la operación exclusivamente con la respuesta HTTP `200 OK` síncrona
