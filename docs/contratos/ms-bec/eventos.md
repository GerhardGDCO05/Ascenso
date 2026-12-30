# Contratos de eventos de MS-BEC

El contrato legible por herramientas, con un canal y una operación de envío por
payload publicado, está en [AsyncAPI](./asyncapi.json). Este documento explica
la semántica y las responsabilidades entre servicios.

## Sobre común

Todos los mensajes de integración usan `EventoIntegracion<T>`:

```json
{
  "eventId": "uuid",
  "occurredAt": "2026-11-22T12:00:00Z",
  "correlationId": "uuid",
  "producer": "ms-bec",
  "aggregateId": "uuid",
  "aggregateVersion": 1,
  "accionEsperada": "RESPONDER_OFERTA",
  "payload": {}
}
```

Los nombres de propiedades JSON son camelCase. `eventId` permite deduplicar,
`correlationId` propaga trazabilidad, y `aggregateId`/`aggregateVersion`
identifican el origen y la versión. El sobre no lleva una propiedad
`eventType`: el tipo del mensaje y el exchange identifican el payload.
`accionEsperada` aparece solo en los hitos destinados a comunicación; es un
código controlado, no el texto del mensaje. `NINGUNA` indica que se informa el
hecho sin pedir una acción. MS-PLT decide la plantilla, destinatario, canal e
idempotencia del envío a partir del tipo de evento y su `eventId`.
Ningún evento de MS-BEC incluye nombre, documento, correo, información
bancaria o datos socioeconómicos.

### Hitos para MS-PLT

| Hito publicado por MS-BEC | `accionEsperada` | Acción que debe comunicar MS-PLT |
| :--- | :--- | :--- |
| `OfertaBecaEmitida` | `RESPONDER_OFERTA` | Aceptar o rechazar antes de `fechaVencimientoAceptacion`. |
| `BecaActivada` | `NINGUNA` | Informar la activación; las obligaciones de firma dependen del programa. |
| `CompromisoBecarioCargado` | `ESPERAR_REVISION` | Informar que el compromiso está en revisión. |
| `CompromisoBecarioAprobado` | `NINGUNA` | Informar la aprobación. |
| `CompromisoBecarioRechazado` | `CORREGIR_COMPROMISO` | Corregir y cargar de nuevo el compromiso. |
| `DesembolsoConfirmadoConOTP` | `NINGUNA` | Informar el pago confirmado. |
| `DesembolsosBecaSuspendidos` | `CONSULTAR_REQUISITOS_REANUDACION` | Consultar el motivo y los requisitos de reanudación en la beca. |
| `DesembolsosBecaReanudados` | `NINGUNA` | Informar la reanudación. |
| `ReporteAcademicoEntregado` | `NINGUNA` | Informar la recepción del reporte. |
| `RenovacionBecaSolicitada` | `ESPERAR_EVALUACION` | Informar que la solicitud está en evaluación. |
| `RenovacionBecaAprobada` | `NINGUNA` | Informar la aprobación; `BecaActivadaNuevoPeriodo` informa la sucesora. |
| `BecaActivadaNuevoPeriodo` | `REVISAR_CONDICIONES_NUEVO_PERIODO` | Revisar las condiciones del periodo nuevo. |
| `PausaBecaSolicitada` | `ESPERAR_EVALUACION` | Informar que la pausa está en evaluación. |
| `PausaBecaAprobada` | `CUMPLIR_REQUISITOS_REACTIVACION` | Consultar y cumplir los requisitos de reactivación. |
| `BecaReactivadaTrasPausa` | `NINGUNA` | Informar la reactivación. |

Los mensajes de suspensión y pausa no transportan el motivo libre ni los
requisitos detallados para evitar datos sensibles en RabbitMQ. MS-PLT debe
dirigir a la consulta autorizada de MS-BEC; no debe inventar esos detalles.
La aprobación de una pausa puede producir también un hito de suspensión: el
consumidor debe definir una única notificación para ese cambio, usando la
correlación de ambos hechos. La [aceptación de RF-27](evidencia-rf27.md) cubre el plazo y la resolución del destinatario a partir de la beca.

