## MODIFIED Requirements

### Requirement: Registro Atómico e Idempotente de Movimientos Presupuestarios Internos
El sistema `MS-PRG` SHALL exponer `POST /internal/v1/programas/{programaBecaId:guid}/movimientos-presupuesto` bajo `programas:asignar_cupos` con `Idempotency-Key` obligatorio para `DESEMBOLSO_CONFIRMADO`, `SUSPENSION`, `REANUDACION` y `REVOCACION`. Cada operación exitosa SHALL responder `200 OK` con `{ movimientoId, referenciaId, claveIdempotencia, estado: "REGISTRADO", huellaPayload }`, persistir el asiento con `becaId` y actualizar bolsas sin doble descuento (`RN-PRG-03`).

#### Scenario: Desembolso confirmado traslada saldo de comprometido activo a ejecutado sin alterar disponible
- **GIVEN** un programa existente con `comprometidoBecasActivas >= monto` y una solicitud válida con `tipoMovimiento = "DESEMBOLSO_CONFIRMADO"` y `monto > 0`
- **WHEN** un cliente con permiso `programas:asignar_cupos` envía `POST /internal/v1/programas/{programaBecaId}/movimientos-presupuesto` con `Idempotency-Key`
- **THEN** el sistema descuenta `comprometidoBecasActivas -= monto`, suma `presupuestoEjecutado += monto`, mantiene intactos `presupuestoDisponible` y todos los cupos, persiste el movimiento `DESEMBOLSO_CONFIRMADO` (`ConfirmacionDesembolso`) y responde `200 OK` con `{ movimientoId, referenciaId, claveIdempotencia, estado: "REGISTRADO", huellaPayload }` donde `huellaPayload` es la huella SHA-256 hex de la solicitud

#### Scenario: Suspensión de beca traslada saldo pendiente y cupo a bolsas suspendidas sin liberar disponible
- **GIVEN** un programa existente con `comprometidoBecasActivas >= monto` y `cuposOcupados >= 1`
- **WHEN** se registra `POST /internal/v1/programas/{programaBecaId}/movimientos-presupuesto` con `tipoMovimiento = "SUSPENSION"` y `monto >= 0`
- **THEN** el sistema descuenta `comprometidoBecasActivas -= monto`, suma `comprometidoBecasSuspendidas += monto`, descuenta `cuposOcupados -= 1`, suma `cuposSuspendidos += 1`, mantiene intactos `presupuestoDisponible` y `cuposDisponibles`, persiste el movimiento `SUSPENSION_BECA` asociado a `becaId` y responde `200 OK` con `estado = "REGISTRADO"` y `huellaPayload` no vacío

#### Scenario: Reanudación de beca restituye saldo y cupo desde bolsas suspendidas hacia activas
- **GIVEN** un programa existente con `comprometidoBecasSuspendidas >= monto` y `cuposSuspendidos >= 1`
- **WHEN** se registra `POST /internal/v1/programas/{programaBecaId}/movimientos-presupuesto` con `tipoMovimiento = "REANUDACION"` y `monto >= 0`
- **THEN** el sistema descuenta `comprometidoBecasSuspendidas -= monto`, suma `comprometidoBecasActivas += monto`, descuenta `cuposSuspendidos -= 1`, suma `cuposOcupados += 1`, mantiene intactos `presupuestoDisponible` y `cuposDisponibles`, persiste el movimiento `REANUDACION_BECA` asociado a `becaId` y responde `200 OK` con `estado = "REGISTRADO"` y `huellaPayload` no vacío

#### Scenario: Revocación de beca libera saldo pendiente y un cupo desde la bolsa vigente de la beca
- **GIVEN** un programa donde la beca identificada por `becaId` no registra un cierre terminal previo y se encuentra en bolsa activa (sin suspensión vigente) o en bolsa suspendida (su último movimiento de ciclo de vida fue `SUSPENSION_BECA`) con saldo y cupo suficientes en dicha bolsa
- **WHEN** se registra `POST /internal/v1/programas/{programaBecaId}/movimientos-presupuesto` con `tipoMovimiento = "REVOCACION"` y `monto >= 0`
- **THEN** el sistema descuenta `monto` y `1` cupo exclusivamente de la bolsa correspondiente (activa o suspendida), no altera `presupuestoEjecutado`, restituye ambos al `presupuestoDisponible` y `cuposDisponibles`, persiste el movimiento `REVOCACION_BECA` asociado a `becaId` y responde `200 OK` con `estado = "REGISTRADO"` y `huellaPayload` no vacío

#### Scenario: Rechazo de revocación duplicada cuando la beca ya registró un cierre terminal previo
- **GIVEN** una beca `becaId` que ya registró `REVOCACION_BECA` o `CONCLUSION_BECA` en el programa
- **WHEN** se intenta registrar un nuevo `POST /internal/v1/programas/{programaBecaId}/movimientos-presupuesto` con `tipoMovimiento = "REVOCACION"` y una `Idempotency-Key` distinta de la operación original
- **THEN** el sistema rechaza la operación con `409 Conflict` y código `BECA_YA_LIQUIDADA` sin alterar saldos ni cupos y sin registrar la clave de idempotencia como exitosa

