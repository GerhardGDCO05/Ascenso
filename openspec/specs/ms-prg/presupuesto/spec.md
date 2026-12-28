# ms-prg/presupuesto Specification

## Purpose

Especificar el contrato de comportamiento del módulo de Control de Balance Presupuestario, Reservas Atómicas y Cierre de Períodos (`RF-12`) en el microservicio `MS-PRG` (`Ascenso.Programas`), abarcando la consulta en tiempo real del balance financiero y de cupos junto con la bitácora inmutable de movimientos presupuestarios (`MovimientoPresupuestario`, `[HU-12.1]`), la reserva atómica e idempotente de cupo y saldo presupuestario bajo concurrencia crítica `C2` (`ReservaPresupuestaria`, `[HU-12.2]`, `RN-PRG-03`), y la confirmación, liberación de reservas y cierre contable de período (`[HU-12.2]`).

## Requirements

### Requirement: [HU-12.1] Consulta de Balance Presupuestario en Tiempo Real y Auditoría de Movimientos
El sistema `MS-PRG` SHALL registrar movimientos inmutables (`MovimientoPresupuestario`), exponer `GET /api/v1/programas/{id}/movimientos` paginado y exponer `GET /api/v1/programas/{id}/balance` con los 17 campos previos más los campos aditivos `comprometidoOfertasPendientes` y `reservasRenovacionEnCurso`, conservando `presupuestoReservado = comprometidoOfertasPendientes + reservasRenovacionEnCurso` y descontando todas las bolsas en `presupuestoDisponible` (`RN-PRG-03`).

#### Scenario: [HU-12.1] Consulta exitosa del balance financiero y de cupos en tiempo real
- **GIVEN** un programa con `100000.00 USD` asignados, `12000.00 USD` en reservas de ofertas pendientes, `3000.00 USD` en reservas de renovación en curso, `10000.00 USD` comprometidos en becas activas, `5000.00 USD` comprometidos en becas suspendidas, `35000.00 USD` ejecutados, `cupoTotal = 20`, `cuposReservados = 3`, `cuposOcupados = 5` y `cuposSuspendidos = 2`
- **WHEN** se consulta el balance del programa (`GET /api/v1/programas/{id}/balance`)
- **THEN** el sistema responde `200 OK` conservando todos los campos previos más los aditivos: `presupuestoTotalAsignado = 100000.00`, `comprometidoOfertasPendientes = 12000.00`, `reservasRenovacionEnCurso = 3000.00`, `presupuestoReservado = 15000.00`, `comprometidoBecasActivas = 10000.00`, `comprometidoBecasSuspendidas = 5000.00`, `presupuestoEjecutado = 35000.00`, `presupuestoDisponible = 35000.00`, `cupoTotal = 20`, `cuposReservados = 3`, `cuposOcupados = 5`, `cuposSuspendidos = 2` y `cuposDisponibles = 10`

#### Scenario: [HU-12.1] Registro automático de movimiento inmutable al asignar o reajustar fondos de donante
- **GIVEN** un programa de becas en estado `BORRADOR` o `CONFIGURADO` y un donante activo con saldo suficiente
- **WHEN** se asigna o reajusta un fondo de donante en el programa de becas
- **THEN** el sistema persiste una entidad inmutable `MovimientoPresupuestario` con identificador UUIDv7, `tipoMovimiento` en `AsignacionDonante` o `ReajusteDonante`, el `monto` de la variación en `USD`, la referencia de la asignación y la fecha UTC del movimiento

#### Scenario: [HU-12.1] Consulta paginada y filtrada del historial de movimientos presupuestarios
- **GIVEN** un programa con múltiples movimientos registrados en distintos períodos y de distintos tipos
- **WHEN** se consulta `GET /api/v1/programas/{id}/movimientos` filtrando opcionalmente por `tipoMovimiento`, `periodoAcademicoId` o `referenciaExternaId` con parámetros de paginación (`pagina`, `tamanoPagina`)
- **THEN** el sistema responde `200 OK` con la lista ordenada cronológicamente en forma descendente de registros `MovimientoPresupuestario` (`programaBecaId`, `tipoMovimiento`, `monto`, `moneda`, `referenciaExternaId`, `periodoAcademicoId`, `descripcion`, `fechaMovimiento`) y el total de elementos

