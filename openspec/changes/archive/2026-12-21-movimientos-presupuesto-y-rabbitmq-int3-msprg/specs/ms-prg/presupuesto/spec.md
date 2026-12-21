# Delta Specification: ms-prg/presupuesto

## MODIFIED Requirements

### Requirement: [HU-12.1] Consulta de Balance Presupuestario en Tiempo Real y Auditoría de Movimientos
El sistema MS-PRG SHALL registrar movimientos inmutables (`MovimientoPresupuestario`, incluidos `SuspensionBeca`, `ReanudacionBeca`, `RevocacionBeca` y `ExpiracionReserva`), exponer `GET /api/v1/programas/{id}/movimientos` paginado y exponer `GET /api/v1/programas/{id}/balance` conservando los 14 campos existentes más `comprometidoBecasActivas`, `comprometidoBecasSuspendidas` y `cuposSuspendidos` descontados de las fórmulas de disponibilidad.

#### Scenario: [HU-12.1] Consulta exitosa del balance financiero y de cupos en tiempo real
- **GIVEN** un programa con `100000.00 USD` asignados, `15000.00 USD` en reservas pendientes, `10000.00 USD` comprometidos en becas activas, `5000.00 USD` comprometidos en becas suspendidas, `35000.00 USD` ejecutados, `cupoTotal = 20`, `cuposReservados = 3`, `cuposOcupados = 5` y `cuposSuspendidos = 2`
- **WHEN** se consulta el balance del programa (`GET /api/v1/programas/{id}/balance`)
- **THEN** el sistema responde `200 OK` conservando los 14 campos previos más los campos aditivos: `presupuestoTotalAsignado = 100000.00`, `presupuestoReservado = 15000.00`, `comprometidoBecasActivas = 10000.00`, `comprometidoBecasSuspendidas = 5000.00`, `presupuestoEjecutado = 35000.00`, `presupuestoDisponible = 35000.00`, `cupoTotal = 20`, `cuposReservados = 3`, `cuposOcupados = 5`, `cuposSuspendidos = 2` y `cuposDisponibles = 10`

#### Scenario: [HU-12.1] Registro automático de movimiento inmutable al asignar o reajustar fondos de donante
- **GIVEN** un programa de becas en estado `BORRADOR` o `CONFIGURADO` y un donante activo con saldo suficiente
- **WHEN** se asigna o reajusta un fondo de donante en el programa de becas
- **THEN** el sistema persiste una entidad inmutable `MovimientoPresupuestario` con identificador UUIDv7, `tipoMovimiento` en `AsignacionDonante` o `ReajusteDonante`, el `monto` de la variación en `USD`, la referencia de la asignación y la fecha UTC del movimiento

#### Scenario: [HU-12.1] Consulta paginada y filtrada del historial de movimientos presupuestarios
- **GIVEN** un programa con múltiples movimientos registrados en distintos períodos y de distintos tipos
- **WHEN** se consulta `GET /api/v1/programas/{id}/movimientos` filtrando opcionalmente por `tipoMovimiento`, `periodoAcademicoId` o `referenciaExternaId` con parámetros de paginación (`pagina`, `tamanoPagina`)
- **THEN** el sistema responde `200 OK` con la lista ordenada cronológicamente en forma descendente de registros `MovimientoPresupuestario` (`programaBecaId`, `tipoMovimiento`, `monto`, `moneda`, `referenciaExternaId`, `periodoAcademicoId`, `descripcion`, `fechaMovimiento`) y el total de elementos

### Requirement: Idempotencia Real por Idempotency-Key en Operaciones POST de Reservas
El sistema `MS-PRG` SHALL persistir en `programas.idempotencia_operaciones` la huella SHA-256 y la respuesta por `(clave_idempotencia, operacion)` para las operaciones `POST` internas de reservas y de `movimientos-presupuesto`, admitiendo claves `Idempotency-Key` de hasta `200` caracteres sin caracteres de control. Todo reintento idéntico SHALL devolver `200 OK` sin duplicar movimientos; un cambio de payload SHALL rechazarse con `409 IDEMPOTENCY_KEY_CONFLICTO`.

#### Scenario: Reintento idempotente exitoso tras reserva o transición previa
- **GIVEN** una operación `POST` de reserva (`reservar`, `confirmar`, `activar` o `liberar`) previamente completada y persistida con `Idempotency-Key = K`
- **WHEN** el cliente reintenta la misma operación con el mismo `Idempotency-Key = K` y el mismo payload (aun si en el ínterin la reserva ya avanzó a otro estado por una operación posterior)
- **THEN** el sistema responde `200 OK` devolviendo exactamente el DTO originalmente persistido para esa clave, sin ejecutar cambios en `ProgramaBeca` ni agregar filas duplicadas en `movimientos_presupuestarios`

