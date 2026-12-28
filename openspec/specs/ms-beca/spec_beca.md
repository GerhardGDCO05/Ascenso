# Specification: MS-BECA (Microservicio de Becas y Seguimiento)

> Visión general del dominio. Los deltas de fundación, otorgamiento y desembolsos/pagos están en `openspec/changes/tech-bootstrap-int4-msbeca/specs/ms-beca/`; el plan completo de MS-BECA permanece en `tasks.md` de ese cambio. Al archivar, OpenSpec integrará los deltas en las especificaciones duraderas.

> En la especificación maestra este contexto se identifica como `MS-BEC`. La carpeta `ms-beca` agrupa las especificaciones del microservicio de becas.

## Context

Gestión del otorgamiento y del ciclo de vida de la beca: emisión y respuesta de la oferta, firma del compromiso del becario, activación con la regla de no doble beneficio, programación y confirmación de desembolsos, suspensión y revocación, seguimiento académico, evaluación de permanencia, renovación en cadena y pausas o aplazamientos.

## Invariants

* Una `Beca` solo existe en uno de los seis estados oficiales (`OTORGADA`, `ACTIVA`, `SUSPENDIDA`, `RENOVADA`, `CONCLUIDA`, `REVOCADA`) y solo transita por las duplas permitidas de la Tabla 3.2. `RENOVADA`, `CONCLUIDA` y `REVOCADA` son terminales para la fila del periodo académico.
* No se permite el doble beneficio: un estudiante no puede tener dos becas `ACTIVA` con cobertura `TOTAL`, ni dos becas `ACTIVA` en el mismo `PeriodoAcademico` salvo que ambos programas tengan `permiteAcumulacion == true` (`RN-BEC-01`, `DEC-05`).
* Una `OfertaBeca` solo puede aceptarse si permanece en `PENDIENTE_RESPUESTA` y no ha superado su `fechaVencimientoAceptacion`, fijada a 15 días desde la emisión.
* Si el programa exige compromiso firmado, la beca no habilita desembolsos hasta que exista un `CompromisoBecario` en estado `APROBADO` (`RN-BEC-02`).
* La suma de cuotas programadas de un `CalendarioDesembolso` no puede superar el monto máximo aprobado del periodo; la suma de cuotas en proceso y pagadas tampoco (`RN-BEC-03`).
* Confirmar un desembolso exige una `AutorizacionOTP` válida. Un desembolso fallido o devuelto no cuenta como desembolsado y requiere observación bancaria antes de reintentarse (`RN-BEC-04`).
* La política de cobertura, las condiciones de permanencia y el costo de matrícula se capturan como fotografía inmutable al emitir la oferta; los cambios posteriores del programa no alteran ofertas ni becas ya emitidas.
* Toda transición con justificación obligatoria exige un motivo válido y se registra en un `HistorialEstadoBeca` append-only, sin actualización ni borrado.
* Las entidades del dominio no exponen setters públicos; las mutaciones se realizan mediante métodos de comportamiento que validan las reglas.

## Scenarios

Los escenarios describen el comportamiento que corresponde a `MS-BEC`. Los flujos que necesitan contratos de `MS-POS`, `MS-PRG`, `MS-PLT` o consumidores de `MS-AUD` no se consideran aceptados por esos servicios hasta completar las tareas de integración del cambio activo. Los detalles técnicos de fundación, otorgamiento y pagos permanecen en sus deltas `spec.md` mientras el cambio siga abierto.

### Otorgamiento y compromiso

#### Scenario: HU-15.1 — Emitir carta y oferta

- **WHEN** la postulación es adjudicable y se obtienen condiciones oficiales completas y una reserva confirmada por `MS-PRG`
- **THEN** `MS-BEC` genera la carta y persiste una beca `OTORGADA` con oferta `PENDIENTE_RESPUESTA` y vencimiento a 15 días
- **AND** si una dependencia no confirma su parte, falla cerrado y conserva una intención recuperable donde corresponde; el cierre entre servicios sigue pendiente de 15.1–15.4.

#### Scenario: HU-15.2 — Expirar la oferta

- **WHEN** vence una oferta que continúa pendiente
- **THEN** el job idempotente la marca `EXPIRADA`, cierra la beca y publica el hecho mediante Outbox
- **AND** la liberación efectiva de reserva y la promoción de la lista de espera requieren los contratos de `MS-PRG` y `MS-POS`.

#### Scenario: HU-15.3 — Anular la oferta

- **WHEN** coordinación con 2FA anula una oferta pendiente con justificación válida
- **THEN** la oferta y la beca quedan cerradas, el job de expiración se cancela y se publica el evento
- **AND** `MS-BEC` no consume un OTP adicional, conforme a DEC-07.