### Requirement: [HU-12.2] Reserva Atómica de Cupo y Saldo Presupuestario bajo Concurrencia Crítica C2 (RN-PRG-03)
El sistema MS-PRG SHALL ejecutar reservas de cupo y saldo presupuestario (`POST /api/v1/programas/{id}/reservas`) de manera atómica e idempotente por `referenciaExternaId`, incrementando `presupuestoReservado` y `cuposReservados` únicamente si el programa está en estado operativo y dispone de al menos un cupo y saldo disponible suficiente para cubrir el monto solicitado.

#### Scenario: [HU-12.2] Reserva atómica exitosa de cupo y presupuesto con emisión de evento
- **WHEN** se solicita `POST /api/v1/programas/{id}/reservas` con `referenciaExternaId`, `periodoAcademicoId`, `monto > 0` y `descripcion` sobre un programa con al menos `1` cupo disponible y `presupuestoDisponible >= monto`
- **THEN** el sistema incrementa atómicamente `presupuestoReservado += monto` y `cuposReservados += 1`, crea la entidad `ReservaPresupuestaria` en estado `Reservada`, registra un `MovimientoPresupuestario` de tipo `ReservaCupo`, emite el evento de dominio `PresupuestoProgramaReservadoDominioEvent` y responde `201 Created` con el estado actualizado del balance y de la reserva

#### Scenario: [HU-12.2] Idempotencia al reintentar una reserva con la misma referenciaExternaId
- **WHEN** se recibe una solicitud repetida `POST /api/v1/programas/{id}/reservas` con el mismo `referenciaExternaId` y el mismo `monto` para una reserva ya existente en el programa
- **THEN** el sistema no vuelve a descontar cupo ni saldo presupuestario ni duplica el `MovimientoPresupuestario`, respondiendo `200 OK` con los datos de la reserva previamente registrada

#### Scenario: [HU-12.2] Rechazo por concurrencia C2 o falta de cupo/presupuesto disponible (RN-PRG-03)
- **WHEN** una o varias solicitudes concurrentes intentan reservar cupo y presupuesto en `POST /api/v1/programas/{id}/reservas` cuando `cuposDisponibles == 0` o `presupuestoDisponible < monto` (por ejemplo, dos solicitudes simultáneas por el último cupo disponible)
- **THEN** únicamente la solicitud que gana la actualización condicional atómica tiene éxito y toda solicitud que exceda el cupo o saldo disponible es rechazada con `409 Conflict` y código `SIN_DISPONIBILIDAD_PRESUPUESTARIA`, garantizando cero sobreasignación

### Requirement: [HU-12.2] Confirmación y Liberación de Reservas Presupuestarias y Cierre de Período
El sistema MS-PRG SHALL permitir confirmar una reserva activa (`POST /api/v1/programas/{id}/reservas/{referenciaExternaId}/confirmar`) convirtiéndola en presupuesto ejecutado y cupo ocupado, liberar una reserva activa (`POST /api/v1/programas/{id}/reservas/{referenciaExternaId}/liberar`) restituyendo el saldo y cupo a disponible, y ejecutar el cierre contable de período (`POST /api/v1/programas/{id}/cerrar-periodo`) consolidando los saldos remanentes no ejecutados.

#### Scenario: [HU-12.2] Confirmación exitosa de reserva convirtiendo saldo reservado en ejecutado y cupo en ocupado
- **WHEN** se solicita `POST /api/v1/programas/{id}/reservas/{referenciaExternaId}/confirmar` sobre una reserva en estado `Reservada`
- **THEN** el sistema transiciona la reserva a `Confirmada`, descuenta `presupuestoReservado -= monto` e incrementa `presupuestoEjecutado += monto`, descuenta `cuposReservados -= 1` e incrementa `cuposOcupados += 1`, registra un `MovimientoPresupuestario` de tipo `ConfirmacionDesembolso`, emite `PresupuestoProgramaConfirmadoDominioEvent` y responde `200 OK`

