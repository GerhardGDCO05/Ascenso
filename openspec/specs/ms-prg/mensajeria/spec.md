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

### Requirement: Topología Explícita y Publicación Atómica de MovimientoFinancieroPrograma para RF-23
El sistema `MS-PRG` SHALL publicar el sobre `EventoIntegracion<MovimientoFinancieroPrograma>` en el exchange explícito `Ascenso.Programas:MovimientoFinancieroPrograma` (tipo `fanout`, routing key `""`) tanto en `RabbitMq` como en `InMemory`, persistido atómicamente vía MassTransit EF Core Outbox en toda operación que altere presupuesto o cupos del programa.

#### Scenario: Mapeo explícito del exchange MovimientoFinancieroPrograma en RabbitMq e InMemory
- **GIVEN** el bus de MassTransit de `MS-PRG` configurado con transporte `RabbitMq` o `InMemory`
- **WHEN** se resuelve la dirección de publicación para `EventoIntegracion<MovimientoFinancieroPrograma>` en la topología del bus
- **THEN** la dirección de publicación termina exactamente en `/Ascenso.Programas:MovimientoFinancieroPrograma` y no utiliza el nombre por defecto del namespace CLR

#### Scenario: Cobertura atómica en Outbox para todas las operaciones financieras y de cupos
- **GIVEN** un `ProgramaBeca` persistido en PostgreSQL con Outbox transaccional activo
- **WHEN** se confirma exitosamente cualquiera de las operaciones `ASIGNACION_PRESUPUESTO`, `REAJUSTE_DONANTE`, `RESERVA_OFERTA`, `RESERVA_RENOVACION`, `ACTIVACION_RESERVA`, `LIBERACION_RESERVA`, `EXPIRACION_RESERVA`, `DESEMBOLSO_CONFIRMADO`, `SUSPENSION`, `REANUDACION`, `REVOCACION`, `CONCLUSION_BECA` o `CIERRE_PERIODO`
- **THEN** se persiste exactamente un mensaje `EventoIntegracion<MovimientoFinancieroPrograma>` en `programas.outbox_message` dentro de la misma transacción que actualiza `programas_beca`, y ante rollback quedan `0` mensajes encolados

### Requirement: Contrato Semántico, Monotonicidad y Clasificación DEC-03 de MovimientoFinancieroPrograma
El sobre `EventoIntegracion<MovimientoFinancieroPrograma>` SHALL incluir `eventId` único (deduplicación/Inbox), `occurredAt`, `correlationId`, `producer = "ms-prg"`, `aggregateId = programaBecaId`, `aggregateVersion` estrictamente monótono, `version = 1`, payload con `tipoOperacion`, `tipoCierre` (`DEC-03`), `monto`, `moneda` ISO 4217 y snapshot completo de las 6 bolsas monetarias y conteos/cupos del programa.

#### Scenario: Clasificación obligatoria de tipoCierre según DEC-03 en liberaciones, expiraciones y revocaciones
- **GIVEN** una operación de liberación de reserva (`LIBERACION_RESERVA`), expiración automática (`EXPIRACION_RESERVA`) o revocación definitiva (`REVOCACION`)
- **WHEN** `MS-PRG` construye y encola `EventoIntegracion<MovimientoFinancieroPrograma>`
- **THEN** `tipoCierre` es obligatorio y toma exactamente `OFERTA_EXPIRADA` en expiración TTL, `OFERTA_RECHAZADA` o `OFERTA_ANULADA` en liberación de oferta según el motivo recibido, y `REVOCACION_DEFINITIVA` exclusivamente en `REVOCACION` (nunca `REVOCACION_DEFINITIVA` en cierres de oferta)

#### Scenario: Snapshot completo de bolsas DDD V7 y aggregateVersion estrictamente creciente
- **GIVEN** una secuencia de múltiples operaciones financieras sobre el mismo `ProgramaBeca` (incluyendo asignaciones con múltiples donantes en una misma solicitud)
- **WHEN** `MS-PRG` persiste los eventos `EventoIntegracion<MovimientoFinancieroPrograma>` en Outbox
- **THEN** cada evento contiene `version = 1`, `moneda` ISO 4217, las 6 bolsas monetarias (`presupuestoTotalAsignado`, `montoDesembolsadoEjecutado`, `comprometidoOfertasPendientes`, `comprometidoBecasActivas`, `comprometidoBecasSuspendidas`, `reservasRenovacionEnCurso`, `presupuestoDisponible`), los conteos/cupos (`ofertasPendientes`, `becasActivas`, `becasSuspendidas`, `reservasRenovacion`, `cupoTotal`, `cuposOcupadosActivos`, `cuposSuspendidos`, `cuposRetenidosEnOfertas`) y un `aggregateVersion` estrictamente mayor que el del evento anterior del mismo programa

### Requirement: Compatibilidad de HechoReportable y Documentación AsyncAPI 3.0 de RF-23
El sistema `MS-PRG` SHALL mantener intacta la publicación de `EventoIntegracion<HechoReportable>` hacia `Ascenso.Auditoria:HechoReportable` para RF-33, RF-34 y RF-40, y SHALL documentar el contrato oficial v1 de `MovimientoFinancieroPrograma` en `docs/contratos/ms-prg/eventos.md` y `docs/contratos/ms-prg/asyncapi.json`.

#### Scenario: Coexistencia sin regresión entre HechoReportable y MovimientoFinancieroPrograma al asignar presupuesto
- **GIVEN** un programa al cual se asigna presupuesto desde un donante con `periodoAcademicoId` en formato UUID válido
- **WHEN** se ejecuta `AsignarPresupuestoDonantes`
- **THEN** `MS-PRG` continúa publicando `EventoIntegracion<HechoReportable>` (`PRESUPUESTO_ASIGNADO` y `FONDO_DONANTE_ASIGNADO`) en `Ascenso.Auditoria:HechoReportable` y además publica `EventoIntegracion<MovimientoFinancieroPrograma>` (`ASIGNACION_PRESUPUESTO`) en `Ascenso.Programas:MovimientoFinancieroPrograma`