#### Scenario: Reintento idempotente exitoso tras movimiento presupuestario previo
- **GIVEN** una operación `POST` interna hacia `/internal/v1/programas/{programaBecaId}/movimientos-presupuesto` previamente completada con `Idempotency-Key = K`
- **WHEN** el cliente reintenta la misma operación con `Idempotency-Key = K` y el mismo payload
- **THEN** el sistema responde `200 OK` devolviendo exactamente el acuse originalmente persistido, sin modificar saldos ni duplicar filas en `movimientos_presupuestarios`

#### Scenario: Rechazo 409 IDEMPOTENCY_KEY_CONFLICTO por reutilización con payload diferente
- **GIVEN** una `Idempotency-Key = K` ya registrada para una operación específica con una huella de payload determinada
- **WHEN** se envía una nueva petición con la misma `Idempotency-Key = K` para esa operación pero con un programa, reserva, beca, referencia, tipo de movimiento, período o monto distinto
- **THEN** el sistema rechaza la petición con `409 Conflict` y `codigo = "IDEMPOTENCY_KEY_CONFLICTO"` sin alterar el estado existente

#### Scenario: Rechazo 400 IDEMPOTENCY_KEY_REQUERIDA por clave inválida o con caracteres de control
- **GIVEN** una petición `POST` interna hacia reservas o `movimientos-presupuesto` sin `Idempotency-Key`, con valor vacío, longitud mayor a `200` caracteres o caracteres de control
- **WHEN** el sistema valida el encabezado de idempotencia
- **THEN** rechaza la petición con `400 Bad Request` y `codigo = "IDEMPOTENCY_KEY_REQUERIDA"` sin ejecutar mutaciones

## ADDED Requirements

### Requirement: Registro Atómico e Idempotente de Movimientos Presupuestarios Internos
El sistema `MS-PRG` SHALL exponer `POST /internal/v1/programas/{programaBecaId:guid}/movimientos-presupuesto` bajo `programas:asignar_cupos` con `Idempotency-Key` obligatorio para `DESEMBOLSO_CONFIRMADO`, `SUSPENSION`, `REANUDACION` y `REVOCACION`. Toda operación exitosa SHALL responder `200 OK` con `{ movimientoId, referenciaId, claveIdempotencia, estado: "REGISTRADO" }`, registrar el asiento inmutable con `becaId` y actualizar bolsas y cupos sin doble descuento (`RN-PRG-03`).

#### Scenario: Desembolso confirmado traslada saldo de comprometido activo a ejecutado sin alterar disponible
- **GIVEN** un programa existente con `comprometidoBecasActivas >= monto` y una solicitud válida con `tipoMovimiento = "DESEMBOLSO_CONFIRMADO"` y `monto > 0`
- **WHEN** un cliente con permiso `programas:asignar_cupos` envía `POST /internal/v1/programas/{programaBecaId}/movimientos-presupuesto` con `Idempotency-Key`
- **THEN** el sistema descuenta `comprometidoBecasActivas -= monto`, suma `presupuestoEjecutado += monto`, mantiene intactos `presupuestoDisponible` y todos los cupos, persiste el movimiento `DESEMBOLSO_CONFIRMADO` (`ConfirmacionDesembolso`) y responde `200 OK` con `{ movimientoId, referenciaId, claveIdempotencia, estado: "REGISTRADO" }`

#### Scenario: Suspensión de beca traslada saldo pendiente y cupo a bolsas suspendidas sin liberar disponible
- **GIVEN** un programa existente con `comprometidoBecasActivas >= monto` y `cuposOcupados >= 1`
- **WHEN** se registra `POST /internal/v1/programas/{programaBecaId}/movimientos-presupuesto` con `tipoMovimiento = "SUSPENSION"` y `monto >= 0`
- **THEN** el sistema descuenta `comprometidoBecasActivas -= monto`, suma `comprometidoBecasSuspendidas += monto`, descuenta `cuposOcupados -= 1`, suma `cuposSuspendidos += 1`, mantiene intacto `presupuestoDisponible` y `cuposDisponibles`, persiste el movimiento `SUSPENSION_BECA` asociado a `becaId` y responde `200 OK` con `estado = "REGISTRADO"`

#### Scenario: Reanudación de beca restituye saldo y cupo desde bolsas suspendidas hacia activas
- **GIVEN** un programa existente con `comprometidoBecasSuspendidas >= monto` y `cuposSuspendidos >= 1`
- **WHEN** se registra `POST /internal/v1/programas/{programaBecaId}/movimientos-presupuesto` con `tipoMovimiento = "REANUDACION"` y `monto >= 0`
- **THEN** el sistema descuenta `comprometidoBecasSuspendidas -= monto`, suma `comprometidoBecasActivas += monto`, descuenta `cuposSuspendidos -= 1`, suma `cuposOcupados += 1`, mantiene intactos `presupuestoDisponible` y `cuposDisponibles`, persiste el movimiento `REANUDACION_BECA` asociado a `becaId` y responde `200 OK` con `estado = "REGISTRADO"`