#### Scenario: [HU-12.2] Liberación exitosa de reserva restituyendo cupo y presupuesto disponible
- **WHEN** se solicita `POST /api/v1/programas/{id}/reservas/{referenciaExternaId}/liberar` sobre una reserva en estado `Reservada` indicando el motivo de liberación
- **THEN** el sistema transiciona la reserva a `Liberada`, descuenta `presupuestoReservado -= monto` y `cuposReservados -= 1` devolviendo el monto y el cupo al disponible del programa, registra un `MovimientoPresupuestario` de tipo `LiberacionReserva`, emite `ReservaPresupuestoLiberadaDominioEvent` y responde `200 OK`

#### Scenario: [HU-12.2] Rechazo al intentar confirmar o liberar una reserva ya procesada o inexistente
- **WHEN** se intenta confirmar una reserva que ya está en estado `Liberada` (o liberar una reserva que ya está en estado `Confirmada`)
- **THEN** el sistema rechaza la operación con `409 Conflict` y código `TRANSICION_ESTADO_RESERVA_INVALIDA` sin alterar los saldos ni los cupos del programa

#### Scenario: [HU-12.2] Cierre contable de período consolidando saldos no ejecutados
- **WHEN** se solicita `POST /api/v1/programas/{id}/cerrar-periodo` para un `periodoAcademicoId` sin reservas pendientes en estado `Reservada` (con opción de cerrar definitivamente el programa si concluye su vigencia)
- **THEN** el sistema consolida el saldo disponible no ejecutado del período registrando un `MovimientoPresupuestario` de tipo `CierrePeriodo`, actualiza el estado del programa a `Cerrado` cuando se solicita el cierre definitivo del programa, emite `PeriodoProgramaCerradoDominioEvent` y responde `200 OK`

#### Scenario: [HU-12.2] Rechazo de cierre de período cuando existen reservas pendientes sin resolver
- **WHEN** se solicita `POST /api/v1/programas/{id}/cerrar-periodo` y aún existen reservas en estado `Reservada` para el período indicado
- **THEN** el sistema rechaza la operación con `409 Conflict` y código `RESERVAS_PENDIENTES_EN_PERIODO` exigiendo confirmar o liberar las reservas antes del cierre contable

### Requirement: Reserva Atómica Interna de Cupo y Presupuesto bajo Concurrencia C2
El sistema `MS-PRG` SHALL exponer `POST /internal/v1/programas/{programaBecaId:guid}/reservas` protegido por `programas:asignar_cupos` con `Idempotency-Key` obligatorio, ejecutando la reserva atómica `C2` con `RN-PRG-03`, acumulando `OFERTA_BECA` en `comprometidoOfertasPendientes` (`presupuesto_reservado`) y `RENOVACION` en `reservasRenovacionEnCurso` (`reservas_renovacion_en_curso`), y respondiendo `201 Created` o `409 SIN_CUPO_O_PRESUPUESTO`.

#### Scenario: Reserva atómica interna exitosa para oferta o renovación
- **GIVEN** un `ProgramaBeca` en estado `ACTIVO` o `CONFIGURADO` con `CuposDisponibles >= cupos` y `PresupuestoDisponible >= monto`
- **WHEN** un cliente autorizado con permiso `programas:asignar_cupos` envía `POST /internal/v1/programas/{programaBecaId}/reservas` con `Idempotency-Key` válido y payload `{ referenciaTipo: "OFERTA_BECA" | "RENOVACION", referenciaId, periodoAcademicoId, monto > 0, cupos }`
- **THEN** el sistema incrementa atómicamente `presupuesto_reservado += monto` (para `OFERTA_BECA`) o `reservas_renovacion_en_curso += monto` (para `RENOVACION`), junto con `cupos_reservados += cupos` y `version += 1`, persiste la `ReservaPresupuestaria` con su `TipoReserva` y responde `201 Created` con `estado = "PENDIENTE"` y `expiraEn` futuro