## Publicados por MS-BEC

Los exchanges se nombran `Ascenso.Becas:<nombre-del-payload>`.

| Payload | Campos del payload |
| :--- | :--- |
| `OfertaBecaEmitida` | `becaId`, `ofertaId`, `postulacionId`, `programaBecaId`, `periodoAcademicoId`, `fechaVencimientoAceptacion`, `estadoOferta` |
| `BecaActivada` | `becaId`, `ofertaId`, `postulacionId`, `programaBecaId`, `periodoAcademicoId`, `estadoBeca` |
| `OfertaBecaRechazada` | `becaId`, `ofertaId`, `postulacionId`, `programaBecaId`, `periodoAcademicoId`, `estadoOferta`, `tipoCierre` |
| `OfertaBecaAnulada` | `becaId`, `ofertaId`, `postulacionId`, `programaBecaId`, `periodoAcademicoId`, `estadoOferta`, `tipoCierre` |
| `OfertaBecaExpirada` | `becaId`, `ofertaId`, `postulacionId`, `programaBecaId`, `periodoAcademicoId`, `estadoOferta`, `tipoCierre` |
| `CompromisoBecarioCargado` | `becaId`, `compromisoId`, `numeroIntentoCarga`, `estadoCompromiso` |
| `CompromisoBecarioAprobado` | `becaId`, `compromisoId`, `estadoCompromiso` |
| `CompromisoBecarioRechazado` | `becaId`, `compromisoId`, `estadoCompromiso` |
| `ReporteAcademicoEntregado` | `reporteAcademicoId`, `becaId`, `periodoAcademicoId`, `fechaLimitePeriodo`, `entregaTardia`, `postulanteEstudianteId` opcional; sin notas ni datos personales |
| `AlertaReporteAcademicoTardio` | `reporteAcademicoId`, `becaId`, `programaBecaId`, `periodoAcademicoId`, `fechaLimitePeriodo`; señal para que MS-PLT avise al coordinador |
| `EvaluacionPermanenciaRegistrada` | `evaluacionPermanenciaId`, `reporteAcademicoId`, `becaId`, `cumpleCondiciones`, `consecuenciaRecomendada`, `programaBecaId` opcional; sin calificaciones ni datos socioeconómicos |
| `ConsecuenciaPermanenciaAplicada` | `evaluacionPermanenciaId`, `reporteAcademicoId`, `becaId`, `consecuenciaAplicada`, `postulanteEstudianteId` opcional; se emite después de aplicar una consecuencia confirmada |
| `DesembolsoProgramado` | `becaId`, `calendarioId`, `desembolsoId` |
| `DesembolsoConfirmadoConOTP` | `becaId`, `calendarioId`, `desembolsoId` |
| `DesembolsoFallido` | `becaId`, `calendarioId`, `desembolsoId` |
| `DesembolsoDevuelto` | `becaId`, `calendarioId`, `desembolsoId` |
| `DesembolsoReintentado` | `becaId`, `calendarioId`, `desembolsoId` |
| `DesembolsoCancelado` | `becaId`, `calendarioId`, `desembolsoId`; se encola al cancelar una cuota por revocación |
| `DesembolsosBecaSuspendidos` | `becaId`, `suspensionId`, `programaBecaId`, `periodoAcademicoId`, `saldoPendiente`, `fechaRevisionProgramada` opcional; la fecha se informa solo para suspensión directa con revisión y se encola al suspender la beca |
| `DesembolsosBecaReanudados` | `becaId`, `suspensionId`, `programaBecaId`, `periodoAcademicoId`, `saldoPendiente`; se encola al reanudar la beca |
| `BecaRevocadaDefinitivamente` | `becaId`, `programaBecaId`, `periodoAcademicoId`, `estadoBeca`, `tipoCierre`; se encola al revocar definitivamente |
| `RenovacionBecaSolicitada` | `solicitudRenovacionId`, `becaId`, `periodoOrigenId`, `periodoSolicitadoId`; se encola al solicitar y persistir |
| `RenovacionBecaAprobada` | `solicitudRenovacionId`, `becaAnteriorId`, `becaSucesoraId`, `cadenaBecaId`, `periodoOrigenId`, `periodoNuevoId`; se encola con la aprobación local |
| `BecaActivadaNuevoPeriodo` | `becaId`, `becaAnteriorId`, `cadenaBecaId`, `periodoNuevoId`; se encola al crear la sucesora |
| `BecaConcluidaPorVencimientoRenovacion` | `becaId`, `cadenaBecaId`, `programaBecaId`, `periodoOrigenId`, `periodoSolicitadoId`; se encola después de confirmar la liberación del cupo ocupado |
| `HechoHistorialBecario` | `historialId`, `postulanteEstudianteId`, `cadenaBecaId`, `becaId`, `programaBecaId`, `periodoAcademicoId`, `tipoEntidad`, `entidadReferenciaId`, `estadoAnterior`, `estadoNuevo`, `usuarioAutorId`, `motivoJustificado`, `tieneJustificacionDetallada`, `autorizacionOtpId`, `estadoTerminalIrreversible`; `occurredAt` está en el sobre. `motivoJustificado` es una etiqueta controlada; el texto libre detallado queda en MS-BEC para no exponer PII. Alimenta el read model `EventoHistorialBecario` de MS-AUD |
| `PausaBecaSolicitada` | `pausaId`, `becaId`, `tipoPausa`, `duracionPeriodosSolicitada`, `fechaInicio`, `fechaFinEstimada`; sin motivo ni documento de soporte |
| `PausaBecaAprobada` | `pausaId`, `becaId`, `suspensionId`, `fechaRevisionObligatoria`; se encola con la suspensión de la beca |
| `BecaReactivadaTrasPausa` | `pausaId`, `becaId`, `suspensionId`, `reporteAcademicoId`, `evaluacionPermanenciaId`; se encola tras validar el reporte nuevo favorable |

