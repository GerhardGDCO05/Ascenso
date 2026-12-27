## MODIFIED Requirements

### Requirement: Verificación Transaccional de Idempotencia y Recuperación de ACK Perdido en Movimientos
El sistema `MS-PRG` SHALL garantizar en PostgreSQL que `POST /internal/v1/programas/{programaBecaId}/movimientos-presupuesto` y `GET /internal/v1/programas/{programaBecaId}/movimientos-presupuesto/por-clave/{clave}` operen sobre `programas.idempotencia_operaciones` sin duplicar asientos, sin contaminar idempotencia tras fallos financieros o conflictos de concurrencia optimista (`409 CONFLICTO_CONCURRENCIA`) y convergiendo ante colisiones concurrentes.

#### Scenario: ACK durable, replay idempotente 200 y rechazo 409 ante payload divergente en PostgreSQL
- **GIVEN** un programa con saldo comprometido suficiente en PostgreSQL y una `Idempotency-Key = K`
- **WHEN** se ejecuta el movimiento inicial, se reintenta con el mismo payload simulando ACK perdido y luego se reintenta con `K` y un monto diferente
- **THEN** la ejecución inicial persiste exactamente un movimiento y un registro en `programas.idempotencia_operaciones`, el replay devuelve `200 OK` con el mismo `movimientoId` y `huellaPayload` sin alterar saldos nuevamente, y el intento divergente falla con `409 IDEMPOTENCY_KEY_CONFLICTO`

#### Scenario: Fallo financiero previo no contamina la tabla de idempotencia en PostgreSQL
- **GIVEN** un programa cuyo `comprometidoBecasActivas` es insuficiente para el monto solicitado con `Idempotency-Key = K`
- **WHEN** el movimiento falla con `409 SALDO_COMPROMETIDO_INSUFICIENTE`
- **THEN** no se inserta ninguna fila en `programas.idempotencia_operaciones` ni en `programas.movimientos_presupuestarios`, permitiendo un reintento válido posterior cuando el saldo esté disponible

#### Scenario: Recuperación tras ACK perdido mediante consulta por clave y convergencia concurrente
- **GIVEN** un movimiento ya comprometido en PostgreSQL con `Idempotency-Key = K` y solicitudes concurrentes compitiendo con la misma clave sobre el índice único `ux_idempotencia_operaciones_clave_operacion`
- **WHEN** el cliente consulta `GET /por-clave/{K}` tras perder el ACK o múltiples hilos envían la misma operación en paralelo
- **THEN** `GET /por-clave/{K}` devuelve exactamente el mismo `movimientoId`, `referenciaId`, `claveIdempotencia`, `estado = "REGISTRADO"` y `huellaPayload`, `GET /por-clave/{K}` sobre otro programa devuelve `404`, y todas las solicitudes concurrentes convergen a un único movimiento sin doble descuento

#### Scenario: Concurrencia entre DESEMBOLSO_CONFIRMADO y REVOCACION sobre el mismo programa protege saldos con 409 CONFLICTO_CONCURRENCIA
- **GIVEN** un `ProgramaBeca` en PostgreSQL con una beca activa comprometida y dos transacciones concurrentes con claves distintas que leen la misma versión del programa para ejecutar `DESEMBOLSO_CONFIRMADO` y `REVOCACION` respectivamente
- **WHEN** ambas transacciones intentan confirmar sus cambios sobre `ProgramaBeca`
- **THEN** exactamente una operación confirma su asiento y actualiza los saldos, la otra es rechazada con `409 CONFLICTO_CONCURRENCIA` por el token de concurrencia optimista (`version`), no se corrompen los saldos ni cupos y la operación rechazada deja `0` filas en `programas.idempotencia_operaciones`