#### Scenario: HU-16.1 y HU-16.2 — Responder la oferta

- **WHEN** el postulante propietario acepta una oferta vigente y supera la regla de no doble beneficio
- **THEN** la oferta pasa a `ACEPTADA`, la beca a `ACTIVA` y se cancela su job de expiración
- **WHEN** el postulante rechaza la oferta
- **THEN** la oferta pasa a `RECHAZADA_POR_POSTULANTE`, la beca se cierra y se publica el hecho; la promoción externa pertenece a `MS-POS`.

#### Scenario: HU-17.1 y HU-17.2 — Cargar y revisar compromiso

- **WHEN** el becario carga el PDF de compromiso con hash y metadatos válidos
- **THEN** el documento queda en almacenamiento privado y el compromiso pasa a `EN_REVISION`
- **WHEN** coordinación aprueba el compromiso
- **THEN** pasa a `APROBADO` y habilita desembolsos cuando el programa exige firma; un rechazo permite nueva carga sin perder el historial.

### Pagos y ciclo de vida

#### Scenario: RF-19 historias 1–2 — Programar cuotas

- **WHEN** existe un plan oficial completo para una beca activa
- **THEN** `MS-BEC` crea un calendario con frecuencia y destinatario separados, y suma de cuotas no superior al monto aprobado
- **AND** si faltan frecuencia, destinatario o fechas oficiales, no inventa cuotas y deja la beca identificable para reconciliación; la aceptación de esos datos por los servicios propietarios sigue en 16.13.

#### Scenario: RF-20 historias 1–2 — Ejecutar y resolver incidencias

- **WHEN** finanzas registra una ejecución de cuota válida
- **THEN** la cuota pasa a `EN_PROCESO` con actor, fecha, método y destinatario
- **WHEN** el pago falla o se devuelve
- **THEN** se conserva la observación bancaria y se exige resolver la incidencia antes de crear un reintento enlazado a la fila anterior.

#### Scenario: RF-20 historia 3 — Confirmar con OTP

- **WHEN** finanzas confirma una cuota con OTP ligado a usuario, operación, recurso y huella
- **THEN** `MS-BEC` exige primero la disponibilidad del movimiento contable de `MS-PRG`, consume el OTP y solo confirma localmente después de registrar el movimiento idempotente
- **AND** sin contrato financiero operativo responde con fallo cerrado y no consume el OTP; completar el movimiento y su recuperación corresponde a 16.10.

#### Scenario: RF-21 historias 1–2 — Suspender y comunicar

- **WHEN** coordinación suspende una beca con motivo, requisitos y fecha de revisión o marca indefinida
- **THEN** se registra `SuspensionDesembolso`, las cuotas futuras quedan `SUSPENDIDO` y se publica un hito sin motivo libre para `MS-PLT`
- **AND** el saldo pendiente no se elimina; su traslado efectivo en `MS-PRG` y la notificación al becario siguen pendientes de integración.

#### Scenario: RF-22 historias 1–2 — Revocar definitivamente

- **WHEN** coordinación revoca con justificación y OTP válido
- **THEN** `MS-BEC` conserva pagos ya confirmados, cancela cuotas futuras y publica el cierre definitivo
- **AND** exige confirmación del movimiento de liberación del saldo y cupo en `MS-PRG` antes del commit local; sin ella falla cerrado.

### Seguimiento, renovación y pausa

#### Scenario: RF-24 historias 1–2 — Entregar reporte académico

- **WHEN** becario o fuente universitaria autorizada entrega un reporte con comprobante válido y fecha límite oficial
- **THEN** `MS-BEC` persiste el reporte y marca `entregaTardia` si supera esa fecha
- **AND** publica `ReporteAcademicoEntregado` y, si es tardío, `AlertaReporteAcademicoTardio`; sin fecha oficial o vínculo universitario verificable falla cerrado.

#### Scenario: RF-25 historias 1–2 — Evaluar permanencia

- **WHEN** coordinación evalúa un reporte contra las condiciones fotografiadas al otorgar o renovar
- **THEN** registra el resultado de cada condición, el motivo y la consecuencia recomendada
- **AND** un llamado de atención no cambia el estado de la beca; suspensión o revocación usan los casos de uso protegidos de la sección 17 y fallan cerrado mientras falte la coordinación financiera.

#### Scenario: RF-26 historias 1–2 — Solicitar y resolver renovación