### Eventos publicados hacia `MS-AUD` (`Ascenso.Contratos.Auditoria`)

Adicionalmente a los exchanges `Ascenso.Becas:*`, `MS-BEC` publica mediante Outbox transaccional los contratos del espacio de nombres `Ascenso.Contratos.Auditoria` definidos en [eventos de MS-AUD](../ms-aud/eventos.md):

| Payload | Exchange | Cuándo se publica en `RF-15`/`RF-16` |
| :--- | :--- | :--- |
| `DecisionAuditable` | `Ascenso.Auditoria:DecisionAuditable` | Emisión (`OTORGAMIENTO`), aceptación (`ACTIVACION`), rechazo, anulación y expiración (`CIERRE_OFERTA`), además de suspensión, reanudación, revocación y renovación; los nuevos hechos reutilizan el `eventId` del hecho de dominio. |
| `HechoReportable` | `Ascenso.Auditoria:HechoReportable` | Activación (`BECA_ACTIVADA`), conclusión o revocación (`BECA_FINALIZADA`), pago confirmado (`DESEMBOLSO_CONFIRMADO` con monto ejecutado y moneda de cobertura) y resultado académico (`RESULTADO_ACADEMICO_REGISTRADO`), con `becaId` y `promedioAcademico` entre 0 y 20 según [MS-AUD](../ms-aud/eventos.md). Conserva el `eventId` de la entrega. El promedio solo viaja en el hecho institucional, sin identidad civil. |

En los nuevos hechos reportables se transmiten `universidadAliadaId` y `carreraId` de la beca cuando constan en el origen. Las sucesoras conservan esos datos. Una dimensión desconocida permanece nula y no acredita pertenencia a una universidad concreta.

