## ADDED Requirements

### Requirement: Reserva Atómica Interna de Cupo y Presupuesto bajo Concurrencia C2
El sistema `MS-PRG` SHALL exponer `POST /internal/v1/programas/{programaBecaId:guid}/reservas` protegido por `programas:asignar_cupos` con `Idempotency-Key` obligatorio y DTO 1:1 con `ProgramasClient.cs`, ejecutando la reserva atómica `C2` vía `ExecuteUpdateAsync` y devolviendo `201 Created` (`estado: "PENDIENTE"`, `expiraEn` futuro), o `409 SIN_CUPO_O_PRESUPUESTO` ante insuficiencia (`RN-PRG-03`).

#### Scenario: Reserva atómica interna exitosa para oferta o renovación
- **GIVEN** un `ProgramaBeca` en estado `ACTIVO` o `CONFIGURADO` con `CuposDisponibles >= cupos` y `PresupuestoDisponible >= monto`
- **WHEN** un cliente autorizado con permiso `programas:asignar_cupos` envía `POST /internal/v1/programas/{programaBecaId}/reservas` con encabezado `Idempotency-Key` válido y payload `{ referenciaTipo: "OFERTA_BECA" | "RENOVACION", referenciaId, periodoAcademicoId, monto > 0, cupos }`
- **THEN** el sistema ejecuta `ExecuteUpdateAsync` condicional sobre `programas_beca` (`presupuesto_reservado += monto`, `cupos_reservados += cupos`, `version += 1`), persiste `ReservaPresupuestaria` en estado `Reservada` con `TipoReserva`, `Cupos` y `ExpiraEn = fechaReserva + 5 minutos`, registra `MovimientoPresupuestario` de tipo `ReservaCupo`, guarda el registro de idempotencia en la misma transacción y responde `201 Created` con `estado = "PENDIENTE"` y `expiraEn` futuro.

#### Scenario: Rechazo 409 SIN_CUPO_O_PRESUPUESTO bajo insuficiencia o contención concurrente C2
- **GIVEN** un `ProgramaBeca` en estado `ACTIVO` o `CONFIGURADO` sin cupos suficientes (`CuposDisponibles < cupos`) o sin saldo disponible (`PresupuestoDisponible < monto`), o múltiples solicitudes concurrentes compitiendo por el último cupo o saldo (`C2`)
- **WHEN** se procesa `POST /internal/v1/programas/{programaBecaId}/reservas` y `ExecuteUpdateAsync` afecta `0` filas por insuficiencia de cupo o presupuesto
- **THEN** toda solicitud perdedora es rechazada con `409 Conflict` y `ProblemDetails.Extensions["codigo"] = "SIN_CUPO_O_PRESUPUESTO"`, sin alterar saldos, sin crear reserva ni movimiento y sin registrar la clave de idempotencia como exitosa.

#### Scenario: Rechazo por encabezado Idempotency-Key ausente o inválido en POST internos
- **GIVEN** una solicitud `POST` hacia `/internal/v1/programas/{programaBecaId}/reservas` o sus subrutas de transición (`/confirmar`, `/activar`, `/liberar`) sin el encabezado `Idempotency-Key`, con valor vacío o superior a 128 caracteres
- **WHEN** el sistema valida la solicitud
- **THEN** responde `400 Bad Request` con `codigo = "IDEMPOTENCY_KEY_REQUERIDA"` sin ejecutar mutaciones.

### Requirement: Transición Interna de Confirmación, Activación sin Doble Descuento y Liberación de Reservas
El sistema `MS-PRG` SHALL exponer `POST /internal/v1/programas/{programaBecaId:guid}/reservas/{reservaId:guid}/{confirmar|activar|liberar}` bajo `programas:asignar_cupos` con `Idempotency-Key` obligatorio y sin requerir cuerpo JSON, garantizando cero doble descuento (`RN-PRG-03`) en la transición `CONFIRMADA -> ACTIVADA`.

#### Scenario: Confirmación interna de reserva pendiente
- **GIVEN** una `ReservaPresupuestaria` existente perteneciente a `programaBecaId` en estado `Reservada` (`PENDIENTE`)
- **WHEN** se envía `POST /internal/v1/programas/{programaBecaId}/reservas/{reservaId}/confirmar` con `Idempotency-Key`
- **THEN** el sistema transiciona la reserva a `Confirmada`, mantiene `monto` dentro de `PresupuestoReservado` y `cupos` dentro de `CuposReservados` (ofertas pendientes por aceptar), registra `MovimientoPresupuestario` de tipo `ConfirmacionReserva` y responde `200 OK` con `{ reservaId, estado: "CONFIRMADA", monto, cupos, expiraEn }`.

