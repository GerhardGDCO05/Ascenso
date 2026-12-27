# Delta Specification — ms-prg/presupuesto

## MODIFIED Requirements

### Requirement: Contrato Semántico del Evento PresupuestoProgramaConfirmado
El sistema `MS-PRG` SHALL publicar `PresupuestoProgramaConfirmado` (versión `1`) reportando `PresupuestoEjecutadoResultante`, `ComprometidoBecasActivasResultante`, `PresupuestoDisponibleResultante`, `EstadoReserva` (`"ACTIVADA"` en activación interna y `"CONFIRMADA"` en confirmación clásica), `CuposOcupadosResultantes`, `CorrelationId` y `Version = 1`. El flujo `MS-BEC` MUST usar la respuesta HTTP síncrona de `/activar` sin consumir este evento.

#### Scenario: Activación interna emite PresupuestoEjecutado real y ComprometidoBecasActivasResultante actualizado
- **GIVEN** un `ProgramaBeca` con `PresupuestoTotalAsignado = 10000.00`, `PresupuestoEjecutado = 500.00`, `ComprometidoBecasActivas = 1000.00`, una reserva `Confirmada` por `2000.00` y `1` cupo, y un encabezado `X-Correlation-Id` válido
- **WHEN** se ejecuta la activación interna de la reserva (`POST /internal/v1/programas/{programaBecaId}/reservas/{reservaId}/activar`)
- **THEN** el evento `PresupuestoProgramaConfirmado` encolado en el Outbox contiene `MontoConfirmado = 2000.00`, `PresupuestoEjecutadoResultante = 500.00`, `ComprometidoBecasActivasResultante = 3000.00`, `PresupuestoDisponibleResultante = 6500.00`, `EstadoReserva = "ACTIVADA"`, `CuposOcupadosResultantes` incrementado en `1`, `Version = 1` y el `CorrelationId` propagado desde la solicitud

#### Scenario: Confirmación clásica de reserva mantiene compatibilidad con ambos acumulados reales
- **GIVEN** un `ProgramaBeca` con `PresupuestoTotalAsignado = 10000.00`, `PresupuestoEjecutado = 500.00`, `ComprometidoBecasActivas = 1000.00` y una reserva clásica en estado `Reservada` por `1500.00`
- **WHEN** se ejecuta `ConfirmarReservaPresupuesto`
- **THEN** el evento emitido contiene `PresupuestoEjecutadoResultante = 2000.00`, `ComprometidoBecasActivasResultante = 1000.00`, `PresupuestoDisponibleResultante = 7000.00`, `EstadoReserva = "CONFIRMADA"` y `Version = 1`

## ADDED Requirements

### Requirement: Trazabilidad por Correlación y Audiencia JWT en Reservas Internas
El sistema `MS-PRG` SHALL aceptar el encabezado opcional `X-Correlation-Id` (UUID válido) en las cuatro rutas internas del ciclo de reservas (`/reservas`, `/confirmar`, `/activar`, `/liberar`), propagándolo a los movimientos presupuestarios y eventos de integración (con respaldo UUIDv7 cuando falte o no sea válido), y SHALL validar la audiencia JWT `ascenso-api` por defecto manteniendo los estados serializados `PENDIENTE`, `CONFIRMADA`, `ACTIVADA` y `LIBERADA`.

#### Scenario: Propagación de X-Correlation-Id en el ciclo interno de reservas
- **GIVEN** una solicitud autorizada hacia `/internal/v1/programas/{programaBecaId}/reservas`, `/confirmar`, `/activar` o `/liberar` que incluye un `X-Correlation-Id` con formato UUID válido
- **WHEN** `MS-PRG` procesa la operación
- **THEN** el `MovimientoPresupuestario` persistido y los eventos de integración emitidos (`PresupuestoProgramaReservado`, `PresupuestoProgramaConfirmado`, `ReservaPresupuestoLiberada`) conservan exactamente ese `CorrelationId`

#### Scenario: Respaldo determinista cuando X-Correlation-Id está ausente o es inválido
- **GIVEN** una solicitud autorizada hacia cualquiera de las cuatro rutas internas de reservas sin `X-Correlation-Id` o con un valor que no es UUID válido
- **WHEN** `MS-PRG` procesa la operación
- **THEN** el sistema genera un `CorrelationId` UUIDv7 válido sin rechazar la solicitud y mantiene intactos los estados serializados (`PENDIENTE`, `CONFIRMADA`, `ACTIVADA`, `LIBERADA`)

#### Scenario: Rechazo 401 ante token JWT sin audiencia ascenso-api
- **GIVEN** la configuración por defecto de `MS-PRG` con `Keycloak:Audience = "ascenso-api"` y `Keycloak:Authority` configurado
- **WHEN** un cliente presenta un token JWT válido en firma y vigencia cuya audiencia (`aud`) no incluye `ascenso-api`
- **THEN** el sistema rechaza la solicitud con `401 Unauthorized` antes de ejecutar el controlador

### Requirement: Verificación Transaccional de Idempotencia, ACK Perdido y Outbox en Reservas
El sistema `MS-PRG` SHALL garantizar en PostgreSQL que la tabla `programas.idempotencia_operaciones` (unicidad por `(clave_idempotencia, operacion)`) y el Outbox de MassTransit (`programas.outbox_message`) operen atómicamente con las reservas, evitando duplicados ante ACK perdido, colisiones concurrentes o reintentos sobre reservas ya activadas o rechazadas.

#### Scenario: Recuperación ante ACK perdido y rechazo de payload divergente en PostgreSQL
- **GIVEN** una reserva o transición interna ya persistida en PostgreSQL con `Idempotency-Key = K` cuyo acuse HTTP no llegó al cliente
- **WHEN** el cliente reintenta con `Idempotency-Key = K` y el mismo payload, y luego otro intento reutiliza `K` con un payload distinto
- **THEN** el reintento idéntico devuelve `200 OK` con el DTO persistido sin duplicar movimientos ni mensajes de Outbox, y el intento con payload distinto se rechaza con `409 IDEMPOTENCY_KEY_CONFLICTO`

#### Scenario: Fallo previo a persistir no contamina la tabla de idempotencia ni el Outbox
- **GIVEN** un programa sin cupo o saldo suficiente para una reserva con `Idempotency-Key = K`, o una activación que falla antes del commit
- **WHEN** la operación es rechazada con `409 SIN_CUPO_O_PRESUPUESTO` o aborta la transacción
- **THEN** no se inserta fila alguna en `programas.idempotencia_operaciones` ni en `programas.outbox_message`, permitiendo un reintento válido posterior

#### Scenario: Activación idempotente y bloqueo de reserva ya activada sin duplicar Outbox
- **GIVEN** una reserva confirmada que se activa exitosamente con `Idempotency-Key = K1`
- **WHEN** se consulta `programas.outbox_message` tras la activación, tras un replay con `K1` y tras un intento con clave nueva `K2`
- **THEN** existe exactamente `1` mensaje `PresupuestoProgramaConfirmado` en el Outbox, el replay con `K1` responde `200 OK` sin agregar filas y el intento con `K2` responde `409 TRANSICION_ESTADO_RESERVA_INVALIDA` sin agregar filas