- **WHEN** el becario solicita dentro de la ventana oficial, cumple permanencia y hay presupuesto
- **THEN** `MS-BEC` registra una solicitud sin crear todavía la sucesora
- **WHEN** se aprueba con plan y reserva oficiales confirmados
- **THEN** la beca anterior queda `RENOVADA` y una sucesora `ACTIVA` conserva la cadena con snapshots del periodo nuevo y calendario propio
- **AND** sin solicitud al vencer la ventana se concluye la beca, salvo excepción oficial de renovación tardía y con acuse de liberación del cupo ocupado según el [acuerdo de RF-26](../../../docs/contratos/ms-bec/evidencia-rf26.md#aceptación-funcional-de-rf-26).

#### Scenario: HU-27A y HU-27B — Solicitar, evaluar y reactivar pausa

- **WHEN** el becario solicita una pausa con soporte y duración dentro del máximo del programa, y MS-PLT confirma que el periodo vigente de la beca es el actual y está activo
- **THEN** `MS-BEC` registra la solicitud y permite que coordinación la apruebe o rechace
- **WHEN** la pausa se aprueba
- **THEN** se suspende la beca y se detienen sus cuotas sin concluirla
- **AND** la reactivación exige un reporte académico nuevo con evaluación favorable; la política oficial de duración y el movimiento financiero requieren integración con `MS-PRG`.

### Aportes a otros contextos

#### Scenario: HU-18.1 y HU-28A/B — Alimentar historial transversal

- **WHEN** cambia una beca, oferta o compromiso, o se registra un hito de pago, seguimiento, renovación o pausa
- **THEN** `MS-BEC` conserva sus transiciones locales append-only y publica hechos con `becaId`, `cadenaBecaId` y `eventId` para la proyección de `MS-AUD`, sin identidad civil ni texto libre detallado
- **AND** la consulta unificada por persona, programa y periodo pertenece a `MS-AUD`.

#### Scenario: HU-29A/B y HU-30A/B — Informar hitos y plazos

- **WHEN** ocurre un hito comunicable de oferta, compromiso, pago o ciclo de vida
- **THEN** `MS-BEC` publica `accionEsperada` controlada, `eventId` y `correlationId` para `MS-PLT`
- **AND** las plantillas, destinatarios, envíos y recordatorios idempotentes pertenecen a `MS-PLT`; sus contratos aún requieren aceptación.

## Behaviors / Business Rules

### 1. Otorgamiento y respuesta a la oferta (RF-15, RF-16)

* **Emisión:** solo se emite una oferta si la postulación es adjudicable, el convenio está vigente y `MS-PRG` confirma una reserva de cupo y presupuesto. En la misma operación se crea la `Beca` en `OTORGADA` y la `OfertaBeca` en `PENDIENTE_RESPUESTA`, con `cadenaBecaId = Beca.id`, `becaAnteriorId = null`, `periodosCursados = 0` y vencimiento a 15 días.
* **Aceptación:** dentro del plazo, la oferta pasa a `ACEPTADA` y la beca a `ACTIVA` con `fechaActivacion`; se valida el no doble beneficio con bloqueo por estudiante y aislamiento serializable.
* **Rechazo:** la oferta pasa a `RECHAZADA_POR_POSTULANTE`; la beca pasa a `REVOCADA` con `tipoCierre = OFERTA_RECHAZADA` y se libera la reserva.
* **Anulación:** un coordinador puede anular una oferta pendiente con justificación de al menos 10 caracteres; la oferta pasa a `ANULADA_POR_COORDINACION`, la beca a `REVOCADA` con `tipoCierre = OFERTA_ANULADA` y se libera la reserva.
* **Expiración:** al cumplirse los 15 días, el job correspondiente pasa la oferta a `EXPIRADA`, la beca a `REVOCADA` con `tipoCierre = OFERTA_EXPIRADA` y libera la reserva. Si la oferta ya fue respondida, el job no actúa.

### 2. Compromiso del becario (RF-17)

* El compromiso recorre `PENDIENTE_CARGA → EN_REVISION → APROBADO` o `RECHAZADO`; un rechazo permite una nueva carga incrementando `numeroIntentoCarga`.
* La aprobación del compromiso habilita `Beca.habilitadaParaDesembolso`; sin compromiso aprobado, cualquier intento de desembolso se rechaza con `412 COMPROMISO_NO_FIRMADO`.
* El compromiso conserva la URL del PDF firmado, el hash SHA-256, la IP de carga, la fecha y el coordinador revisor.

### 3. Ciclo de vida y no doble beneficio (RN-BEC-01, DEC-05)

* Las transiciones válidas de `Beca` son: `∅ → OTORGADA`, `∅ → ACTIVA` (sucesora de renovación), `OTORGADA → ACTIVA`, `OTORGADA → REVOCADA`, `ACTIVA → SUSPENDIDA`, `SUSPENDIDA → ACTIVA`, `ACTIVA → RENOVADA`, `ACTIVA → CONCLUIDA`, `ACTIVA → REVOCADA` y `SUSPENDIDA → REVOCADA`.
* La aceptación de la oferta valida que no exista otra beca `ACTIVA` con cobertura `TOTAL` ni otra beca `ACTIVA` en el mismo periodo cuando la acumulación no esté permitida.
* Los estados terminales no admiten nuevas transiciones; cada cambio genera una fila de `HistorialEstadoBeca` con estado anterior, estado nuevo, fecha, actor, motivo, OTP cuando aplique y marca de terminal irreversible.

### 4. Desembolsos y pagos (RF-19, RF-20, RF-21)

* El `CalendarioDesembolso` define frecuencia, destinatario, monto máximo aprobado, número de cuotas y fechas de inicio y fin; la suma de cuotas programadas no puede exceder el monto máximo.
* Cada `Desembolso` recorre los estados operativos de la Tabla 3.3; la confirmación de pago exige `AutorizacionOTP` y registra quién confirma y cuándo.
* Un pago fallido o devuelto exige observación bancaria, no suma como desembolsado y debe resolverse antes de reintentarse.
* La suspensión detiene las cuotas programadas y transfiere el saldo y el cupo a las bolsas de suspensión; la reanudación restaura las cuotas y los saldos.
* Confirmar un desembolso y revocar la beca se serializan sobre la fila de `Beca` para evitar que un pago confirmado coexista con la liberación del mismo presupuesto.

### 5. Revocación definitiva (RF-22)

* Procede por incumplimiento grave, datos falsos o retiro definitivo; exige justificación y `AutorizacionOTP` y deja `tipoCierre = REVOCACION_DEFINITIVA`.
* Cancela las cuotas futuras, libera el saldo no ejecutado y el cupo del programa, y no genera deuda ni cobro automático por los montos ya pagados.

### 6. Seguimiento académico y permanencia (RF-24, RF-25)

* El `ReporteAcademico` registra promedio, materias aprobadas, reprobadas y cursando, créditos, estado de matrícula, comprobante, fuente, universidad y fecha de entrega.
* Una entrega posterior a `fechaLimitePeriodo` marca `entregaTardia = true` y alerta al coordinador.
* La `EvaluacionPermanencia` compara cada condición con lo reportado y recomienda una consecuencia (`LLAMADO_ATENCION`, `SUSPENSION` o `REVOCACION`); la consecuencia aplicada requiere validación del coordinador y OTP cuando sea revocación.

### 7. Renovación en cadena y pausa (RF-26, RF-27)

* La `SolicitudRenovacion` solo se habilita dentro de la ventana del calendario y exige cumplimiento académico y presupuesto disponible.
* Al aprobarse, la beca saliente pasa a `RENOVADA` y se crea una beca sucesora en `ACTIVA` con el mismo `cadenaBecaId`, `becaAnteriorId = becaSaliente.id` y `periodosCursados + 1`.
* Si la ventana vence sin solicitud, la beca pasa a `CONCLUIDA`, salvo la excepción de renovación tardía contemplada por el programa.
* La `PausaAplazamiento` aprobada suspende la beca; la reactivación exige un nuevo `ReporteAcademico` con `EvaluacionPermanencia.cumpleCondiciones == true`.

### 8. Integraciones de negocio

* `MS-POS` responde vía REST interno (`GET /internal/v1/postulaciones/{id}/adjudicable`) para confirmar la adjudicabilidad antes de emitir oferta, recibe `POST /internal/v1/postulaciones/{id}/otorgar` (con `Idempotency-Key`) para transicionar la postulación a `OTORGADA`, y consulta `GET /internal/v1/becas/activas` para prevalidar el no doble beneficio.
* `MS-PRG` responde vía REST interno (`GET /internal/v1/programas/{id}/condiciones?carreraId=&periodoId=`) para validar arancel vigente, cobertura y vigencia de convenio, gestiona el ciclo de `ReservaPresupuestoCupo` (`POST /internal/v1/programas/{id}/reservas` y `/reservas/{reservaId}/{confirmar|activar|liberar}`) y registra los movimientos contables de desembolsos, suspensiones, revocaciones y conclusiones (`POST /internal/v1/programas/{id}/movimientos-presupuesto`), todos con `Idempotency-Key`.
* `MS-PLT` expone `GET /internal/v1/periodos-academicos/actual`, valida y consume las autorizaciones OTP mediante `POST /internal/v1/otp/consumir` (con `Idempotency-Key`), y recibe por RabbitMQ los eventos de hitos para notificaciones y actualización de `PlazoVigilado`.
* `MS-AUD` recibe por RabbitMQ (*fire-and-forget* con *Idempotent Inbox*) los eventos de historial y auditoría de las transiciones y decisiones.
