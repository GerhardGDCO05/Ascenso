# Evidencia de pruebas por RF de MS-BEC

Esta matriz distingue las pruebas ejecutables dentro de MS-BEC de la aceptación
de contratos por los microservicios propietarios. Los dobles, WireMock y
Testcontainers prueban comportamiento local; no acreditan la respuesta de un
servicio desplegado ni los efectos de sus consumidores.

Los nombres de archivo de las tres columnas se resuelven desde
`Apps/services/ms-becas/tests/`. `Domain` significa `Ascenso.Becas.Domain.Tests`,
`Application` significa `Ascenso.Becas.Application.Tests` e `Integration`
significa `Ascenso.Becas.IntegrationTests`.

| RF | Camino feliz local | Error o compuerta local | Contrato y evidencia del colaborador |
| --- | --- | --- | --- |
| RF-15, emisión | `Integration/EndToEnd/OtorgamientoExtremoAExtremoTests.cs` | `Application/Otorgamiento/EmitirOfertaBecaHandlerTests.cs`, `Application/IntegracionEventos/EventosAuditoriaOtorgamientoTests.cs` | `Integration/Clientes/ClientesInternosTests.cs` (incluye `409 TRANSICION_ESTADO_RESERVA_INVALIDA`); contratos internos validados 1:1 contra `MS-POS` (PR `#115`), `MS-PRG` ([reservas-internas.md](../ms-prg/reservas-internas.md) y [evidencia-integracion.md](../ms-prg/evidencia-integracion.md) — Tarea 1.3 cerrada en `MS-PRG`), `MS-PLT` (`PeriodosAcademicosInternosController`) y `MS-AUD` (`DecisionAuditable`). |
| RF-16, respuesta de oferta | `Integration/EndToEnd/OtorgamientoExtremoAExtremoTests.cs` | `Application/Otorgamiento/AceptarOfertaBecaHandlerTests.cs` (desacoplado de `RF-19`), `Application/IntegracionEventos/EventosAuditoriaOtorgamientoTests.cs` | `Integration/Clientes/ClientesInternosTests.cs`; ciclo `/activar` y `/liberar` alineado 1:1 y cerrado en `MS-PRG` ([reservas-internas.md](../ms-prg/reservas-internas.md), [eventos.md](../ms-prg/eventos.md) — `MS-BEC` usa `/activar` síncrono sin consumir `PresupuestoProgramaConfirmado`), más publicación de `DecisionAuditable` y `HechoReportable` (`BECA_ACTIVADA`) hacia `MS-AUD`. |

### Decisión de consumo de `PresupuestoProgramaConfirmado` (Tarea 1.6)

La revisión formal de `MS-PRG` del 2026-12-27, documentada en
[`evidencia-integracion.md`](../ms-prg/evidencia-integracion.md) y respaldada
por [`eventos.md`](../ms-prg/eventos.md), confirma que `MS-BEC` **no es
consumidor** de `PresupuestoProgramaConfirmado`. Conforme a `DEC-08` y al DDD,
la activación presupuestaria se coordina por la respuesta síncrona de
`POST /internal/v1/programas/{programaBecaId}/reservas/{reservaId}/activar`,
con intención durable e `Idempotency-Key`. Por ese motivo no se agrega una
suscripción ni una deduplicación de `eventId` en MS-BEC para ese evento; queda
disponible para proyecciones analíticas o auditoría futura.

## Evidencia de identidad y realm (tareas 1.1 y 1.2)

La aceptación formal de MS-PLT/Identidad quedó registrada en [`acta-validacion-identidad-2026-12-28.md`](./acta-validacion-identidad-2026-12-28.md). El acta contiene la versión del realm, los nueve roles, los seis roles con 2FA, mappers y claims, audiencias, clientes S2S, enrolamiento TOTP por navegador, re-login con `amr=["password","totp"]` y ocho escenarios HTTP reales contra MS-BEC. Esta evidencia cierra únicamente las tareas 1.1 y 1.2; no sustituye las aceptaciones E2E específicas de los contratos de negocio posteriores.

## Evidencia de contrato de otorgamiento (tarea 1.3, cerrada)

La ejecución local actual verificó los contratos publicados sin modificar otros
microservicios:

- `MS-POS`: `GET /internal/v1/postulaciones/{id}/adjudicable` respondió `200`
  con `adjudicable=true`; `POST .../otorgar` respondió `204` y el replay con la
  misma `Idempotency-Key` respondió nuevamente `204`. La consulta posterior
  respondió `adjudicable=false` con `POSTULACION_YA_OTORGADA`.
- `MS-PRG`: el ciclo real `POST /reservas` → `/confirmar` → `/activar` →
  `/liberar` respondió `200` en cada transición; los replays fueron
  idempotentes y una clave reutilizada con payload diferente respondió `409
  IDEMPOTENCY_KEY_CONFLICTO`.
- MS-BEC ejecutó 54 pruebas focalizadas de clientes internos y otorgamiento,
  con 54 aprobadas y 0 fallidas.