#### Scenario: Separación estricta entre ofertas pendientes y renovaciones en curso al reservar
- **GIVEN** un `ProgramaBeca` con `presupuesto_reservado = 0.00` y `reservas_renovacion_en_curso = 0.00`
- **WHEN** se registra una reserva `OFERTA_BECA` por `1500.00` (`cupos = 1`) y una reserva `RENOVACION` por `1200.00` (`cupos = 0`)
- **THEN** `comprometidoOfertasPendientes` queda en `1500.00`, `reservasRenovacionEnCurso` en `1200.00` y `presupuestoReservado` agregado en `2700.00` sin mezclar ambas bolsas

#### Scenario: Rechazo 409 SIN_CUPO_O_PRESUPUESTO bajo insuficiencia o contención concurrente C2
- **GIVEN** un `ProgramaBeca` en estado `ACTIVO` o `CONFIGURADO` sin cupos suficientes o sin `PresupuestoDisponible >= monto` (considerando `presupuesto_reservado + reservas_renovacion_en_curso + comprometido_becas_activas + comprometido_becas_suspendidas + presupuesto_ejecutado`)
- **WHEN** se procesa `POST /internal/v1/programas/{programaBecaId}/reservas` y la actualización condicional afecta `0` filas
- **THEN** toda solicitud perdedora es rechazada con `409 Conflict` y `ProblemDetails.Extensions["codigo"] = "SIN_CUPO_O_PRESUPUESTO"`, sin alterar saldos, sin crear reserva ni movimiento y sin registrar la clave de idempotencia como exitosa

#### Scenario: Rechazo por encabezado Idempotency-Key ausente o inválido en POST internos
- **GIVEN** una solicitud `POST` hacia `/internal/v1/programas/{programaBecaId}/reservas` o sus subrutas de transición (`/confirmar`, `/activar`, `/liberar`) sin el encabezado `Idempotency-Key`, con valor vacío o superior a `200` caracteres
- **WHEN** el sistema valida la solicitud
- **THEN** responde `400 Bad Request` con `codigo = "IDEMPOTENCY_KEY_REQUERIDA"` sin ejecutar mutaciones

### Requirement: Transición Interna de Confirmación, Activación sin Doble Descuento y Liberación de Reservas
El sistema `MS-PRG` SHALL exponer `POST /internal/v1/programas/{programaBecaId:guid}/reservas/{reservaId:guid}/{confirmar|activar|liberar}` bajo `programas:asignar_cupos` con `Idempotency-Key` obligatorio, rechazando con `409 RESERVA_EXPIRADA` la confirmación vencida y descontando al activar o liberar desde la bolsa correspondiente al `TipoReserva` (`presupuesto_reservado` para `OfertaBeca`, `reservas_renovacion_en_curso` para `Renovacion`) sin doble descuento (`RN-PRG-03`).

#### Scenario: Confirmación interna de reserva pendiente
- **GIVEN** una `ReservaPresupuestaria` perteneciente a `programaBecaId` en estado `Reservada` (`PENDIENTE`) con `ExpiraEn > ahoraUtc`
- **WHEN** se envía `POST /internal/v1/programas/{programaBecaId}/reservas/{reservaId}/confirmar` con `Idempotency-Key`
- **THEN** el sistema transiciona la reserva a `Confirmada`, mantiene `monto` dentro de su bolsa de origen (`presupuesto_reservado` o `reservas_renovacion_en_curso`) y `cupos` dentro de `CuposReservados`, registra `MovimientoPresupuestario` de tipo `ConfirmacionReserva` y responde `200 OK` con `{ reservaId, estado: "CONFIRMADA", monto, cupos, expiraEn }`