#### Scenario: Rechazo por saldo o cupo insuficiente en bolsa origen
- **GIVEN** un programa cuyo saldo o cupo en la bolsa origen (activa o suspendida) es menor al requerido por el movimiento
- **WHEN** se procesa `POST /internal/v1/programas/{programaBecaId}/movimientos-presupuesto`
- **THEN** el sistema rechaza la operación con `409 Conflict` y código específico (`SALDO_COMPROMETIDO_INSUFICIENTE`, `CUPO_COMPROMETIDO_INSUFICIENTE`, `SALDO_SUSPENDIDO_INSUFICIENTE` o `CUPO_SUSPENDIDO_INSUFICIENTE`), sin modificar saldos ni registrar la clave de idempotencia como exitosa

#### Scenario: Validaciones de solicitud, autorización y existencia del programa
- **GIVEN** una solicitud a `POST /internal/v1/programas/{programaBecaId}/movimientos-presupuesto`
- **WHEN** el usuario carece de `programas:asignar_cupos`, el programa no existe, el `tipoMovimiento` es desconocido, `monto < 0` o `monto == 0` en `DESEMBOLSO_CONFIRMADO`
- **THEN** el sistema responde respectivamente `403 PERMISO_DENEGADO`, `404 PROGRAMA_BECA_NO_ENCONTRADO` o `400 VALIDACION_INVALIDA` sin alterar el estado persistido ni registrar la clave de idempotencia

## ADDED Requirements

### Requirement: Consulta Interna de Reconciliación de Movimiento Presupuestario por Clave
El sistema `MS-PRG` SHALL exponer `GET /internal/v1/programas/{programaBecaId:guid}/movimientos-presupuesto/por-clave/{clave}` bajo `programas:leer` como consulta de solo lectura para reconciliar acuses perdidos. SHALL validar `programaBecaId` y `clave` (`1..200` caracteres, sin control), verificar pertenencia al programa y responder `200 OK` con `{ movimientoId, referenciaId, claveIdempotencia, estado: "REGISTRADO", huellaPayload }` o `404 MOVIMIENTO_PRESUPUESTO_NO_ENCONTRADO`.

#### Scenario: Reconciliación exitosa de un movimiento previamente registrado en el programa
- **GIVEN** un movimiento presupuestario persistido en `MS-PRG` para `programaBecaId` con `Idempotency-Key = K` (incluso si `K` contiene caracteres codificados en URL)
- **WHEN** un cliente autorizado con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/movimientos-presupuesto/por-clave/{clave}`
- **THEN** el sistema responde `200 OK` con `{ movimientoId, referenciaId, claveIdempotencia: K, estado: "REGISTRADO", huellaPayload }` coincidente con el asiento persistido, completando `huellaPayload` desde `programas.idempotencia_operaciones.huella_payload` incluso si un registro histórico no incluía el campo en `respuesta_json`

#### Scenario: Respuesta 404 cuando la clave no existe o pertenece a otro programa
- **GIVEN** una clave de idempotencia inexistente en `programas.idempotencia_operaciones` o registrada para un `programaBecaId` distinto al indicado en la ruta
- **WHEN** un cliente autorizado con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/movimientos-presupuesto/por-clave/{clave}`
- **THEN** el sistema responde `404 Not Found` con `ProblemDetails.Extensions["codigo"] = "MOVIMIENTO_PRESUPUESTO_NO_ENCONTRADO"` sin mutar el estado del programa ni la tabla de idempotencia

#### Scenario: Rechazo 400, 401 y 403 en la consulta de reconciliación por clave
- **GIVEN** una solicitud hacia `GET /internal/v1/programas/{programaBecaId}/movimientos-presupuesto/por-clave/{clave}`
- **WHEN** la solicitud carece de token válido, carece del permiso `programas:leer`, o presenta `programaBecaId` vacío o `clave` vacía, mayor a `200` caracteres o con caracteres de control
- **THEN** el sistema responde respectivamente `401 Unauthorized`, `403 PERMISO_DENEGADO` o `400 Bad Request` (`IDEMPOTENCY_KEY_REQUERIDA` o `SOLICITUD_INVALIDA`)

### Requirement: Verificación Transaccional de Idempotencia y Recuperación de ACK Perdido en Movimientos
El sistema `MS-PRG` SHALL garantizar en PostgreSQL que `POST /internal/v1/programas/{programaBecaId}/movimientos-presupuesto` y `GET /internal/v1/programas/{programaBecaId}/movimientos-presupuesto/por-clave/{clave}` operen sobre `programas.idempotencia_operaciones` sin duplicar asientos, sin contaminar idempotencia tras fallos financieros y convergiendo ante colisiones concurrentes sobre el índice único.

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
