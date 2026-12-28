# Spec Delta: ms-prg/mensajeria

## ADDED Requirements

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