#### Scenario: Rechazo 409 RESERVA_EXPIRADA al confirmar una reserva pendiente vencida antes del job
- **GIVEN** una `ReservaPresupuestaria` perteneciente a `programaBecaId` en estado `Reservada` (`PENDIENTE`) con `ExpiraEn <= ahoraUtc` que aún no ha sido procesada por el job de expiración
- **WHEN** se envía `POST /internal/v1/programas/{programaBecaId}/reservas/{reservaId}/confirmar` con `Idempotency-Key`
- **THEN** el sistema rechaza la operación con `409 Conflict` y `ProblemDetails.Extensions["codigo"] = "RESERVA_EXPIRADA"`, sin modificar el estado de la reserva, sin registrar movimientos y sin alterar saldos ni cupos

#### Scenario: Activación interna de reserva confirmada sin doble descuento sobre disponible
- **GIVEN** una `ReservaPresupuestaria` de tipo `OfertaBeca` o `Renovacion` en estado `Confirmada` con `monto` reflejado en su bolsa de reserva correspondiente
- **WHEN** se envía `POST /internal/v1/programas/{programaBecaId}/reservas/{reservaId}/activar` con `Idempotency-Key`
- **THEN** el sistema transiciona la reserva a `Activada`, descuenta `monto` de `PresupuestoReservado` (si es `OfertaBeca`) o de `ReservasRenovacionEnCurso` (si es `Renovacion`), suma `ComprometidoBecasActivas += monto`, traslada `cupos` de `CuposReservados` a `CuposOcupados` manteniendo intactos `PresupuestoDisponible` y `CuposDisponibles`, y responde `200 OK` con `estado = "ACTIVADA"`

#### Scenario: Liberación interna de reserva pendiente o confirmada restituyendo disponibilidad
- **GIVEN** una `ReservaPresupuestaria` de tipo `OfertaBeca` o `Renovacion` en estado `Reservada` o `Confirmada`
- **WHEN** se envía `POST /internal/v1/programas/{programaBecaId}/reservas/{reservaId}/liberar` con `Idempotency-Key`
- **THEN** el sistema transiciona la reserva a `Liberada`, descuenta `monto` de `PresupuestoReservado` (si es `OfertaBeca`) o de `ReservasRenovacionEnCurso` (si es `Renovacion`) y `cupos` de `CuposReservados` restituyendo ambos a disponible, registra `MovimientoPresupuestario` de tipo `LiberacionReserva` y responde `200 OK` con `estado = "LIBERADA"`

#### Scenario: Liberación interna de reserva activada por revocación o conclusión acordada sin doble descuento
- **GIVEN** una `ReservaPresupuestaria` perteneciente a `programaBecaId` en estado `Activada` (`ACTIVADA`) sin un cierre terminal previo registrado sobre su referencia o beca, y un programa con `ComprometidoBecasActivas >= monto` y `CuposOcupados >= cupos`
- **WHEN** se envía `POST /internal/v1/programas/{programaBecaId}/reservas/{reservaId}/liberar` con `Idempotency-Key`
- **THEN** el sistema transiciona la reserva a `Liberada`, descuenta `ComprometidoBecasActivas -= monto` y `CuposOcupados -= cupos` restituyendo ambos a `PresupuestoDisponible` y `CuposDisponibles`, registra `MovimientoPresupuestario` de tipo `LiberacionReserva` y responde `200 OK` con `estado = "LIBERADA"`

#### Scenario: Rechazo de liberación desde activada cuando el saldo o cupo ya fue liquidado o es insuficiente
- **GIVEN** una `ReservaPresupuestaria` en estado `Activada` cuyo compromiso ya fue liquidado por un movimiento terminal (`REVOCACION_BECA` o `CONCLUSION_BECA`) o donde `ComprometidoBecasActivas < monto` o `CuposOcupados < cupos`
- **WHEN** se envía `POST /internal/v1/programas/{programaBecaId}/reservas/{reservaId}/liberar` con una `Idempotency-Key` distinta de cualquier liberación previa
- **THEN** el sistema rechaza la operación con `409 Conflict` (`RESERVA_YA_LIQUIDADA_POR_MOVIMIENTO`, `SALDO_COMPROMETIDO_INSUFICIENTE` o `CUPO_COMPROMETIDO_INSUFICIENTE`) sin alterar saldos ni cupos ni transicionar la reserva

