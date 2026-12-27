# Spec Delta: ms-prg/presupuesto

## MODIFIED Requirements

### Requirement: Transición Interna de Confirmación, Activación sin Doble Descuento y Liberación de Reservas
El sistema `MS-PRG` SHALL exponer `POST /internal/v1/programas/{programaBecaId:guid}/reservas/{reservaId:guid}/{confirmar|activar|liberar}` bajo `programas:asignar_cupos` con `Idempotency-Key` obligatorio y sin requerir cuerpo JSON. SHALL rechazar con `409 RESERVA_EXPIRADA` la confirmación de una reserva `Reservada` cuyo TTL (`ExpiraEn <= ahoraUtc`) ya venció, garantizar cero doble descuento (`RN-PRG-03`) en `CONFIRMADA -> ACTIVADA` y permitir liberar reservas pendientes vencidas antes del job.

#### Scenario: Confirmación interna de reserva pendiente
- **GIVEN** una `ReservaPresupuestaria` perteneciente a `programaBecaId` en estado `Reservada` (`PENDIENTE`) con `ExpiraEn > ahoraUtc`
- **WHEN** se envía `POST /internal/v1/programas/{programaBecaId}/reservas/{reservaId}/confirmar` con `Idempotency-Key`
- **THEN** el sistema transiciona la reserva a `Confirmada`, mantiene `monto` dentro de `PresupuestoReservado` y `cupos` dentro de `CuposReservados` (ofertas pendientes por aceptar), registra `MovimientoPresupuestario` de tipo `ConfirmacionReserva` y responde `200 OK` con `{ reservaId, estado: "CONFIRMADA", monto, cupos, expiraEn }`.

#### Scenario: Rechazo 409 RESERVA_EXPIRADA al confirmar una reserva pendiente vencida antes del job
- **GIVEN** una `ReservaPresupuestaria` perteneciente a `programaBecaId` en estado `Reservada` (`PENDIENTE`) con `ExpiraEn <= ahoraUtc` que aún no ha sido procesada por el job de expiración
- **WHEN** se envía `POST /internal/v1/programas/{programaBecaId}/reservas/{reservaId}/confirmar` con `Idempotency-Key`
- **THEN** el sistema rechaza la operación con `409 Conflict` y `ProblemDetails.Extensions["codigo"] = "RESERVA_EXPIRADA"`, sin modificar el estado de la reserva, sin registrar movimientos y sin alterar saldos ni cupos.

#### Scenario: Activación interna de reserva confirmada sin doble descuento sobre disponible
- **GIVEN** una `ReservaPresupuestaria` perteneciente a `programaBecaId` en estado `Confirmada` (`CONFIRMADA`) con `monto` y `cupos` reflejados en `PresupuestoReservado` y `CuposReservados` (aun cuando `ExpiraEn <= ahoraUtc`)
- **WHEN** se envía `POST /internal/v1/programas/{programaBecaId}/reservas/{reservaId}/activar` con `Idempotency-Key`
- **THEN** el sistema transiciona la reserva a `Activada`, descuenta `PresupuestoReservado -= monto` y suma `ComprometidoBecasActivas += monto`, descuenta `CuposReservados -= cupos` y suma `CuposOcupados += cupos` manteniendo exactamente iguales `PresupuestoDisponible` y `CuposDisponibles` (sin doble descuento), registra `MovimientoPresupuestario` de tipo `ActivacionBeca` y responde `200 OK` con `{ reservaId, estado: "ACTIVADA", monto, cupos, expiraEn }`.

#### Scenario: Liberación interna de reserva pendiente o confirmada restituyendo disponibilidad
- **GIVEN** una `ReservaPresupuestaria` perteneciente a `programaBecaId` en estado `Reservada` (`PENDIENTE`, vigente o con `ExpiraEn <= ahoraUtc` antes de la corrida del job) o `Confirmada` (`CONFIRMADA`)
- **WHEN** se envía `POST /internal/v1/programas/{programaBecaId}/reservas/{reservaId}/liberar` con `Idempotency-Key`
- **THEN** el sistema transiciona la reserva a `Liberada`, descuenta `PresupuestoReservado -= monto` y `CuposReservados -= cupos` restituyendo ambos al disponible del programa, registra `MovimientoPresupuestario` de tipo `LiberacionReserva`, responde `200 OK` con `{ reservaId, estado: "LIBERADA", monto, cupos, expiraEn }` y una corrida posterior del job de expiración omite la reserva sin doble restitución.

