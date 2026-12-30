# Modelo de renovación de MS-BEC

`SolicitudRenovacion` es el agregado de la decisión de continuidad entre dos
periodos distintos de una beca. Nace en `SOLICITADA_EN_CURSO` y puede terminar
en `APROBADA`, `RECHAZADA` o `EXPIRADA_CONCLUIDA`. Los estados finales no se
reabren. La solicitud guarda la fecha límite oficial de la ventana, los
resultados de cumplimiento académico y disponibilidad presupuestaria, el monto
solicitado, el monto y la referencia de la reserva confirmada, la decisión, su autor y la referencia
del job de vencimiento.
La migración añade `monto_solicitado` con valor `0` para solicitudes antiguas
que no conservaron ese dato; esas solicitudes no se aprueban sin una nueva
solicitud verificable. Las solicitudes nuevas exigen un monto positivo con dos
decimales como máximo.

La solicitud solo puede crearse para una beca `ACTIVA`, dentro de la ventana
oficial de `CalendarioAcademicoPrograma`, con un `ReporteAcademico` aprobado
del periodo de origen cuya `EvaluacionPermanencia` esté confirmada y cumpla
todas las condiciones, y con disponibilidad presupuestaria confirmada por
MS-PRG. Una consulta preliminar de presupuesto no reemplaza la reserva atómica
de 19.5. Si faltan la ventana o la respuesta presupuestaria, MS-BEC falla
cerrado; no crea una solicitud ni una beca sucesora. MS-BEC compara el destino con `/siguiente` del periodo de origen y exige que
la ventana coincida con `/renovacion` en fechas, actividad y política tardía.
Un salto de periodo devuelve 409. Una configuración ausente o contradictoria
devuelve 503. Se vuelve a consultar antes de iniciar una aprobación o concluir.
La recuperación de una intención existente conserva el plan acordado.

La aprobación exige cumplimiento académico, presupuesto disponible, datos
oficiales del periodo siguiente y una reserva confirmada de monto positivo.
MS-BEC prepara una intención durable con el plan y contexto aprobados antes
de reservar. Registra por separado los acuses de reserva, confirmación y
activación. La decisión, la transición de la beca anterior a `RENOVADA`, la
creación de su sucesora `ACTIVA`, el calendario y el borrado de la intención
se confirman en una transacción local. `ReconciliarAprobacionesRenovacionJob`
reanuda las fases pendientes; una solicitud con aprobación pendiente no vence.
El rechazo ordena liberar una reserva existente antes del cambio local.
Si MS-PRG deniega la creación definitivamente por falta de recursos o convenio vencido, se retira solo la intención que aún carece de reserva y acuses. La solicitud se puede rechazar o expirar. Una respuesta ambigua sigue pendiente de conciliación.

Para las nuevas reservas de continuidad, la intención fija el identificador de la sucesora, la reserva de origen y su saldo. Se envían `becaId`, `becaAnteriorId`, `reservaAnteriorId`, `saldoAnterior` y `cupos=0` según el [ciclo financiero](ciclo-financiero.md). MS-BEC envía `referenciaTipo = RENOVACION`,
`referenciaId = solicitudRenovacionId` e `Idempotency-Key:
renovacion-{solicitudRenovacionId}` al contrato interno de reservas. Las
transiciones de la reserva reutilizan el identificador de la solicitud para
sus claves de idempotencia. El recorrido con MS-PRG verificó la creación (201), el
reintento (200), la confirmación y la activación, así como la liberación de
una reserva pendiente independiente. El acuse de activación precede a la
confirmación de la transacción de MS-BEC. Véase la [evidencia](evidencia-rf26.md).

La sucesora conserva `cadenaBecaId`, apunta a `becaAnteriorId`, incrementa
`periodosCursados` y guarda sus propios snapshots de nombre del programa,
permiso de acumulación, cobertura, costo y condiciones del nuevo periodo.
El plan oficial debe aportar explícitamente el nombre y el permiso de
acumulación; MS-BEC no los hereda de la beca saliente ni aprueba con un nombre
ausente. Nace directamente `ACTIVA`, sin una nueva `OfertaBeca`.
Puede heredar la aprobación del compromiso firmado anterior, salvo que el
programa exija una firma nueva; en ese caso queda sin habilitación de
desembolso hasta aprobar el nuevo compromiso. La evaluación académica usa las
condiciones propias de la sucesora. El calendario de desembolsos requiere
datos oficiales del nuevo periodo y el reporte académico se registrará cuando
la universidad lo entregue; la renovación no genera un reporte ficticio.
Al programar el calendario de una sucesora sin `OfertaBeca`, MS-BEC usa como
límite el monto comprometido de esa propia beca. La aprobación local genera
el calendario con el plan oficial recibido por su puerto. El cliente valida las fechas del plan
contra el periodo de MS-PLT, incluso si aún no es el actual.