#### Scenario: Rechazo de transición inválida de estado en reserva interna
- **GIVEN** una `ReservaPresupuestaria` cuya transición solicitada no es válida con una `Idempotency-Key` distinta de la operación original
- **WHEN** se procesa el comando de transición
- **THEN** el sistema rechaza la operación con `409 Conflict` y `codigo = "TRANSICION_ESTADO_RESERVA_INVALIDA"` sin modificar saldos ni cupos

### Requirement: Idempotencia Real por Idempotency-Key en Operaciones POST de Reservas
El sistema `MS-PRG` SHALL persistir en `programas.idempotencia_operaciones` la huella SHA-256 y la respuesta por `(clave_idempotencia, operacion)` para los `POST` internos de reservas, `movimientos-presupuesto` y `cupos/{becaId}/liberaciones`, admitiendo claves de hasta `200` caracteres sin caracteres de control. Todo reintento idéntico SHALL devolver `200 OK` sin duplicar movimientos; un cambio de payload SHALL rechazarse con `409 IDEMPOTENCY_KEY_CONFLICTO`.

#### Scenario: Reintento idempotente exitoso tras reserva o transición previa
- **GIVEN** una operación `POST` de reserva (`reservar`, `confirmar`, `activar` o `liberar`) previamente completada y persistida con `Idempotency-Key = K`
- **WHEN** el cliente reintenta la misma operación con el mismo `Idempotency-Key = K` y el mismo payload (aun si en el ínterin la reserva ya avanzó a otro estado por una operación posterior)
- **THEN** el sistema responde `200 OK` devolviendo exactamente el DTO originalmente persistido para esa clave, sin ejecutar cambios en `ProgramaBeca` ni agregar filas duplicadas en `movimientos_presupuestarios`

#### Scenario: Reintento idempotente exitoso tras movimiento presupuestario previo
- **GIVEN** una operación `POST` interna hacia `/internal/v1/programas/{programaBecaId}/movimientos-presupuesto` previamente completada con `Idempotency-Key = K`
- **WHEN** el cliente reintenta la misma operación con el mismo `Idempotency-Key = K` y el mismo payload
- **THEN** el sistema responde `200 OK` devolviendo exactamente el acuse originalmente persistido, sin modificar saldos ni duplicar filas en `movimientos_presupuestarios`

#### Scenario: Reintento idempotente exitoso tras liberación de cupo ocupado previa
- **GIVEN** una operación `POST` interna hacia `/internal/v1/programas/{programaBecaId}/cupos/{becaId}/liberaciones` previamente completada con `Idempotency-Key = K`
- **WHEN** el cliente reintenta la misma operación con el mismo `Idempotency-Key = K` y el mismo payload
- **THEN** el sistema responde `200 OK` devolviendo exactamente el acuse originalmente persistido, sin modificar cupos ni duplicar filas en `movimientos_presupuestarios`

#### Scenario: Rechazo 409 IDEMPOTENCY_KEY_CONFLICTO por reutilización con payload diferente
- **GIVEN** una `Idempotency-Key = K` ya registrada para una operación específica con una huella de payload determinada
- **WHEN** se envía una nueva petición con la misma `Idempotency-Key = K` para esa operación pero con un programa, reserva, beca, referencia, tipo de movimiento, período, motivo o monto distinto
- **THEN** el sistema rechaza la petición con `409 Conflict` y `codigo = "IDEMPOTENCY_KEY_CONFLICTO"` sin alterar el estado existente

#### Scenario: Rechazo 400 IDEMPOTENCY_KEY_REQUERIDA por clave inválida o con caracteres de control
- **GIVEN** una petición `POST` interna hacia reservas, `movimientos-presupuesto` o `cupos/{becaId}/liberaciones` sin `Idempotency-Key`, con valor vacío, longitud mayor a `200` caracteres o caracteres de control
- **WHEN** el sistema valida el encabezado de idempotencia
- **THEN** rechaza la petición con `400 Bad Request` y `codigo = "IDEMPOTENCY_KEY_REQUERIDA"` sin ejecutar mutaciones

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