#### Scenario: Liberación interna de reserva activada por revocación o conclusión acordada sin doble descuento
- **GIVEN** una `ReservaPresupuestaria` perteneciente a `programaBecaId` en estado `Activada` (`ACTIVADA`) sin un cierre terminal previo registrado sobre su referencia o beca, y un programa con `ComprometidoBecasActivas >= monto` y `CuposOcupados >= cupos`
- **WHEN** se envía `POST /internal/v1/programas/{programaBecaId}/reservas/{reservaId}/liberar` con `Idempotency-Key` (y motivo opcional de cierre acordado)
- **THEN** el sistema transiciona la reserva a `Liberada`, descuenta `ComprometidoBecasActivas -= monto` y `CuposOcupados -= cupos` restituyendo ambos a `PresupuestoDisponible` y `CuposDisponibles`, registra `MovimientoPresupuestario` de tipo `LiberacionReserva`, encola `ReservaPresupuestoLiberada` en el Outbox y responde `200 OK` con `{ reservaId, estado: "LIBERADA", monto, cupos, expiraEn }`.

#### Scenario: Rechazo de liberación desde activada cuando el saldo o cupo ya fue liquidado o es insuficiente
- **GIVEN** una `ReservaPresupuestaria` en estado `Activada` cuyo compromiso ya fue liquidado por un movimiento terminal (`REVOCACION_BECA` o `CONCLUSION_BECA`) o donde `ComprometidoBecasActivas < monto` o `CuposOcupados < cupos`
- **WHEN** se envía `POST /internal/v1/programas/{programaBecaId}/reservas/{reservaId}/liberar` con una `Idempotency-Key` distinta de cualquier liberación previa
- **THEN** el sistema rechaza la operación con `409 Conflict` (`RESERVA_YA_LIQUIDADA_POR_MOVIMIENTO`, `SALDO_COMPROMETIDO_INSUFICIENTE` o `CUPO_COMPROMETIDO_INSUFICIENTE`) sin alterar saldos ni cupos ni transicionar la reserva.

#### Scenario: Rechazo de transición inválida de estado en reserva interna
- **GIVEN** una `ReservaPresupuestaria` cuya transición solicitada no es válida (incluyendo una reserva ya expirada por el job en estado `Liberada` con `MotivoLiberacion = "EXPIRACION_AUTOMATICA_TTL"`, o intentar `activar` desde `Reservada`/`Liberada`, `confirmar` desde `Activada`/`Liberada` o `liberar` desde `Liberada`) con una `Idempotency-Key` distinta de la operación original
- **WHEN** se procesa el comando de transición
- **THEN** el sistema rechaza la operación con `409 Conflict` y `codigo = "TRANSICION_ESTADO_RESERVA_INVALIDA"` sin modificar saldos ni cupos.

## ADDED Requirements

### Requirement: Contrato Semántico del Evento PresupuestoProgramaConfirmado
El sistema `MS-PRG` SHALL publicar `PresupuestoProgramaConfirmado` reportando siempre el saldo real de `PresupuestoEjecutado` en `PresupuestoEjecutadoResultante` y el saldo real de `ComprometidoBecasActivas` en el campo aditivo `ComprometidoBecasActivasResultante`. Este evento no tiene actualmente consumidores activos en `MS-BEC`, `MS-AUD`, `MS-PLT` ni `MS-POS`, y su contrato MUST mantener compatibilidad estructural con el flujo clásico `ConfirmarReservaPresupuesto`.

#### Scenario: Activación interna emite PresupuestoEjecutado real y ComprometidoBecasActivasResultante actualizado
- **GIVEN** un `ProgramaBeca` con `PresupuestoEjecutado = 500.00`, `ComprometidoBecasActivas = 1000.00` y una reserva `Confirmada` por `2000.00` y `1` cupo
- **WHEN** se ejecuta la activación interna de la reserva (`ActivarReservaInterna`)
- **THEN** el evento `PresupuestoProgramaConfirmadoDominioEvent` y el evento de integración `PresupuestoProgramaConfirmado` publicado en el Outbox contienen `MontoConfirmado = 2000.00`, `PresupuestoEjecutadoResultante = 500.00`, `ComprometidoBecasActivasResultante = 3000.00` y `CuposOcupadosResultantes` incrementado en `1`.

#### Scenario: Confirmación clásica de reserva mantiene compatibilidad con ambos acumulados reales
- **GIVEN** un `ProgramaBeca` con `PresupuestoEjecutado = 500.00`, `ComprometidoBecasActivas = 1000.00` y una reserva clásica en estado `Reservada` por `1500.00`
- **WHEN** se ejecuta `ConfirmarReservaPresupuesto`
- **THEN** el evento emitido contiene `PresupuestoEjecutadoResultante = 2000.00` y `ComprometidoBecasActivasResultante = 1000.00`.
