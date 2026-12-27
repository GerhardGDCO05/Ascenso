# ms-prg/mensajeria Specification

## Purpose

Definir el comportamiento de transporte y configuración de mensajería asíncrona de `MS-PRG` mediante MassTransit con Outbox transaccional sobre RabbitMQ real en entornos desplegados y `InMemory` en entornos de prueba aislados.

## Requirements

### Requirement: Transporte MassTransit sobre RabbitMQ Configurable con Outbox Transaccional
El sistema `MS-PRG` SHALL soportar selección configurable del transporte de MassTransit entre `RabbitMq` e `InMemory` mediante la sección de configuración `Mensajeria:Transporte` y la sección `RabbitMq` (`Host`, `Port`, `VirtualHost`, `Username`, `Password`), preservando el Outbox transaccional sobre PostgreSQL (`ProgramasDbContext`). Cuando el transporte configurado sea `RabbitMq`, el servicio SHALL validar la presencia del `Host` al iniciar (*fail-fast*).

#### Scenario: Configuración válida de transporte RabbitMQ con Outbox transaccional
- **GIVEN** `Mensajeria:Transporte` igual a `"RabbitMq"` y valores válidos en `RabbitMq:Host`, `RabbitMq:Port`, `RabbitMq:VirtualHost`, `RabbitMq:Username` y `RabbitMq:Password`
- **WHEN** el host de `MS-PRG` registra sus dependencias de infraestructura
- **THEN** MassTransit se configura con el transporte `RabbitMQ` y el Outbox transaccional sobre PostgreSQL para encolar eventos de integración de forma atómica con las transacciones de negocio

#### Scenario: Selección de transporte InMemory para pruebas automatizadas
- **GIVEN** `Mensajeria:Transporte` igual a `"InMemory"` (o entorno de pruebas sin broker externo)
- **WHEN** el host de `MS-PRG` o una fábrica de pruebas registra sus dependencias de infraestructura
- **THEN** MassTransit utiliza el transporte `InMemory` permitiendo ejecutar la suite de pruebas sin requerir una instancia de RabbitMQ externa

#### Scenario: Rechazo fail-fast ante transporte RabbitMQ sin Host configurado
- **GIVEN** `Mensajeria:Transporte` igual a `"RabbitMq"` y `RabbitMq:Host` ausente o vacío
- **WHEN** el servicio inicializa la configuración de mensajería
- **THEN** el arranque falla de forma explícita con un error de configuración sin degradar silenciosamente a `InMemory`

### Requirement: Integración del Perfil ms-prg con RabbitMQ en Compose Local
El archivo `compose.yaml` SHALL conectar el servicio `ms-prg` (perfil `ms-prg`) al broker `rabbitmq` compartido existente, esperando su estado saludable antes de iniciar y propagando las variables de entorno `Mensajeria__Transporte`, `RabbitMq__Host`, `RabbitMq__Port`, `RabbitMq__VirtualHost`, `RabbitMq__Username` y `RabbitMq__Password`.

#### Scenario: Arranque del perfil ms-prg conectado al RabbitMQ compartido
- **GIVEN** la definición del servicio `ms-prg` bajo el perfil `ms-prg` en `compose.yaml`
- **WHEN** se levanta el entorno local con el perfil `ms-prg`
- **THEN** `ms-prg` espera a que `rabbitmq` alcance el estado `service_healthy` y recibe las credenciales y dirección del broker (`rabbitmq:5672`, `vhost "/"`) mediante variables de entorno coherentes con el servicio `rabbitmq` del mismo archivo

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