#### Scenario: Revocación de beca libera saldo pendiente y un cupo desde la bolsa vigente de la beca
- **GIVEN** un programa donde la beca identificada por `becaId` se encuentra en bolsa activa (sin suspensión vigente) o en bolsa suspendida (su último movimiento de ciclo de vida fue `SUSPENSION_BECA`) con saldo y cupo suficientes en dicha bolsa
- **WHEN** se registra `POST /internal/v1/programas/{programaBecaId}/movimientos-presupuesto` con `tipoMovimiento = "REVOCACION"` y `monto >= 0`
- **THEN** el sistema descuenta `monto` y `1` cupo exclusivamente de la bolsa correspondiente (activa o suspendida), no altera `presupuestoEjecutado`, restituye ambos al `presupuestoDisponible` y `cuposDisponibles`, persiste el movimiento `REVOCACION_BECA` asociado a `becaId` y responde `200 OK` con `estado = "REGISTRADO"`

#### Scenario: Rechazo por saldo o cupo insuficiente en bolsa origen
- **GIVEN** un programa cuyo saldo o cupo en la bolsa origen (activa o suspendida) es menor al requerido por el movimiento
- **WHEN** se procesa `POST /internal/v1/programas/{programaBecaId}/movimientos-presupuesto`
- **THEN** el sistema rechaza la operación con `409 Conflict` y código específico (`SALDO_COMPROMETIDO_INSUFICIENTE`, `CUPO_COMPROMETIDO_INSUFICIENTE`, `SALDO_SUSPENDIDO_INSUFICIENTE` o `CUPO_SUSPENDIDO_INSUFICIENTE`), sin modificar saldos ni registrar la clave de idempotencia como exitosa

#### Scenario: Validaciones de solicitud, autorización y existencia del programa
- **GIVEN** una solicitud a `POST /internal/v1/programas/{programaBecaId}/movimientos-presupuesto`
- **WHEN** el usuario carece de `programas:asignar_cupos`, el programa no existe, el `tipoMovimiento` es desconocido, `monto < 0` o `monto == 0` en `DESEMBOLSO_CONFIRMADO`
- **THEN** el sistema responde respectivamente `403 PERMISO_DENEGADO`, `404 PROGRAMA_BECA_NO_ENCONTRADO` o `400 VALIDACION_INVALIDA` sin alterar el estado persistido ni registrar la clave de idempotencia

### Requirement: Expiración Automática e Idempotente de Reservas Pendientes Vencidas
El sistema `MS-PRG` SHALL liberar periódicamente solo las reservas en estado `Reservada` (`PENDIENTE`) con `ExpiraEn <= ahoraUtc`, restituyendo `presupuestoReservado` y `cuposReservados`, registrando `EXPIRACION_RESERVA` y encolando `ReservaPresupuestoLiberada` en el Outbox. Las reservas `Confirmada`, `Activada` o `Liberada` MUST NOT expirarse, y el proceso SHALL ser idempotente ante ejecuciones o transiciones HTTP concurrentes.

#### Scenario: Expiración exitosa de reserva pendiente vencida
- **GIVEN** una reserva en estado `Reservada` (`PENDIENTE`) con `ExpiraEn <= ahoraUtc` y una reserva en estado `Reservada` con `ExpiraEn > ahoraUtc`
- **WHEN** se ejecuta el proceso recurrente de expiración
- **THEN** la reserva vencida pasa a `Liberada` con motivo de expiración por TTL, descuenta su `monto` y `cupos` de `presupuestoReservado` y `cuposReservados`, registra un `MovimientoPresupuestario` de tipo `EXPIRACION_RESERVA`, encola `ReservaPresupuestoLiberada` en el Outbox y la reserva vigente permanece sin cambios

#### Scenario: Exclusión de reservas confirmadas y activadas
- **GIVEN** una reserva en estado `Confirmada` y otra en estado `Activada`, ambas con `ExpiraEn <= ahoraUtc`
- **WHEN** se ejecuta el proceso recurrente de expiración
- **THEN** ninguna de las dos reservas es modificada ni se generan movimientos de expiración

#### Scenario: Seguridad e idempotencia ante ejecuciones concurrentes o confirmación simultánea
- **GIVEN** una reserva pendiente vencida procesada simultáneamente por dos ejecuciones del trabajo de expiración o por una llamada concurrente a `/confirmar` o `/liberar`
- **WHEN** ambas operaciones intentan transicionar la reserva
- **THEN** únicamente una transición tiene éxito, la otra omite o rechaza sin duplicar `MovimientoPresupuestario` y sin descontar dos veces `presupuestoReservado` ni `cuposReservados`