### Requirement: Expiración Automática e Idempotente de Reservas Pendientes Vencidas
El sistema `MS-PRG` SHALL liberar periódicamente solo las reservas en estado `Reservada` (`PENDIENTE`) con `ExpiraEn <= ahoraUtc`, restituyendo el monto desde `presupuesto_reservado` (si es `OfertaBeca`) o `reservas_renovacion_en_curso` (si es `Renovacion`) y `cuposReservados`, registrando `EXPIRACION_RESERVA` y encolando los eventos correspondientes en el Outbox sin doble restitución.

#### Scenario: Expiración exitosa de reserva pendiente vencida
- **GIVEN** una reserva vencida de tipo `OfertaBeca` y una reserva vencida de tipo `Renovacion` en estado `Reservada` con `ExpiraEn <= ahoraUtc`, junto a una reserva vigente con `ExpiraEn > ahoraUtc`
- **WHEN** se ejecuta el proceso recurrente de expiración
- **THEN** ambas reservas vencidas pasan a `Liberada` con motivo `EXPIRACION_AUTOMATICA_TTL`, descontando cada una su `monto` de su respectiva bolsa (`presupuesto_reservado` y `reservas_renovacion_en_curso`) y sus `cupos` de `cupos_reservados`, registrando `EXPIRACION_RESERVA` y encolando sus eventos en el Outbox mientras la reserva vigente permanece sin cambios

#### Scenario: Exclusión de reservas confirmadas y activadas
- **GIVEN** una reserva en estado `Confirmada` y otra en estado `Activada`, ambas con `ExpiraEn <= ahoraUtc`
- **WHEN** se ejecuta el proceso recurrente de expiración
- **THEN** ninguna de las dos reservas es modificada ni se generan movimientos ni eventos de expiración

#### Scenario: Seguridad e idempotencia ante ejecuciones concurrentes o confirmación simultánea
- **GIVEN** una reserva pendiente vencida procesada simultáneamente por dos ejecuciones del trabajo de expiración o por una llamada concurrente a `/confirmar` o `/liberar`
- **WHEN** ambas operaciones intentan transicionar la reserva
- **THEN** únicamente una transición tiene éxito y la otra omite o rechaza sin duplicar `MovimientoPresupuestario`, eventos Outbox ni descuentos de saldo

### Requirement: Liberación Interna de Cupo Ocupado por Conclusión de Beca
El sistema `MS-PRG` SHALL exponer `POST /internal/v1/programas/{programaBecaId:guid}/cupos/{becaId:guid}/liberaciones` bajo `programas:asignar_cupos` con `Idempotency-Key` obligatorio y cuerpo `{ periodoAcademicoId, motivo }`, descontando `1` cupo de `cuposOcupados` sin alterar `presupuestoEjecutado`, persistiendo el movimiento inmutable asociado a `becaId` y respondiendo `200 OK` con `{ liberacionId, programaBecaId, becaId, periodoAcademicoId, claveIdempotencia, estado: "LIBERADO" }`.

#### Scenario: Liberación exitosa de cupo ocupado al concluir una beca sin renovación
- **GIVEN** un `ProgramaBeca` existente con `cuposOcupados >= 1` y una beca `becaId` activa sin cierre terminal previo registrado (`REVOCACION_BECA` ni `CONCLUSION_BECA`)
- **WHEN** un cliente con permiso `programas:asignar_cupos` envía `POST /internal/v1/programas/{programaBecaId}/cupos/{becaId}/liberaciones` con `Idempotency-Key = K` y cuerpo `{ periodoAcademicoId, motivo: "CONCLUSION_RENOVACION" }`
- **THEN** el sistema descuenta `cuposOcupados -= 1` restituyendo `1` cupo a `cuposDisponibles` sin modificar `presupuestoEjecutado`, persiste el movimiento inmutable `CONCLUSION_BECA` asociado a `becaId` y `periodoAcademicoId`, guarda la respuesta en `programas.idempotencia_operaciones` y responde `200 OK` con `{ liberacionId, programaBecaId, becaId, periodoAcademicoId, claveIdempotencia: K, estado: "LIBERADO" }`