La prueba focalizada
`RecuperaAckPerdidoDeOtorgarConservaIntencionYCreaUnaSolaBeca` agregó la
recuperación de ACK dentro de MS-BEC: conserva la intención, reintenta con la
misma identidad y termina con una sola beca y un solo evento. La aceptación
formal del equipo propietario de MS-POS quedó registrada en
[`acta-validacion-ms-pos-ack-2026-12-27.md`](./acta-validacion-ms-pos-ack-2026-12-27.md),
y la evidencia formal de MS-PRG está en
[`evidencia-integracion.md`](../ms-prg/evidencia-integracion.md). Con ambas
constancias y las pruebas de contrato en verde, la tarea 1.3 queda cerrada.

| RF-17, compromiso | `Integration/Controllers/CompromisosControllerTests.cs` | `Domain/Otorgamiento/CompromisoBecarioTests.cs` | `Integration/OpenApi/OpenApiDocumentoTests.cs`; no requiere aceptación de otro MS para la firma local. |
| RF-18, historial por persona | `Application/IntegracionEventos/HechoHistorialBecarioTests.cs` | `Domain/Otorgamiento/HistorialEstadoBecaTests.cs` | `Integration/Mensajeria/MensajeriaRabbitMqTests.cs`; ver [proyección y reentrega en MS-AUD](eventos.md#aporte-de-ms-bec-a-rf-18-y-rf-28). |
| RF-19, calendario | `Integration/Persistencia/CasosUsoDesembolsoTests.cs`, `Integration/Persistencia/GenerarCalendarioInicialTests.cs`, `Integration/Trabajos/ReconciliarCalendariosInicialesJobTests.cs` | `Domain/Desembolsos/CalendarioDesembolsoTests.cs`, plan ausente, discrepancias sin persistencia ni Outbox y reconciliación paginada | `Integration/Clientes/CalendarioYPlanProgramaClientTests.cs` y `Integration/Clientes/PlanNuevoPeriodoProgramaClientTests.cs` verifican ambos identificadores y fechas. [Recorrido real de 2.4](#periodos-24). |
| RF-19, programación manual y ejecución | `Integration/EndToEnd/DesembolsosExtremoAExtremoTests.cs` | HTTP `409` por discrepancia y `422 EXCEDE_OFERTA` por exceso de máximo, cuotas o ejecución | Regresión local con plan de prueba. No representa otra ejecución contra los proveedores reales. |
| RF-20, pago y datos de pago | `Integration/EndToEnd/DesembolsosExtremoAExtremoTests.cs` recorre fallo, devolución, reintentos, pago, replay idempotente y carrera confirmación–revocación | `Integration/Persistencia/CasosUsoDesembolsoTests.cs` cubre concurrencia; `Integration/Clientes/MovimientosPresupuestoProgramaClientTests.cs` valida acuse, huella y conciliación local | [Confirmación real y conciliación por clave](#conciliacion-rf20). Las pérdidas de respuesta se simulan localmente. |

<a id="conciliacion-rf20"></a>

### RF-20 — Evidencia de las tareas 2.1 y 2.2 del 2026-12-28

**Integración real previa.** El recorrido 2.5 documentado más abajo registró
un único pago de 1000 USD para `BECA-E2E-2026-25`. Las consultas S2S posteriores
devolvieron el recibo `CONSUMIDO` de MS-PLT y el movimiento `REGISTRADO` de
MS-PRG. Las pruebas directas de contrato verificaron además la repetición sin
duplicados, la consulta del acuse y el conflicto por cambio de payload en
MS-PRG. Las pruebas directas usaron datos preparados por SQL. Se distingue
ese ejercicio del pago confirmado por API con 2FA y OTP.

**2.1 — Movimiento presupuestario.** En PostgreSQL,
`RecuperaConfirmacionTrasAckInciertoConLaMismaClaveSinReconsumirOtp` verifica
la intención durable previa al consumo, la cuota en proceso tras el fallo y
un único pago después de dos ejecuciones del job. Con acuse recuperado no
se repite el POST. Si falta, se mantiene la clave original. La suite
`MovimientosPresupuestoProgramaClientTests` contrasta identidad, estado y huella
con el [contrato financiero](../ms-prg/movimientos-presupuesto.md).

**2.2 — OTP.** La misma prueba simula la pérdida del recibo y una primera
consulta pendiente. El job solo continúa tras recuperar el recibo vinculado,
sin un segundo consumo. `ClientesInternosTests` verifica con WireMock los
cuatro estados del [contrato OTP](../ms-plt/otp-consumo.md), JSON inválido,
recibos inconsistentes, conflictos, timeout y errores S2S.

**Regresión posterior a los ajustes.** Desde `Apps/services/ms-becas`,
`dotnet test Ascenso.Becas.sln --no-restore` aprobó 213 pruebas de dominio,
221 de aplicación, 8 de arquitectura y 678 de integración. Se omitió una
prueba del emulador de Firebase. Pasó `dotnet format Ascenso.Becas.sln --no-restore --verify-no-changes`.
Esta ejecución usó dobles de los proveedores y PostgreSQL aislado. No se
repitió el recorrido real ni se habilitaron las compuertas de producción.

<a id="destino-rf20"></a>

### RF-20 — Cuenta institucional y recuperación de autorizaciones

- **2.10.** `RegistroClientesContratosPropuestosTests` verifica que la cuenta
  institucional exige contrato habilitado y token de servicio.
  `CuentaInstitucionalProgramaClientTests` verifica las respuestas inválidas.
  `DesembolsosExtremoAExtremoTests.FallaDevuelveReintentaYConfirmaSinSuperarLaOferta`
  usa la API, PostgreSQL y el cliente HTTP de MS-BEC con MS-PRG simulado por
  WireMock. Verifica los tres intentos y la cuenta cifrada en cada uno.
- **2.11.** `CasosUsoDesembolsoTests.SoloLiberaLaIntencionConRechazoDefinitivoVinculado`
  usa PostgreSQL y el job de reconciliación. Cubre expiración y bloqueo,
  huella correcta y ajena, recuperación con otra autorización y un solo pago.
- **2.12. Integración real del 28 de diciembre de 2026.** Se verificó el
  [contrato aprobado por MS-PRG](../ms-prg/cuenta-institucional.md) en la rama
  `feature/rf20-confirmacion-pagos-otp-ms-beca`, base `d355182` con cambios
  locales. Se usaron Keycloak, MS-BEC, MS-PRG, MS-PLT, Mailpit, RabbitMQ y
  copias aisladas de PostgreSQL. El caso `BECA-E2E-RF20` partió de una beca
  activa y una cuota institucional de prueba. No hubo transferencia bancaria real.

| Paso | Resultado observado |
| --- | --- |
| Cuenta de MS-PRG | HTTP 200 con `ms-bec-internal`, 401 sin token, 403 con `ms-pos-internal`, 400 con UUID vacío y 404 con matrícula ajena, cuenta ausente o destino becario. |
| Reserva y ejecución | Reserva 201, confirmación y activación 200. Ejecución 200 `EN_PROCESO`. El destino almacenado coincidió con la cuenta de MS-PRG y se autenticó con AES-GCM y clave efímera. Se descartó la cuenta sintética distinta enviada en la solicitud. |
| Vencimiento | Tras 300 segundos, la API autenticada rechazó el primer OTP con 403 `OTP_EXPIRADO`. Sin pago, movimiento, recibo ni intención pendiente. |
| Recuperación y repetición | Nueva autorización 201. Dos confirmaciones con la misma clave devolvieron 200 `PAGADO_CONFIRMADO`. PostgreSQL registró un pago y un movimiento por 1.000 USD. El saldo comprometido pasó de 1.000 a 0 USD y el ejecutado de 2.000 a 3.000 USD. |
| Conciliación S2S | MS-PLT devolvió 200 `EXPIRADO` sin recibo y 200 `CONSUMIDO` con recibo coincidente. MS-PRG devolvió 200 `REGISTRADO` con la clave, referencia e identificador correctos. |

El recorrido anterior usó una página temporal. La entrada vacía del formulario
habitual reveló un 400 por validación redundante. La regresión posterior cubre
el mismo cuerpo HTTP con `cuentaDestinoCifrada` vacía, nula, omitida o ajena
en `DesembolsosExtremoAExtremoTests`, con PostgreSQL real y proveedores simulados.
La prueba local no certifica la custodia de claves de producción.

<a id="cierre-rf-19"></a>

### RF-19 — Cierre funcional del 2026-12-28

MS-BEC programa el calendario de cada becario activo según el plan oficial
del programa y limita los desembolsos al monto aprobado para el periodo.
El [recorrido real de 2.4](#periodos-24) verificó la generación automática
sin duplicados con MS-PRG y MS-PLT. Tras las correcciones 2.7 a 2.9, las
pruebas locales verificaron la programación manual, el límite de la oferta
y la identidad y fechas del periodo. El recorrido real no se repitió después
de esas correcciones. Las tareas 2.1 y 2.2 siguen abiertas para la confirmación
de pagos con movimiento presupuestario y OTP de RF-20.

### Evidencia técnica en vivo — recorrido 2.4/2.5 (2026-12-28)

Se realizaron pruebas separadas con servicios reales, PostgreSQL y datos locales.

- MS-BEC creó mediante el job `reconciliar-calendarios-iniciales` un único
  calendario `PROGRAMADO` para la beca
  `01a2bb00-1234-7abc-8def-0123456789ab` y el período
  `44444444-4444-4444-8444-444444444444` (`1000.00`, una cuota). La segunda
  ejecución mantuvo el conteo en `1`, confirmando idempotencia.
- `PlanDesembolsoProgramaClient` consultó MS-PRG en vivo (`200 OK`, plan
  mensual, cuota de `1000.00`) y contrastó el periodo con MS-PLT en
  vivo (`200 OK`, período `VIGENTE`).
- Una llamada HTTP directa con la identidad de servicio registró un movimiento
  de prueba con referencia al calendario tras preparar el saldo por SQL en
  MS-PRG (`200 REGISTRADO`), repitió la misma clave sin duplicar el
  `movimientoId`, recuperó el ACK con `GET .../por-clave/...` y obtuvo `409
  IDEMPOTENCY_KEY_CONFLICTO` al cambiar el payload.
- `OtpClient` de MS-BEC consumió una autorización sembrada por SQL en MS-PLT
  para el recurso `BECA` con una huella de prueba y recibió el
  recibo `01a2baa5-bc56-7c61-8d4d-ef827ce24af6`; el replay devolvió el mismo
  recibo y la conciliación devolvió `estado=CONSUMIDO`.

<a id="periodos-24"></a>

#### 2.4 — Calendario inicial y aceptación de ambos proveedores

**Cierre de MS-BEC el 28 de diciembre de 2026.** Se recibió la aceptación
del [plan de MS-PRG](../ms-prg/evidencia-integracion.md) y la del periodo
institucional de MS-PLT. El recorrido real del job y su segunda ejecución
sin duplicados se detallan arriba.

**Constancia de MS-PLT aportada por el equipo a través de Gerhard.**
David Yépez, responsable de MS-PLT, aprobó el 2026-12-28 el
[contrato de periodos](../ms-plt/periodos-academicos.md) para cerrar 2.4.
Se verificó que el contenido del PR #165 (`574e6635`) coincide con el de
`ea2164a1` y el de la base revisada `3389595`.

El dictamen cubre `GET /internal/v1/periodos-academicos/{periodoAcademicoId}`:

- `PeriodoAcademicoInternoDto` con `id == periodoAcademicoId`, `codigo`,
  `nombre`, `ordenSecuencia`, `fechaInicio`, `fechaFin`, `estado` y `esActual`.
- Estados `PROGRAMADO`, `VIGENTE` y `FINALIZADO`, incluida la consulta por ID
  de periodos no actuales con `esActual: false`.
- Política S2S `ServicioInterno`, audiencia `ascenso-api` y cliente `ms-bec-internal`.
- HTTP 200, 400 para UUID vacío, 401, 403, 404 con
  `PERIODO_ACADEMICO_NO_ENCONTRADO` y 500.

**Verificación técnica previa de MS-BEC**

28 de diciembre de 2026, 04:05 UTC. Revisión técnica realizada por Codex a
petición de Gerhard para 2.4, sobre el árbol local con base `3389595` y
[contrato de MS-PLT](../ms-plt/periodos-academicos.md) publicado en `ba0c22f`.

Se consultó `GET /internal/v1/periodos-academicos/{periodoAcademicoId}`
en el puerto 5170 con Keycloak local y audiencia `ascenso-api`.

| Caso | Resultado observado |
| --- | --- |
| `ms-bec-internal`, periodo `44444444-4444-4444-8444-444444444444` | 200, ambos ID iguales al solicitado, 2026-01-01 a 2026-12-31, VIGENTE, esActual=true |
| UUID vacío | 400 SOLICITUD_INVALIDA, application/problem+json |
| Sin token / cliente válido fuera de la lista local | 401 / 403 |
| Segmento no UUID | 404 de enrutamiento |
| UUID inexistente `11111111-1111-4111-8111-111111111111` | 404 PERIODO_ACADEMICO_NO_ENCONTRADO, application/json incluso solicitando application/problem+json |

El 404 de dominio difiere del tipo de contenido exigido en la sección 4.
La observación permanece abierta en el proveedor. Para 2.4,
`PlanDesembolsoProgramaClient.ValidarPeriodoInstitucionalAsync` rechaza
cualquier estado distinto de 200 antes de deserializar el cuerpo. El tipo
de contenido del error no afecta a la decisión de impedir el calendario.
MS-PLT debe alinear la serialización de `ManejadorExcepcionesDominio` con el
contrato o acordar una revisión explícita. Repetir la petición y comprobar
estado, código y Content-Type. No se provocó una caída de PostgreSQL para el 500.

Pruebas ejecutadas con `dotnet test --no-restore` en los respectivos proyectos
de integración:

- MS-PLT, filtro `FullyQualifiedName~PeriodosAcademicosControllerTests`, 17/17.
  Incluye PROGRAMADO y FINALIZADO por ID con esActual=false. Estos dos casos
  se verificaron en pruebas de integración, no en la instancia del puerto 5170.
- MS-BEC, filtro `FullyQualifiedName~GenerarCalendarioInicialTests|FullyQualifiedName~ReconciliarCalendariosInicialesJobTests|FullyQualifiedName~CalendarioYPlanProgramaClientTests`,
  15/15. Incluye datos ausentes, identidad incorrecta, fechas fuera del periodo,
  paginación e idempotencia.

<a id="rf19-e2e-25"></a>

#### 2.5 — API de usuario con datos de prueba y servicios locales reales

Para `BECA-E2E-2026-25` se prepararon la beca, la oferta y la cuenta ficticia
como datos locales. MS-PRG creó, confirmó y activó por API la reserva
`01a2bab8-bf38-7053-87af-6e8cf8be2014` de 1000 USD. Hangfire generó el
calendario `01a2babb-dad0-7164-99ea-f4bdc3e706da`. Tras el rechazo por falta
de segundo factor, la prueba desde el navegador obtuvo `422 EXCEDE_OFERTA`
al programar 1001 USD. Para la cuota 1, cada ejecución de 1000 USD pasó por
`EN_PROCESO`. Se registró y resolvió cada incidencia antes del reintento.

| Intento | Referencia | Estado observado en PostgreSQL | Incidencia | Vigente |
| --- | --- | --- | --- | --- |
| 1 | `REF-FALLO-025` | FALLIDO | RESUELTA | No |
| 2 | `REF-DEVOLUCION-025` | DEVUELTO | RESUELTA | No |
| 3 | `REF-CONFIRMACION-025` | PAGADO_CONFIRMADO | Sin incidencia | Sí |

Antes de confirmar, el intento vigente era `01a2bac2-21b9-76dd-a860-f06ae91bbb54`.
MS-BEC registraba 0 USD desembolsados y MS-PRG no tenía movimientos de esta
beca. El POST de confirmación con 2FA y OTP devolvió 200 y quedó registrado
como `COMPLETADA`. Se comprobó en PostgreSQL un único intento vigente pagado,
1000 USD desembolsados en la beca, ninguna intención financiera pendiente
y un único movimiento de confirmación por 1000 USD en MS-PRG.

Verificación posterior de solo lectura con la identidad S2S de MS-BEC:

- MS-PLT, `GET /internal/v1/otp/consumos/otp-01a2bac469b27f1ea69000aeddddc109`:
  `CONSUMIDO`, recibo `01a2bac4-cb14-7f71-b04a-8e36d2635085`. La autorización
  coincide con la almacenada en la cuota. De dos solicitudes de código para
  ese recurso solo una se consumió. La otra figuraba pendiente, sin recibo.
- MS-PRG, `GET /internal/v1/programas/11111111-1111-4111-8111-111111111111/movimientos-presupuesto/por-clave/desembolso-confirmado-01a2bac221b976dda860f06ae91bbb54`:
  `REGISTRADO`, movimiento `01a2bac4-cc76-7e50-9a4b-8ca17458fc7c` con referencia
  al ID del tercer intento. Estas consultas no reenvían el OTP.

**Concurrencia en BECA-E2E-2026-26.** Se activó otra reserva de 1000 USD
por API (`01a2babf-f635-7e99-a59c-3bdb5b82975f`). Hangfire generó el calendario
`01a2bac0-6b83-77f4-9766-7b7b4254d4fa`. Tras registrar la ejecución, el primer
par de solicitudes obtuvo dos rechazos por OTP inválido, sin efectos financieros.
Con autorizaciones nuevas se enviaron en paralelo la revocación y la confirmación
de la cuota. Resultado a las 03:56 UTC del 28 de diciembre de 2026:

- MS-BEC devolvió 200 al revocar y `409 CONFLICTO_OPERACION` al confirmar.
  Beca `REVOCADA`, desembolsado 0 USD. La cuota ya iniciada
  `01a2bac0-6b83-7eaf-880f-2c284f52d8e2` conservó `EN_PROCESO`, sin fecha
  de confirmación ni autorización aplicada. Ninguna intención financiera pendiente.
- MS-PLT consumió la autorización de revocación una sola vez, recibo
  `01a2baca-9929-71a6-9162-ef07639e2126`. La autorización de pago
  `01a2baca-23fe-75f2-a304-7c6ee93128cc` permaneció pendiente sin recibo.
- MS-PRG registró un único movimiento `REVOCACION_BECA` de 1000 USD
  (`01a2baca-9971-76e4-a663-a28d20b6f01e`) y cero pagos de esta beca.
  El saldo comprometido activo pasó de 1000 a 0 USD y el ejecutado del
  programa se mantuvo en 2000 USD, incluidos 1000 de una prueba anterior.
  La reserva conserva el estado ACTIVADA tras la liquidación por movimiento
  terminal. No se solicita otra liberación.

**Reproducción sin páginas auxiliares.** Usar dos becas nuevas y activas de un
programa de prueba autorizado, cada una con reserva activada, cuenta ficticia y
una cuota de 1000 USD. Iniciar sesión como coordinador con segundo factor.

1. En `/becas/desembolsos`, seleccionar la primera beca. Comprobar que se rechaza
   un monto superior a la oferta. Registrar una ejecución fallida, resolver la
   incidencia y reintentar. Registrar una devolución, resolverla y confirmar
   el tercer intento de 1000 USD con su OTP. Verificar un único pago y recibo.
2. Para la segunda beca, preparar una ejecución pendiente de confirmación.
   Con el [contrato de desembolsos](desembolsos-api.md) y la [API de becas](openapi.json),
   solicitar un OTP por operación y enviar concurrentemente la revocación y
   la confirmación de cuota desde dos clientes autenticados de prueba. Usar
   las referencias actuales y claves de idempotencia distintas. Cuando la
   revocación obtiene primero el bloqueo, comprobar el rechazo del pago con
   409, un solo movimiento de revocación y ningún recibo de pago.
3. Comparar los movimientos y saldos con las evidencias anteriores. No reutilizar
   becas procesadas ni guardar códigos. La prueba automatizada siguiente permite
   reproducir el orden del bloqueo de forma determinista.

Control local con PostgreSQL y dobles externos, 3/3 pruebas correctas desde
`Apps/services/ms-becas`:

```bash
dotnet test tests/Ascenso.Becas.IntegrationTests --filter 'FullyQualifiedName~DesembolsosExtremoAExtremoTests|FullyQualifiedName~RevocacionQueObtieneElBloqueoPrimeroImpideConfirmarYConsumirOtp'
```

| RF | Camino feliz local | Error o compuerta local | Contrato y evidencia del colaborador |
| --- | --- | --- | --- |
| RF-21, suspensión y reanudación | `CicloVidaExtremoAExtremoTests`, `CasosUsoCicloVidaBecaTests`, `DetalleSuspensionTests` y `RevisarSuspensionesJobTests` | Dos ciclos con 2FA, bloqueo de pago, recuperación de acuse, avisos y auditoría con reentrega | [Prueba real](#suspension-rf21). [Plazo verificado en MS-PLT](#plazo-rf21). |
| RF-22, revocación | `Integration/EndToEnd/CicloVidaExtremoAExtremoTests.cs` verifica OTP, cuotas futuras canceladas, saldo y eventos; persistencia cubre ACK incierto sin reconsumir OTP | `Integration/Persistencia/CasosUsoCicloVidaBecaTests.cs` cubre OTP rechazado, compuerta financiera y rollback | [Revocación real, recuperación y reentrega](#revocacion-rf22). |
| RF-23, aporte financiero | `Integration/Persistencia/CasosUsoDesembolsoTests.cs` | `Integration/Controllers/DesembolsosControllerTests.cs` | MS-BEC debe registrar movimientos; el panel y exportación pertenecen a MS-PRG/MS-AUD. |
| RF-24, reporte académico | [Recorrido de ambas fuentes, calendario, alerta y auditoría](evidencia-rf24.md) | `ReportesAcademicosControllerTests`, `SeguimientoAcademicoPersistenciaTests`, `CalendarioYPlanProgramaClientTests` | [Aceptado el 2026-12-28](evidencia-rf24.md#aceptación-funcional-de-rf-24). Identidad compartida local, portal, acuse, alerta, recordatorio, cierre y deduplicación verificados. |
| RF-25, permanencia | [Cinco escenarios con los cuatro servicios](evidencia-rf25.md), consulta del titular y efectos financieros | Acceso ajeno denegado, rechazo y conciliación OTP, fallo financiero y reentrega de 28 mensajes sin duplicados | [Aceptación de MS-PLT y MS-AUD por delegación](evidencia-rf25.md#aceptación-funcional-de-rf-25) registrada el 28 de diciembre de 2026. Tarea 4.5 cerrada. |
| RF-26, renovación | `Integration/EndToEnd/RenovacionExtremoAExtremoTests.cs` (sucesora única y recuperación tras ACK) | `Application/Renovacion/EvaluadorElegibilidadRenovacionTests.cs` | `Integration/Clientes/ClientesInternosTests.cs`; [aceptación delegada de MS-PRG y MS-PLT](evidencia-rf26.md#aceptación-funcional-de-rf-26) con reserva, conclusión y recordatorio verificados. |
| RF-27, pausa | `Integration/Persistencia/PausaAplazamientoPersistenciaTests.cs` | `Application/Pausas/CasosUsoPausaTests.cs` | `Integration/Clientes/PoliticaPausaProgramaClientTests.cs`; [política, movimientos, plazo, correo y auditoría](evidencia-rf27.md). |
| RF-28, aporte a línea de tiempo | `Application/IntegracionEventos/HechoHistorialBecarioTests.cs` | `Domain/Otorgamiento/HistorialEstadoBecaTests.cs` | `Integration/Mensajeria/MensajeriaRabbitMqTests.cs`; consulta y deduplicación pertenecen a MS-AUD. |
| RF-29, aporte a notificaciones | `Application/IntegracionEventos/HitosNotificacionTests.cs` | `Application/IntegracionEventos/EventosIntegracionTests.cs` rechaza un evento sin contrato; el error de envío pertenece a MS-PLT. | [Reentrega y correo](evidencia-rf27.md) y [avisos académicos](evidencia-rf25.md). |
| RF-30, aporte a recordatorios | `Application/IntegracionEventos/HitosNotificacionTests.cs` y pruebas de suspensión/pausa cubren hitos y fechas locales conocidas, no el recordatorio de MS-PLT. | `Integration/Trabajos/RevisarSuspensionesJobTests.cs` cubre revisión local y las suspensiones indefinidas no publican una fecha supuesta. | [Reporte](evidencia-rf24.md), [renovación](evidencia-rf26.md) y [pausa](evidencia-rf27.md) con MS-PLT. |

## Verificación transversal del 28 de diciembre de 2026

Sobre la base `f46c9b4` con RF-27, la compilación Release con advertencias como errores y la verificación de formato de MS-BEC pasaron. Las soluciones de MS-PRG y MS-PLT también pasaron la verificación de formato.

| Suite de MS-BEC | Correctas | Fallidas | Omitidas |
| --- | ---: | ---: | ---: |
| Domain | 215 | 0 | 0 |
| Application | 224 | 0 | 0 |
| Architecture | 8 | 0 | 0 |
| Integration | 766 | 0 | 1 |

La prueba opcional del emulador Firebase se omitió por configuración. No se verificó una cuenta de almacenamiento externa. Con `dotnet test -c Release --no-build --collect:"XPlat Code Coverage;Format=cobertura"` y `scripts/verify_coverage.py` desde MS-BEC, las cuatro salidas combinadas dieron **10.060 de 11.335 líneas (88,75 %)** en Domain y Application. El umbral es 80 %.

**Ciclo local.** `Integration/EndToEnd/CicloBecaCompletoLocalTests.cs` conserva la misma cadena desde otorgamiento y compromiso hasta pago, suspensión, reanudación, reporte, renovación y pausa con reactivación. La API y PostgreSQL son reales. Los colaboradores se sustituyen por dobles y WireMock, incluidos los 503 y reintentos de pausa.

**Integración real por tramos.** [MS-POS y recuperación de ACK](acta-validacion-ms-pos-ack-2026-12-27.md), [identidad](acta-validacion-identidad-2026-12-28.md), [calendario](#periodos-24), [pago y OTP](#conciliacion-rf20), [suspensión](#suspension-rf21), [revocación](#revocacion-rf22), [reporte financiero](../ms-aud/evidencia-rf23.md), [reportes](evidencia-rf24.md), [permanencia](evidencia-rf25.md), [renovación](evidencia-rf26.md) y [pausa](evidencia-rf27.md). Estas ejecuciones acreditan los contratos de los respectivos servicios con distintos datos de prueba. No constituyen una única ejecución de los cinco servicios desde la postulación hasta la reactivación.

La sincronización y el archivado de `rf19-rf27-int4-msbeca` requieren completar el cambio, verificar las aceptaciones y validar OpenSpec en modo estricto. El bootstrap archivado se conserva intacto.

## RF-21 · Suspensión y reanudación, 2026-12-28

Entorno local aislado sobre la base `6a8ba88` con los cambios de RF-21.
Se preparó una beca sintética activa con calendario y cuota programada en
PostgreSQL. Se reservó, confirmó y activó el compromiso de prueba por la API
de MS-PRG. El recorrido inició en la beca activa, sin transferencia bancaria.
La compuerta de movimientos se habilitó únicamente en el proceso de prueba.

### API de usuario y MS-PRG

Con Keycloak y segundo factor, el usuario coordinador ejecutó desde una página
temporal a través del BFF las operaciones de la beca
`01a2bd21-2026-7000-8000-000000000020` entre 06:03 y 06:04 UTC.

| Comprobación | Resultado observado |
| --- | --- |
| Sin revisión y sin marca indefinida | HTTP 400 antes del movimiento |
| Pérdida del primer acuse | El intermediario local descartó el 200 real del POST de MS-PRG. MS-BEC respondió 503 y mantuvo ACTIVA, PROGRAMADO y una intención. MS-PRG ya tenía 1.000 USD en suspendidas y un cupo suspendido. |
| Recuperación | GET por clave 200, sin segundo POST financiero. La transición conservó la correlación original `92659284-511b-4ce3-86f3-619ce48102cc`. |
| Revisión 2027-01-10 e indefinida sin fecha | Suspensiones `01a2bb3f-56d6-7295-bcfd-47d6d8fc9d86` y `01a2bb3f-6a8c-77ec-aa32-8b39b3908270`. El detalle devolvió motivo, requisitos y modalidad correctos. Ambas quedaron LEVANTADA. |
| Pago y reanudación | En ambos ciclos SUSPENDIDA y cuota SUSPENDIDO, ejecución 409, reanudación 200. Los reenvíos con la misma clave devolvieron 200 sin repetir la transición. |
| Estado final | ACTIVA, cuota PROGRAMADO, habilitada, cero intenciones. Dos SUSPENSION_BECA y dos REANUDACION_BECA de 1.000 USD. Bolsas activa/suspendida 1.000/0 USD y cupos ocupados/suspendidos 2/0 como al inicio. Cuatro transiciones sin OTP de negocio. |

La prueba de titularidad y denegación a terceros se ejecutó por separado con
la API y PostgreSQL en `DetalleSuspensionTests`. El recorrido del coordinador
verificó el DTO, no el acceso de un becario desde su navegador.

### Notificaciones y plazos

MS-PLT procesó cuatro `HechoHistorialBecario` en RabbitMQ. Se reenviaron
con otro `messageId` y el mismo `eventId` (ocho acuses). Los identificadores
fueron `01a2bb3f-56d6-776d-a9f3-c8aae55313b3`, `01a2bb3f-67c6-7180-b88b-333cde09d256`,
`01a2bb3f-6a8c-76cb-b5b1-90a834903f26` y `01a2bb3f-78ac-75b3-b5fa-50af6de67e79`.
Hubo dos avisos de suspensión y dos de reactivación por correo y bandeja,
un intento por aviso. Mailpit pasó de 9 a 13 y se mantuvo en 13 al reenviar.
La bandeja enlaza a `/mis-becas`. Los correos remiten al detalle privado.
No quedaron mensajes pendientes, en error o descartados en el consumidor.

En la primera corrida, anterior a la implementación de 3.8, hubo cero
plazos para la beca. La prueba de revisión se realizó por separado tras
actualizar el consumidor de MS-PLT.

### Auditoría en recorrido independiente

En la prueba de la beca `01a2bb3c-77ee-7fc1-99dc-636a790809a5`, con doble
financiero, PostgreSQL y Outbox reales, se capturaron cuatro mensajes
de historial y decisión para los eventos `01a2bb3c-7f06-7ee0-aa45-6ced86f744a3`
y `01a2bb3c-b051-7d37-80f7-2357fdc2f732`. Cada sobre se entregó dos veces
al RabbitMQ aislado de MS-AUD. Una fila por evento en historial, registro de
auditoría e indicadores, con rol DIRECCION y sin OTP. Hubo dos reintentos
por concurrencia (23505) resueltos por el consumidor. Las tres colas quedaron
vacías, sin mensajes de error ni descartados. La prueba no acredita el resto
del catálogo de 7.4 ni constituye aprobación formal de otros equipos.


<a id="plazo-rf21"></a>
### Cierre de 3.8 · Revisión de suspensión, 2026-12-28

El solicitante confirmó la aprobación del equipo de MS-PLT del [contrato de
revisión](../ms-plt/hitos-postulante-becario.md). Se conserva el identificador
de suspensión y la fecha comunicada por MS-BEC. El aviso del historial y el
recordatorio preventivo son operaciones distintas.

- `RevisionSuspensionRabbitMqTests` ejecutó nueve entregas del contrato con
  el consumidor de MS-PLT, RabbitMQ 4, PostgreSQL 17 migrado y Mailpit en
  contenedores. Se usaron reloj controlado y un resolvedor de identidad de prueba.
- Una apertura repetida por identificador de evento y por referencia lógica
  dejó un único plazo para el sujeto del titular. Dos ejecuciones del trabajo
  a siete días produjeron un registro, una notificación interna y un único
  correo. Se verificaron destinatario, asunto y vínculo a `/mis-becas`.
- Dos entregas de la reanudación cerraron la revisión. A dos días del
  vencimiento no se envió otro aviso. La apertura tardía, la suspensión
  indefinida y el cierre anterior a la apertura no dejaron plazos pendientes.
- En una segunda corrida temporal se sustituyeron los sobres de prueba por
  publicación MassTransit con los tipos compilados de MS-BEC y se resolvió el
  destinatario en Keycloak local. Pasaron las mismas comprobaciones. Se
  preparó la proyección de la beca en el entorno aislado y se invocó
  directamente el trabajo de producción con reloj controlado. El recorrido
  de la API de usuario con 2FA se documenta arriba y fue independiente.
- El controlador permitió cambiar los días y desactivar la revisión para
  un programa. La suite de MS-PLT pasó 761 pruebas (273 de dominio, 295 de
  aplicación, 13 de arquitectura y 180 de integración), sin omisiones.
  TypeScript y ESLint validaron el selector de Administración.

Este cierre se limita a RF-21. No acredita los demás plazos de RF-30 ni la
revocación de RF-22. La migración se probó en bases temporales.

<a id="revocacion-rf22"></a>
## RF-22 · Revocación definitiva, 2026-12-28

Prueba local de 06:47 a 06:49 UTC sobre la base `6575167` con los cambios de RF-22.
Se usaron bases PostgreSQL aisladas, Keycloak con TOTP, MS-BEC, MS-PLT, MS-PRG,
MS-AUD, RabbitMQ y Mailpit. La beca activa y la cuota programada eran datos
sintéticos. La reserva se creó, confirmó y activó por API en MS-PRG.
La prueba comienza después de la adjudicación, sin una nueva operación de MS-POS.
Las compuertas se habilitaron solo para estos procesos.

- Beca `01a2bd22-2026-7000-8000-000000000020`, cuota 1 de 1.000 USD.
- Correlación en historial y MS-PRG `384dea16-b361-4f70-90c3-88cb9213de96`.
- Clave financiera `revocacion-01a2bd22202670008000000000000020-2`.

| Paso | Evidencia |
| --- | --- |
| Autorización | El coordinador consultó la beca (200) y solicitó `REVOCAR_BECA` (201). Se envió una sola revocación por la API con justificación y OTP. |
| Respuesta de MS-PLT perdida | Un intermediario local descartó el 200 de consumo y el primer 200 de consulta. El siguiente GET recuperó el recibo. Hubo un solo POST de consumo. Dos consultas adicionales devolvieron el mismo recibo `CONSUMIDO`. |
| Respuesta de MS-PRG perdida | Tras descartar el 200 del registro, la API devolvió 503. MS-BEC mantuvo ACTIVA, cuota PROGRAMADO y una intención con recibo. MS-PRG ya había liberado 1.000 USD y un cupo. |
| Recuperación automática | Hangfire consultó por clave (200), sin un nuevo POST. La beca pasó de ACTIVA a REVOCADA irreversible, saldo 0, desembolsos deshabilitados, cuota CANCELADO y cero intenciones pendientes. |
| Idempotencia de MS-PRG | Una prueba independiente repitió el POST `REVOCACION` de 1.000 USD con la misma clave y recuperó el movimiento `01a2bb67-7bb7-7b54-86a9-e87f29eef52f` (200). Con 999 USD recibió 409. Quedó una fila `REVOCACION_BECA`, saldo activo de 1.000 a 0, cupos ocupados de 2 a 1 y ejecutado constante en 2.000 USD. |
| Reentrega | Se publicaron nuevamente el historial y la decisión con otros `messageId` y el mismo `eventId` `01a2bb67-fadc-75d6-a90b-1897cae80e12`. Los tres consumidores registraron dos acuses cada uno, sin mensajes en espera ni colas de error. |
| Efectos | MS-AUD persistió un historial terminal y una decisión `REVOCACION` con rol COORDINADOR_PROGRAMA y marca OTP. MS-PLT registró un aviso `BECA_FINALIZADA` por correo y bandeja, un intento de envío. Mailpit permaneció en 15 mensajes al repetir. |

`CasosUsoCicloVidaBecaTests` cubre por separado la caída que impide también
la consulta inmediata de OTP, su recuperación por el job, la expiración y el
bloqueo con huella verificada, así como la liberación de 1.400 tras pagar 100
de 1.500. `MovimientosPresupuestoProgramaClientTests` verifica el contrato HTTP
con WireMock y `MensajeriaRabbitMqTests` verifica la publicación de
`BecaRevocadaDefinitivamente`. La ejecución de MS-BEC registró 213 pruebas
de dominio, 222 de aplicación, 8 de arquitectura y 708 de integración aprobadas.
Se omitió la prueba opcional de Firebase. Esta evidencia acredita el recorrido
técnico local, sin atribuir aprobaciones administrativas a otros equipos.