#### Scenario: Activación interna de reserva confirmada sin doble descuento sobre disponible
- **GIVEN** una `ReservaPresupuestaria` perteneciente a `programaBecaId` en estado `Confirmada` (`CONFIRMADA`) con `monto` y `cupos` reflejados en `PresupuestoReservado` y `CuposReservados`
- **WHEN** se envía `POST /internal/v1/programas/{programaBecaId}/reservas/{reservaId}/activar` con `Idempotency-Key`
- **THEN** el sistema transiciona la reserva a `Activada`, descuenta `PresupuestoReservado -= monto` y suma `ComprometidoBecasActivas += monto`, descuenta `CuposReservados -= cupos` y suma `CuposOcupados += cupos` manteniendo exactamente iguales `PresupuestoDisponible` y `CuposDisponibles` (sin doble descuento), registra `MovimientoPresupuestario` de tipo `ActivacionBeca` y responde `200 OK` con `{ reservaId, estado: "ACTIVADA", monto, cupos, expiraEn }`.

#### Scenario: Liberación interna de reserva pendiente o confirmada restituyendo disponibilidad
- **GIVEN** una `ReservaPresupuestaria` perteneciente a `programaBecaId` en estado `Reservada` (`PENDIENTE`) o `Confirmada` (`CONFIRMADA`)
- **WHEN** se envía `POST /internal/v1/programas/{programaBecaId}/reservas/{reservaId}/liberar` con `Idempotency-Key`
- **THEN** el sistema transiciona la reserva a `Liberada`, descuenta `PresupuestoReservado -= monto` y `CuposReservados -= cupos` restituyendo ambos al disponible del programa, registra `MovimientoPresupuestario` de tipo `LiberacionReserva` y responde `200 OK` con `{ reservaId, estado: "LIBERADA", monto, cupos, expiraEn }`.

#### Scenario: Rechazo de transición inválida de estado en reserva interna
- **GIVEN** una `ReservaPresupuestaria` cuya transición solicitada no es válida (por ejemplo, intentar `activar` desde `Reservada` o `Liberada`, intentar `confirmar` desde `Activada` o `Liberada`, o intentar `liberar` desde `Activada`) con una `Idempotency-Key` distinta de la operación original
- **WHEN** se procesa el comando de transición
- **THEN** el sistema rechaza la operación con `409 Conflict` y `codigo = "TRANSICION_ESTADO_RESERVA_INVALIDA"` sin modificar saldos ni cupos.

### Requirement: Idempotencia Real por Idempotency-Key en Operaciones POST de Reservas
El sistema `MS-PRG` SHALL persistir en `programas.idempotencia_operaciones` la huella SHA-256 y la respuesta por `(clave_idempotencia, operacion)` para que todo reintento con la misma `Idempotency-Key` y payload devuelva `200 OK` con el mismo resultado sin duplicar movimientos ni alterar saldos, rechazando con `409 IDEMPOTENCY_KEY_CONFLICTO` cualquier cambio de payload.

#### Scenario: Reintento idempotente exitoso tras reserva o transición previa
- **GIVEN** una operación `POST` de reserva (`reservar`, `confirmar`, `activar` o `liberar`) previamente completada y persistida con `Idempotency-Key = K`
- **WHEN** el cliente reintenta la misma operación con el mismo `Idempotency-Key = K` y el mismo payload (aun si en el interín la reserva ya avanzó a otro estado por una operación posterior)
- **THEN** el sistema responde `200 OK` devolviendo exactamente el DTO originalmente persistido para esa clave, sin ejecutar cambios en `ProgramaBeca` ni agregar filas duplicadas en `movimientos_presupuestarios`.

#### Scenario: Rechazo 409 IDEMPOTENCY_KEY_CONFLICTO por reutilización con payload diferente
- **GIVEN** una `Idempotency-Key = K` ya registrada para una operación específica con una huella de payload determinada
- **WHEN** se envía una nueva petición con la misma `Idempotency-Key = K` para esa operación pero con un programa, reserva, monto, referencia o parámetro distinto
- **THEN** el sistema rechaza la petición con `409 Conflict` y `codigo = "IDEMPOTENCY_KEY_CONFLICTO"` sin alterar el estado existente.