#### Scenario: Reintento idempotente exitoso de liberación de cupo ocupado
- **GIVEN** una solicitud previa `POST /internal/v1/programas/{programaBecaId}/cupos/{becaId}/liberaciones` completada con `Idempotency-Key = K`
- **WHEN** el cliente reintenta la misma operación con el mismo `Idempotency-Key = K` y el mismo payload
- **THEN** el sistema responde `200 OK` devolviendo exactamente el acuse originalmente persistido, sin volver a descontar `cuposOcupados` ni duplicar filas en `movimientos_presupuestarios`

#### Scenario: Rechazo por doble cierre terminal o cupo comprometido insuficiente
- **GIVEN** una beca `becaId` que ya registró un cierre terminal previo (`REVOCACION_BECA` o `CONCLUSION_BECA`) o un programa con `cuposOcupados < 1`
- **WHEN** se envía `POST /internal/v1/programas/{programaBecaId}/cupos/{becaId}/liberaciones` con una `Idempotency-Key` distinta de la operación original
- **THEN** el sistema rechaza la operación con `409 Conflict` (`BECA_YA_LIQUIDADA` o `CUPO_COMPROMETIDO_INSUFICIENTE`) sin modificar cupos ni saldos y sin registrar la clave como exitosa

#### Scenario: Validaciones de autorización, existencia y cuerpo en liberación de cupo ocupado
- **GIVEN** una solicitud a `POST /internal/v1/programas/{programaBecaId}/cupos/{becaId}/liberaciones`
- **WHEN** el cliente carece de `programas:asignar_cupos`, el programa no existe, falta `Idempotency-Key` válida o `periodoAcademicoId` / `motivo` son inválidos
- **THEN** el sistema responde respectivamente `403 PERMISO_DENEGADO`, `404 PROGRAMA_BECA_NO_ENCONTRADO` o `400` (`IDEMPOTENCY_KEY_REQUERIDA` / `VALIDACION_INVALIDA`) sin alterar el estado persistido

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

### Requirement: Verificación Transaccional del Ciclo Financiero Completo y Cuadre Outbox para RF-23
El sistema `MS-PRG` SHALL demostrar en PostgreSQL real con Outbox que, tras cada mutación financiera del programa, `GET /api/v1/programas/{programaId}/balance` cuadra exactamente con el snapshot del evento `MovimientoFinancieroPrograma` persistido en `programas.outbox_message`.

#### Scenario: Cuadre exacto entre GET /balance y los snapshots en Outbox a lo largo del ciclo financiero completo
- **GIVEN** un `ProgramaBeca` desplegado sobre PostgreSQL real con migraciones aplicadas y Outbox habilitado
- **WHEN** se ejecuta secuencialmente asignación de presupuesto, reajuste de donante, reserva de oferta, reserva de renovación, activación, desembolso confirmado, suspensión, reanudación, revocación, liberación de oferta, expiración por TTL, conclusión de beca y cierre de período
- **THEN** tras cada operación el balance devuelto por `GET /api/v1/programas/{programaId}/balance` coincide al centavo con el snapshot del evento `MovimientoFinancieroPrograma` recién encolado en `programas.outbox_message` y `aggregateVersion` crece de forma estrictamente monótona

#### Scenario: Replays idempotentes y rechazos 409 no generan eventos duplicados ni corruptos en Outbox
- **GIVEN** operaciones internas con `Idempotency-Key` ya completadas y solicitudes inválidas que producen `409 Conflict`
- **WHEN** se ejecutan replays idempotentes o solicitudes rechazadas por insuficiencia de saldo/cupo o transición inválida
- **THEN** no se inserta ningún nuevo mensaje `MovimientoFinancieroPrograma` en `programas.outbox_message` y el balance permanece inalterado