El payload representa el estado resultante; las transiciones de oferta y beca
se publican mediante Outbox.
`DesembolsosBecaSuspendidos`, `DesembolsosBecaReanudados` y
`BecaRevocadaDefinitivamente` informan los cambios de estado. Los movimientos
de saldo y cupo en MS-PRG requieren la llamada REST idempotente de 17.6; estos
eventos no ejecutan movimientos presupuestarios.
Los contratos `RenovacionBecaAprobada` y `BecaActivadaNuevoPeriodo` se
encolan únicamente cuando la aprobación confirma la reserva por su puerto y
crea la beca sucesora. No se emiten desde solicitudes pendientes. La [prueba de RF-26](evidencia-rf26.md) verificó la reserva real.
La decisión `RENOVACION` de aprobación comparte `eventId` con el historial
`ACTIVA → RENOVADA`. La intención conserva la identidad, el rol y el nombre
del autor original. Un rechazo se audita sobre `SolicitudRenovacion` sin
cambiar el estado de la beca. El vencimiento con o sin solicitud emite
`BECA_FINALIZADA` con el identificador de la conclusión.

## Revocación definitiva (RF-22)

Una vez confirmados el consumo OTP y el movimiento financiero, MS-BEC
encola `BecaRevocadaDefinitivamente` con `estadoBeca = REVOCADA` y
`tipoCierre = REVOCACION_DEFINITIVA`. Por cada cuota cancelada en el
calendario vigente encola un `DesembolsoCancelado`. Las cuotas pagadas
se conservan. Si la respuesta remota es ambigua, la
[conciliación](desembolsos-api.md#revocacion-definitiva-rf-22) debe
resolverla antes del cierre local.

- MS-PLT utiliza `HechoHistorialBecario` con `tipoEntidad = BECA` y
  `estadoNuevo = REVOCADA` para notificar al becario y cerrar los plazos
  pendientes de la beca. Este aviso se origina en el historial. Procesar
  además el evento específico como otro aviso duplicaría la notificación.
- MS-AUD recibe el historial terminal y `DecisionAuditable` de tipo
  `REVOCACION`. La decisión reutiliza el `eventId` del cambio de historial.
  Cada consumidor deduplica sus propias entregas. El autor se conserva
  aunque el trabajo de conciliación termine la operación.
- Ni el código OTP ni la justificación libre se publican en estos eventos.

La finalización por revocación comparte el `eventId` de `BecaRevocadaDefinitivamente`, no el de la decisión. En pagos se comparte el identificador de `DesembolsoConfirmadoConOTP`. `DESEMBOLSO_REVERTIDO` permanece reservado por RN-BEC-04. Ni FALLIDO ni DEVUELTO revierten un pago confirmado. El reporte financiero RF-23 sigue usando exclusivamente los movimientos de MS-PRG.

## Evidencia local de RF-21 y RF-22

`CicloVidaExtremoAExtremoTests` y `CasosUsoCicloVidaBecaTests` verifican en
MS-BEC que la suspensión detiene las cuotas y publica
`DesembolsosBecaSuspendidos`, que la reanudación restaura las cuotas y publica
`DesembolsosBecaReanudados`, y que la revocación exige OTP, libera el saldo
pendiente, cancela cuotas futuras y publica `BecaRevocadaDefinitivamente` junto
con `DesembolsoCancelado`. Las pruebas de persistencia también cubren rollback
tras ACK incierto y recuperación con la misma clave sin volver a consumir OTP.
Además de los dobles, el [recorrido de RF-21](evidencia-rf.md#suspension-rf21)
verificó los movimientos con MS-PRG, los avisos con MS-PLT y, por separado,
la reentrega de historial y decisiones en MS-AUD. La conciliación conserva
el autor inicial. Suspender y reanudar requieren 2FA, pero no consumen OTP
de negocio. La [prueba complementaria](evidencia-rf.md#plazo-rf21) cubre el plazo de revisión de RF-21. La revocación se verifica en RF-22.

## Aporte de MS-BEC a RF-18 y RF-28

`HechoHistorialBecario` identifica cada beca por
`postulanteEstudianteId`, `programaBecaId`, `periodoAcademicoId` y
`cadenaBecaId`. MS-AUD puede indexar esas claves por `becaId` y asociar los
otros hitos de desembolso, seguimiento, renovación y pausa que publican ese
identificador. La beca sucesora conserva `cadenaBecaId` y el mismo
`postulanteEstudianteId`, de modo que se agrupan los periodos sin fusionar sus
estados individuales. La entrega de eventos puede ocurrir fuera de orden;
MS-AUD debe correlacionarlos por identificador y deduplicarlos por `eventId`.

MS-BEC no publica la identificación civil ni el código textual del periodo en
este evento. Si una consulta usa documento o código de periodo, MS-AUD debe
resolverlos mediante contratos autorizados con los servicios propietarios; no
debe leer la base de datos de MS-BEC. **Verificación E2E real completada (2026-12-23, `cerrar-rf18-historial-persona-int3`):** `MS-BEC (Outbox) → RabbitMQ → MS-AUD (Inbox + API)` proyectó 10 filas en `audit.evento_historial_becario`, 4 en `audit.registro_auditoria` y 1 en `audit.hecho_reporte_institucional` con `0` mensajes en colas `*_error`, idempotencia por `eventId` confirmada, `200 OK` en los 3 endpoints de `HistorialController` y constancias registradas en `audit.registro_acceso_consulta`. **RF-18** y **RF-28** quedan cerrados en los roadmaps.

## Reentrega e idempotencia de consumidores

MS-BEC mantiene el `eventId` del hecho de dominio al traducirlo al contrato y
lo entrega por Outbox con semántica *at-least-once*. Reentregar el mismo hecho
con el mismo `eventId` no significa una segunda decisión de negocio. MS-AUD y
MS-PLT deben confirmar la entrega repetida sin generar otra fila de historial,
otro correo ni otro plazo; la clave de Inbox es `eventId`. En MS-PLT, además,
`RegistroRecordatorio` debe respetar la unicidad
`(tipoPlazo, referenciaId, usuarioDestinatarioId, diasAnticipacion)` y no
enviar cuando el plazo esté cumplido, según RN-PLT-06.

Dos hechos distintos pueden describir un solo cambio visible al usuario:
`PausaBecaAprobada` y `DesembolsosBecaSuspendidos` tienen `eventId` diferentes
pero comparten correlación. MS-PLT debe definir una sola notificación para esa
acción. La fecha de revisión de una pausa viaja en `PausaBecaAprobada`; el
evento de suspensión asociado lleva `fechaRevisionProgramada: null` para no
abrir un plazo duplicado. Una suspensión indefinida tampoco inventa fecha.
`DesembolsosBecaReanudados` cierra la revisión de suspensión por
`suspensionId` según el [contrato de MS-PLT](../ms-plt/hitos-postulante-becario.md).
El plazo de pausa usa `pausaId` como referencia y se cierra mediante `BecaReactivadaTrasPausa`. MS-PLT aplica los días configurados de revisión de suspensión. [Pruebas de reentrega y cierre anticipado](evidencia-rf27.md).

## Consultas y mutaciones entre servicios

MS-BEC no consume eventos de catálogo de MS-PRG ni mantiene réplicas locales de
programa, arancel y convenio. DEC-08 exige consultar esos datos y ejecutar las
mutaciones presupuestarias mediante rutas REST internas. Los eventos publicados
por MS-BEC informan hechos de negocio a MS-AUD y MS-PLT; no sustituyen las
llamadas REST de reserva, activación, liberación ni movimiento presupuestario.
Los contratos HTTP esperados están en `identidad-integraciones.md` y requieren
validación con los equipos propietarios.

## Permanencia de RF-25

`EvaluacionPermanenciaRegistrada` identifica el programa para avisar a la
coordinación cuando hay incumplimiento. `ConsecuenciaPermanenciaAplicada`
identifica al postulante para que MS-PLT resuelva la cuenta por Keycloak.
Los mensajes académicos omiten notas, correo, texto libre y códigos OTP.
MS-AUD toma el contexto del historial de la beca y tolera los campos
aditivos. El llamado deja un hito académico sin transición de beca.
En suspensión y revocación la decisión auditable comparte el identificador
del hecho de historial, no el de la consecuencia. MS-PLT deduplica el aviso
por correlación y beca. Véanse los [consumidores de MS-PLT](../ms-plt/eventos-academicos-becas.md),
[historial de MS-AUD](../ms-aud/eventos.md) y [aceptación y pruebas de RF-25](evidencia-rf25.md#aceptación-funcional-de-rf-25).
