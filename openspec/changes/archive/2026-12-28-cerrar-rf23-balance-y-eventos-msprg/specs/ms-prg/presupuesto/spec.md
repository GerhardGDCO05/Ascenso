# Spec Delta: ms-prg/presupuesto

## MODIFIED Requirements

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

## ADDED Requirements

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
