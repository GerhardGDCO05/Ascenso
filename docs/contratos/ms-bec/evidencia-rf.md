# Evidencia de pruebas por RF de MS-BEC

Esta matriz distingue las pruebas ejecutables dentro de MS-BEC de la aceptación
de contratos por los microservicios propietarios. Los dobles, WireMock y
Testcontainers prueban comportamiento local; no acreditan la respuesta de un
servicio desplegado ni los efectos de sus consumidores.

Los nombres de archivo de las tres columnas se resuelven desde
`Apps/services/ms-becas/tests/`. `Domain` significa `Ascenso.Becas.Domain.Tests`,
`Application` significa `Ascenso.Becas.Application.Tests` e `Integration`
significa `Ascenso.Becas.IntegrationTests`.

| RF | Camino feliz local | Error o compuerta local | Contrato local / aceptación externa pendiente |
| --- | --- | --- | --- |
| RF-15, emisión | `Integration/EndToEnd/OtorgamientoExtremoAExtremoTests.cs` | `Application/Otorgamiento/EmitirOfertaBecaHandlerTests.cs`, `Application/IntegracionEventos/EventosAuditoriaOtorgamientoTests.cs` | `Integration/Clientes/ClientesInternosTests.cs` (incluye `409 TRANSICION_ESTADO_RESERVA_INVALIDA`); contratos internos validados 1:1 contra `MS-POS` (PR `#115`), `MS-PRG` ([reservas-internas.md](../ms-prg/reservas-internas.md) y [evidencia-integracion.md](../ms-prg/evidencia-integracion.md) — Tarea 1.3 cerrada en `MS-PRG`), `MS-PLT` (`PeriodosAcademicosInternosController`) y `MS-AUD` (`DecisionAuditable`). |
| RF-16, respuesta de oferta | `Integration/EndToEnd/OtorgamientoExtremoAExtremoTests.cs` | `Application/Otorgamiento/AceptarOfertaBecaHandlerTests.cs` (desacoplado de `RF-19`), `Application/IntegracionEventos/EventosAuditoriaOtorgamientoTests.cs` | `Integration/Clientes/ClientesInternosTests.cs`; ciclo `/activar` y `/liberar` alineado 1:1 y cerrado en `MS-PRG` ([reservas-internas.md](../ms-prg/reservas-internas.md), [eventos.md](../ms-prg/eventos.md) — `MS-BEC` usa `/activar` síncrono sin consumir `PresupuestoProgramaConfirmado`), más publicación de `DecisionAuditable` y `HechoReportable` (`BECA_ACTIVADA`) hacia `MS-AUD`. |
| RF-17, compromiso | `Integration/Controllers/CompromisosControllerTests.cs` | `Domain/Otorgamiento/CompromisoBecarioTests.cs` | `Integration/OpenApi/OpenApiDocumentoTests.cs`; no requiere aceptación de otro MS para la firma local. |
| RF-18, historial por persona | `Application/IntegracionEventos/HechoHistorialBecarioTests.cs` | `Domain/Otorgamiento/HistorialEstadoBecaTests.cs` | `Integration/Mensajeria/MensajeriaRabbitMqTests.cs`; la publicación local y los dobles están cubiertos, pero falta evidencia actual de una sola fila ante reentrega y de consumidores reales MS-AUD. |
| RF-19, calendario | `Integration/Persistencia/CasosUsoDesembolsoTests.cs`, `Integration/Persistencia/GenerarCalendarioInicialTests.cs`, `Integration/Trabajos/ReconciliarCalendariosInicialesJobTests.cs` | `Domain/Desembolsos/CalendarioDesembolsoTests.cs`; pruebas de plan ausente, identidades/fechas contradictorias y reconciliación paginada sin bloquear otras becas | `Integration/Clientes/CalendarioYPlanProgramaClientTests.cs`; MS-PRG y MS-PLT ya publican rutas internas verificadas en sus servicios, pero falta la aceptación funcional conjunta y E2E real antes de cerrar RF-19. |
| RF-20, pago y datos de pago | `Integration/EndToEnd/DesembolsosExtremoAExtremoTests.cs` recorre fallo, devolución, reintentos, pago, replay idempotente y carrera confirmación–revocación | `Integration/Persistencia/CasosUsoDesembolsoTests.cs` cubre concurrencia; el E2E verifica `422 EXCEDE_OFERTA` y no duplica movimientos | Movimiento y OTP se simulan localmente; falta aceptar consumo en MS-PLT y asiento en MS-PRG. |
| RF-21, suspensión y reanudación | `Integration/EndToEnd/CicloVidaExtremoAExtremoTests.cs` y `Integration/Persistencia/CasosUsoCicloVidaBecaTests.cs` verifican cuotas, saldos, intención durable, rollback y reintento | El E2E verifica `409` al ejecutar una cuota suspendida y los endpoints documentan 2FA, alcance e idempotencia | Los movimientos se verifican mediante doble; falta movimiento real de MS-PRG. |
| RF-22, revocación | `Integration/EndToEnd/CicloVidaExtremoAExtremoTests.cs` verifica OTP, cuotas futuras canceladas, saldo y eventos; persistencia cubre ACK incierto sin reconsumir OTP | `Integration/Persistencia/CasosUsoCicloVidaBecaTests.cs` cubre OTP rechazado, compuerta financiera y rollback | Faltan consumo real de MS-PLT y liberación contable de MS-PRG. |
| RF-23, aporte financiero | `Integration/Persistencia/CasosUsoDesembolsoTests.cs` | `Integration/Controllers/DesembolsosControllerTests.cs` | MS-BEC debe registrar movimientos; el panel y exportación pertenecen a MS-PRG/MS-AUD. |
| RF-24, reporte académico | `Integration/EndToEnd/SeguimientoAcademicoExtremoAExtremoTests.cs` cubre reporte tardío | `Integration/Controllers/ReportesAcademicosControllerTests.cs` | Falta calendario oficial de MS-PRG y vínculo universidad-beca verificable para el actor universitario. |
| RF-25, permanencia | `Integration/EndToEnd/SeguimientoAcademicoExtremoAExtremoTests.cs` recorre evaluación, confirmación y suspensión/revocación | El E2E verifica `403` al becario; `Integration/Persistencia/SeguimientoAcademicoPersistenciaTests.cs` cubre OTP rechazado y fallo financiero | Falta aceptar el acuse de MS-PRG y la conciliación de OTP incierto con MS-PLT. |
| RF-26, renovación | `Integration/EndToEnd/RenovacionExtremoAExtremoTests.cs` (sucesora única y recuperación tras ACK) | `Application/Renovacion/EvaluadorElegibilidadRenovacionTests.cs` | `Integration/Clientes/ClientesInternosTests.cs`; los clientes de ventana/periodo son propuestas deshabilitadas y faltan plan, presupuesto, reserva y liberación oficiales de MS-PRG. |
| RF-27, pausa | `Integration/Persistencia/PausaAplazamientoPersistenciaTests.cs` | `Application/Pausas/CasosUsoPausaTests.cs` | `Integration/Clientes/PoliticaPausaProgramaClientTests.cs`; falta aceptación de la política y del movimiento por MS-PRG. |
| RF-28, aporte a línea de tiempo | `Application/IntegracionEventos/HechoHistorialBecarioTests.cs` | `Domain/Otorgamiento/HistorialEstadoBecaTests.cs` | `Integration/Mensajeria/MensajeriaRabbitMqTests.cs`; consulta y deduplicación pertenecen a MS-AUD. |
| RF-29, aporte a notificaciones | `Application/IntegracionEventos/HitosNotificacionTests.cs` | `Application/IntegracionEventos/EventosIntegracionTests.cs` rechaza un evento sin contrato; el error de envío pertenece a MS-PLT. | MS-PLT debe aceptar los hitos y probar el envío/deduplicación. |
| RF-30, aporte a recordatorios | `Application/IntegracionEventos/HitosNotificacionTests.cs` y pruebas de suspensión/pausa cubren hitos y fechas locales conocidas, no el recordatorio de MS-PLT. | `Integration/Trabajos/RevisarSuspensionesJobTests.cs` cubre revisión local y las suspensiones indefinidas no publican una fecha supuesta. | Falta acordar con MS-PLT el alta/cierre idempotente de plazos y el destinatario; las fechas oficiales de reporte/renovación dependen de MS-PRG. |

## Evidencia transversal que falta

- `Integration/EndToEnd/CicloBecaCompletoLocalTests.cs` recorre sobre la misma
  cadena de becas otorgamiento, compromiso, desembolso con OTP, suspensión,
  reanudación, reporte, renovación y solicitud, aprobación y reactivación de
  pausa de la sucesora tras un reporte nuevo favorable. Usa PostgreSQL y la
  API de MS-BEC, con WireMock y dobles de los servicios propietarios; por ello
  acredita coordinación local, no integración real.
- Los recorridos específicos de `DesembolsosExtremoAExtremoTests`,
  `CicloVidaExtremoAExtremoTests` y
  `SeguimientoAcademicoExtremoAExtremoTests` completan la evidencia local de
  16.14, 17.9 y 18.11 con API y PostgreSQL; sus respuestas externas se
  simulan y las tres tareas conservan pendiente su aceptación entre MS.
- Para cerrar la exigencia de contrato de la tarea 22.2, cada fila debe contar
  con aceptación del microservicio colaborador. Una prueba local que simula su
  respuesta no sustituye esa aceptación.