`EXPIRADA_CONCLUIDA` solo puede registrarse en una solicitud existente que
continúa en curso después de su fecha límite. El job recurrente
`ReconciliarRenovacionesJob` busca solicitudes vencidas por lotes y despacha
un caso de uso idempotente que confirma la ventana y la política tardía
oficiales. Con bloqueo y transacción local, libera primero la reserva si
existe y exige a MS-PRG confirmar la liberación del cupo ocupado antes de
expirar la solicitud y concluir la beca. Si faltan datos oficiales o falla
MS-PRG, conserva los estados para reintentar; continúa con las demás
solicitudes del lote. Si vence la ventana sin solicitud, el job recurrente
`DescubrirConclusionesRenovacionJob` obtiene el periodo siguiente y la ventana
desde un puerto oficial, recorre las becas activas sin solicitud y despacha
el caso de uso idempotente de conclusión. No infiere periodos desde la beca ni
concluye con ventanas inactivas. Las opciones de contrato siguen desactivadas por defecto.

La conclusión por vencimiento relee la beca con bloqueo, consulta la ventana
oficial del periodo siguiente y exige el valor explícito de
`permiteRenovacionTardiaExcepcional`. Si la excepción está activa, el plazo no
venció o existe una solicitud, conserva la beca. Si corresponde concluir,
MS-PRG debe confirmar primero la liberación idempotente del cupo **ocupado**
por esa beca y periodo; ante respuesta ausente o negativa, MS-BEC conserva
`ACTIVA` para reintentar. El endpoint `/liberar` existente de MS-PRG libera
reservas pendientes y no sirve para un cupo ocupado. MS-PRG registra `CONCLUSION_BECA` al liberar
el cupo ocupado. MS-BEC no envía un segundo movimiento. Ambas formas de
vencimiento publican `BECA_FINALIZADA` con el identificador de la conclusión.

Al agotarse la duración, el cierre exige que MS-PLT identifique el periodo vigente de la beca como `FINALIZADO`, con fechas válidas, fin anterior a hoy y `esActual=false`. No necesita calendario posterior. Se exige el acuse de liberación del cupo y del saldo pendiente de la reserva. El evento `BECA_FINALIZADA` toma el identificador de la transición a `CONCLUIDA`.

El comando local de solicitud persiste la solicitud y marca
`Beca.TieneRenovacionEnCurso` en una transacción con bloqueo de la beca. El
rechazo sin reserva desmarca esa condición. La aprobación valida nuevamente
la evaluación académica y evita el doble beneficio. Reserva, confirma y activa
por el puerto financiero antes de persistir la sucesora, el calendario y los
eventos. La intención permite terminar el commit local tras un acuse remoto
sin repetir las fases registradas ni crear una segunda sucesora. Si el proceso
cae entre recibir un acuse y persistir su fase, el reintento usa la misma
clave; MS-PRG debe garantizar el replay idempotente de ese resultado.

La API ofrece `POST /api/v1/becas/{id}/renovaciones` al becario dueño,
`POST /api/v1/renovaciones/{id}/evaluacion` al coordinador con alcance y 2FA,
`GET /api/v1/renovaciones/{id}` y
`GET /api/v1/becas/{id}/renovaciones?pagina=&tamano=` al dueño o a coordinación
con alcance. El listado limita `tamano` a 50 y no expone datos personales.
`RenovacionBecaSolicitada`, `RenovacionBecaAprobada`,
`BecaActivadaNuevoPeriodo`, `DesembolsoProgramado` y
`BecaConcluidaPorVencimientoRenovacion` se encolan en el Outbox junto con la
transacción local correspondiente. Los eventos de aprobación y activación
requieren reserva confirmada y sucesora creada.

Las pruebas end-to-end locales con API, PostgreSQL y job cubren la solicitud,
la aprobación con dobles de reserva y plan oficial, la sucesora y su calendario,
el rechazo, una reserva inválida, el vencimiento sin solicitud y la
reconciliación idempotente de una solicitud vencida. Cubren fallo tras un
acuse remoto, reintento con la misma referencia y una sola sucesora. Verifican que la
excepción de renovación tardía conserva la solicitud en curso. La prueba conjunta utilizó autenticación S2S real y usuarios simulados en la API de MS-BEC.
La consulta transversal paginada está en `GET /api/v1/becas/renovaciones`.
