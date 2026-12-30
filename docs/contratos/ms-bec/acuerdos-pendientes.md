# Acuerdos de integración pendientes de MS-BEC

**Estado de este documento: propuesta de MS-BEC, no aceptación de los servicios
propietarios.** El [DDD](../../Explicacion_del_DDD_V7.md) y el PRD gobiernan el
comportamiento. Las rutas no fijadas por ellos son candidatas para revisión;
ninguna bandera de contrato debe habilitarse en producción antes de probar el
esquema y los errores con el proveedor real. MS-BEC no modifica datos maestros
de otro contexto ni conserva tablas espejo de MS-PRG (DEC-08).

## Evidencia de la sección 2 (desembolsos)

La documentación y OpenAPI de MS-BEC están alineadas con la implementación
actual: las rutas, códigos HTTP, ocho enumeraciones, compuertas financieras,
OTP, claves de idempotencia y ejemplos no sensibles se verifican en las
pruebas de controladores y de documento OpenAPI. La E2E local también verifica
replay idempotente y carrera confirmación--revocación.

El [recorrido de confirmación](evidencia-rf.md#conciliacion-rf20) verificó el
movimiento en MS-PRG y el recibo en MS-PLT. Las banderas se mantienen en
`false` por defecto. La validación de este recorrido no habilita producción
ni acredita los flujos restantes del ciclo de vida.

## Reglas comunes

- REST interno: `/internal/v1/...`, token de servicio de Keycloak,
  `X-Correlation-ID`, límite de 3 segundos y fallo cerrado. Todo `POST` lleva
  `Idempotency-Key` estable por operación. Las respuestas vacías, malformadas,
  de otra entidad o ambiguas no confirman una mutación.
- Las fechas de negocio se envían como `YYYY-MM-DD`; las marcas de tiempo de
  eventos como UTC. Los identificadores son UUID. No se incluyen OTP, cuentas
  bancarias, nombres, documentos civiles, notas académicas ni texto libre de
  justificación en eventos de integración.
- Un `404` de una consulta de configuración significa que el dato oficial no
  está disponible y bloquea el caso de uso. Un error remoto o una respuesta
  inválida produce `503`; MS-BEC no calcula un valor sustituto.
- La entrega de eventos usa el Outbox de MS-BEC y el Inbox por `eventId` de
  cada consumidor. Un ACK HTTP perdido se recupera con la misma clave de
  idempotencia o con una consulta de estado acordada, nunca por una segunda
  operación financiera distinta.

## MS-PRG: calendario académico y plan de desembolsos

El DDD define `CalendarioAcademicoPrograma` con `programaBecaId`,
`periodoAcademicoId`, `fechaLimiteReporteAcademico`,
`ventanaRenovacionInicio`, `ventanaRenovacionFin` y `activo`. Define también
el calendario de desembolsos de MS-BEC con `frecuencia`, `destinatario`,
`fechaInicio`, `fechaFin` y cuotas numeradas con fecha y monto. MS-PRG ya
publica las dos consultas internas siguientes. MS-BEC acepta el calendario
para [RF-24](evidencia-rf24.md#aceptación-funcional-de-rf-24). El plan de
desembolsos tiene su propia evidencia en la tarea 2.4.

| Consulta | Respuesta `200` requerida | Puerto consumidor |
| :--- | :--- | :--- |
| `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoAcademicoId}/calendario-academico` | `programaBecaId`, `periodoAcademicoId`, `fechaLimiteReporteAcademico`, `activo: true` | `ICalendarioAcademicoPrograma` (18.7/21.4) |
| `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoAcademicoId}/plan-desembolsos` | `programaBecaId`, `periodoAcademicoId`, `frecuencia`, `destinatario`, `fechaInicio`, `fechaFin`, `cuotas[]` | `IPlanDesembolsoPrograma` (16.3/16.14) |

Ejemplo del plan:

```json
{
  "programaBecaId": "019abcde-0000-7000-8000-000000000001",
  "periodoAcademicoId": "019abcde-0000-7000-8000-000000000002",
  "frecuencia": "MENSUAL",
  "destinatario": "BECARIO",
  "fechaInicio": "2027-01-01",
  "fechaFin": "2027-06-30",
  "cuotas": [
    {"numeroCuota": 1, "fechaProgramada": "2027-02-01", "monto": 40.00}
  ]
}
```

Los códigos que MS-BEC reconoce son `MENSUAL`/`SEMESTRAL` y
`BECARIO`/`INSTITUCION`; MS-PRG los publica en su contrato interno. El cliente
rechaza identidades distintas, fechas inválidas, cuotas vacías, fuera de rango,
sin numeración consecutiva o sin orden cronológico, y montos no positivos o
con más de dos decimales. El total sigue limitado por el monto de la beca en
el agregado local. Se necesita acordar si MS-PRG versiona el plan y cómo
garantiza una fotografía estable entre emisión y aceptación.

**Límite de autoridad de fechas (16.13) y estado `MS-PRG` (Tarea 2.4):**
`MS-PRG` **ya cerró y verificó** en PostgreSQL real el contrato oficial de `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoAcademicoId}/plan-desembolsos` (PBAC `programas:leer`, audiencia `ascenso-api`, catálogos cerrados `MENSUAL`/`SEMESTRAL` y `BECARIO`/`INSTITUCION`, cuotas ordenadas e invariantes validadas), documentado en [plan-desembolsos.md](../ms-prg/plan-desembolsos.md) y [evidencia-integracion.md](../ms-prg/evidencia-integracion.md).
Sin embargo, el dueño del `PeriodoAcademico` institucional (`fechaInicio`,
`fechaFin`, `estado`, `esActual`) sigue siendo `MS-PLT` según el DDD. MS-BEC debe contrastar
`fechaInicio`, `fechaFin` y cada `fechaProgramada` del plan con los límites
oficiales de MS-PLT antes de crear el calendario. MS-PLT ya publicó el
[contrato de periodos](../ms-plt/periodos-academicos.md) y se verificó el
recorrido real con ambos proveedores. La [revisión de 2.4](evidencia-rf.md#periodos-24)
registra una discrepancia de Content-Type en el 404 por ID inexistente.
David Yépez (MS-PLT) aceptó el contrato el 28 de diciembre de 2026 para
el cierre de 2.4. Solo queda la observación de serialización del 404 en
MS-PLT, sin impacto en el rechazo del periodo por MS-BEC.
`Clientes:Programas:PlanDesembolsosContratoConfirmado` y
`Clientes:Plataforma:PeriodoPorIdContratoConfirmado` permanecen en `false`
por defecto.

## MS-PRG: renovación y liberación del cupo ocupado

El DDD exige ventana oficial, disponibilidad presupuestaria, nuevas
fotografías de cobertura/arancel/condiciones y reserva para la sucesora
(DEC-04, RN-BEC-05). Los puertos locales distinguen consulta de periodo
siguiente, ventana, disponibilidad, plan del nuevo periodo y liberación del
**cupo ocupado** al concluir. La [prueba técnica de RF-26](evidencia-rf26.md) verificó estas rutas.
[Aceptación funcional delegada de MS-PRG y MS-PLT](evidencia-rf26.md#aceptación-funcional-de-rf-26) del 28 de diciembre de 2026.

| Ruta | Datos verificados |
| --- | --- |
| `GET /internal/v1/programas/{id}/periodos/{periodoOrigenId}/siguiente` | `programaBecaId`, `periodoOrigenId`, `periodoSiguienteId`, objeto `ventana` con `periodoAcademicoId`, `ventanaRenovacionInicio`, `ventanaRenovacionFin`, `activo` y `permiteRenovacionTardiaExcepcional` |
| `GET /internal/v1/programas/{id}/periodos/{periodoSolicitadoId}/renovacion` | `programaBecaId`, `periodoAcademicoId`, `ventanaRenovacionInicio`, `ventanaRenovacionFin`, `activo`, `permiteRenovacionTardiaExcepcional` explícito |
| `GET /internal/v1/programas/{id}/periodos/{periodoSolicitadoId}/disponibilidad-renovacion?montoSolicitado=...&saldoAnterior=...` | identidad de programa/periodo, monto consultado y disponibilidad explícita; la consulta no reserva |
| `GET /internal/v1/programas/{id}/periodos/{periodoSolicitadoId}/plan-renovacion` | `programaBecaId`, `periodoAcademicoId`, `nombrePrograma`, `permiteAcumulacion`, costo vigente/ID de referencia, cobertura, condiciones, firmas requeridas, plantilla si aplica, frecuencia/destinatario/fechas/cuotas |
| `POST /internal/v1/programas/{id}/cupos/{becaId}/liberaciones` | solicitud y acuse incluyen `reservaId` y `montoPendiente`. La solicitud lleva `periodoAcademicoId`, `motivo: CONCLUSION_RENOVACION`; ACK: `liberacionId`, `programaBecaId`, `becaId`, `periodoAcademicoId`, `claveIdempotencia`, `estado: LIBERADO` |

El nombre y `permiteAcumulacion` del nuevo periodo son obligatorios: la beca
sucesora no debe heredarlos de la anterior. El plan debe identificar el
arancel vigente que se fotografía; la reserva atómica usa el ciclo de
`/reservas` ya definido por el DDD. La intención conserva el plan y el monto. Tras una caída se reanuda la fase sin acuse con la misma clave. La liberación de cupo ocupado no es el `/reservas/{id}/liberar`
de una oferta pendiente. Su idempotencia debe estar ligada a beca y periodo;
MS-BEC exige ACK coincidente antes de concluir localmente.

La [continuidad de reserva](../ms-prg/reservas-internas.md#continuidad-de-la-cadena) conserva el cupo vigente. La consulta de disponibilidad incorpora `saldoAnterior` y utiliza `montoSolicitado` en la URL con dos
decimales y punto decimal. Su `200` debe repetir `programaBecaId`,
`periodoAcademicoId`, `montoSolicitado` y `tieneDisponibilidad: true|false`.
Un `false` explícito indica falta de capacidad preliminar; campo omitido,
respuesta vacía o identidad/monto diferente no se interpretan como `false`.
Esta consulta **no** compromete fondos ni sustituye la reserva atómica.

La liberación de cupo ocupado utiliza
`Idempotency-Key: concluir-beca-{becaId}-{periodoVigenteId}` y un cuerpo
`{"periodoAcademicoId":"...","motivo":"CONCLUSION_RENOVACION","reservaId":"...","montoPendiente":500.00}`. El `200`
debe repetir la misma clave y las tres identidades, además de un
`liberacionId` no vacío y `estado: LIBERADO`. Un reintento idéntico debe
devolver el mismo resultado durable; una clave reutilizada con otro cuerpo
debe rechazarse. MS-BEC no concluye localmente con `204`, `409`, un acuse
vacío ni un acuse de otra beca. MS-PRG registra un único
movimiento `CONCLUSION_BECA` por el saldo pendiente validado, que puede ser cero.
El acuse devuelve la reserva y el mismo saldo. Se libera un cupo y se conserva el importe ejecutado.

El cliente del plan del nuevo periodo exige
`costoMatricula` vigente (ID, monto, moneda, versión y vigencia),
`politicaCobertura`, `condicionesPermanencia`, requisitos de firma y plan de
cuotas, además de `nombrePrograma` y `permiteAcumulacion` explícitos. El
adaptador local rechaza costo no vigente, identidad ajena, cobertura
inconsistente, cuotas inválidas y fechas fuera del periodo institucional de
MS-PLT. Solo se registra si `PlanRenovacionContratoConfirmado` y
`PeriodoPorIdContratoConfirmado` están habilitadas; ambas permanecen en
`false` por defecto. El acuerdo cubre la estructura anidada probada y la moneda USD.

## MS-PRG: movimientos, acuse y reconciliación

`MS-PRG` **ya cerró y verificó** el contrato oficial de movimientos presupuestarios y reconciliación (Tarea 2.1) en [movimientos-presupuesto.md](../ms-prg/movimientos-presupuesto.md) y [evidencia-integracion.md](../ms-prg/evidencia-integracion.md):
- `POST /internal/v1/programas/{programaBecaId}/movimientos-presupuesto` (`programas:asignar_cupos`, `Idempotency-Key` 1..200 chars, audiencia `ascenso-api`) acepta `{ becaId, periodoAcademicoId, referenciaId, tipoMovimiento, monto }` (`DESEMBOLSO_CONFIRMADO`, `SUSPENSION`, `REANUDACION`, `REVOCACION`) y responde `200 OK` tras commit durable en PostgreSQL con `{ movimientoId, referenciaId, claveIdempotencia, estado: "REGISTRADO", huellaPayload }`. Replay idéntico devuelve `200 OK`; clave reutilizada con payload diferente responde `409 IDEMPOTENCY_KEY_CONFLICTO`; reglas financieras insuficientes o doble liquidación responden `409`.
- `GET /internal/v1/programas/{programaBecaId}/movimientos-presupuesto/por-clave/{clave}` (`programas:leer`) permite recuperar el mismo acuse `200 OK` (con `huellaPayload`) tras un ACK perdido, o `404 MOVIMIENTO_PRESUPUESTO_NO_ENCONTRADO` si la clave no existe o pertenece a otro programa.

La implementación del lado `MS-BEC` ya está completa: conserva la intención
durable, envía el payload oficial, valida `movimientoId`, `referenciaId`, clave,
estado y `huellaPayload`, y recupera un ACK perdido mediante `GET /por-clave`
antes de repetir el POST con la misma clave. El recorrido real de confirmación
y las pruebas de recuperación se documentan en la [matriz](evidencia-rf.md#conciliacion-rf20).
No existe una transacción distribuida entre MS-BEC y MS-PRG.

## MS-PRG: vínculo programa–universidad (`ENLACE_UNIVERSIDAD`)

`MS-PRG` **ya implementó y expuso** el contrato interno
`GET /internal/v1/programas/{programaBecaId:guid}/universidades/{universidadAliadaId:guid}/vinculo`
(token S2S + PBAC `programas:leer`, respuesta `200 OK` con `programaEstado`,
`universidadActiva`, `tieneConvenioVigente`, `vinculadaAlPrograma` y
`usuarioEnlaceId` evaluados con fecha UTC del servidor; `400 SOLICITUD_INVALIDA`
y `404` diferenciado `PROGRAMA_BECA_NO_ENCONTRADO` /
`UNIVERSIDAD_ALIADA_NO_ENCONTRADA`). El contrato definitivo y la guía de
handoff están documentados en
[vinculo-programa-universidad.md](../ms-prg/vinculo-programa-universidad.md).

La [aceptación RF-24](evidencia-rf24.md#aceptación-funcional-de-rf-24) cubre el portal en aislamiento y los tokens del realm compartido local. Antes de habilitar la compuerta en
otro entorno, Identidad debe aplicar el perfil y los mappers, asignar
`universidad_id` con el UUID de `UniversidadAliada` y comprobar el token
junto con MS-BEC. Si hay `UsuarioEnlaceId`, debe coincidir con `sub`.
El formulario nunca determina la universidad de una beca histórica.

## MS-PLT: consumo OTP y recuperación sin reutilizar el código

MS-BEC mantiene `Clientes:Plataforma:ConciliacionOtpContratoConfirmado` en
`false` por defecto. Con la compuerta deshabilitada, la conciliación responde
`503 DEPENDENCIA_NO_DISPONIBLE`, no cambia estado local y nunca reenvía el
código. El consumo inicial solo acepta un acuse `200` que incluya recibo,
autorización, clave, huella y fecha coherentes; una respuesta ambigua queda
bloqueada para conciliación posterior.

El [contrato de MS-PLT](../ms-plt/otp-consumo.md) define el consumo y
`GET /internal/v1/otp/consumos/{claveIdempotencia}`. La clave es
`otp-{autorizacionOtpId:N}`. Solo `CONSUMIDO` con recibo, autorización, clave,
huella de vinculación y fecha válidos permite recuperar la confirmación.
El job consulta las intenciones con consumo intentado aunque todavía falte el
recibo. Nunca persiste ni reenvía el código. El recorrido real verificó la
consulta por clave y la repetición idempotente del consumo en MS-PLT.

En la revocación académica MS-BEC guarda un intento sin código antes del
consumo. Si el resultado es incierto o MS-PRG falla después del consumo,
bloquea códigos nuevos y exige conciliar el recibo original; no reintenta
automáticamente el OTP. La consulta de recibo debe permitir distinguir
rechazo definitivo, consumo por esta operación y consumo por otra operación.

## MS-PRG: política de pausa

MS-BEC consulta la política únicamente mediante
`GET /internal/v1/programas/{programaBecaId}/politica-pausa?periodoId=...`, sin
tablas espejo. `Clientes:Programas:PoliticaPausaContratoConfirmado` permanece
en `false` por defecto. Al habilitarse, conserva los códigos del proveedor
(`PROGRAMA_BECA_NO_ENCONTRADO`, `PROGRAMA_BECA_INACTIVO`,
`POLITICA_PAUSA_NO_ENCONTRADA` o `PERIODO_ACADEMICO_INVALIDO`) para fallar
cerrado y de forma diferenciable; una política incompleta o no `ACTIVO` nunca
se persiste.

## MS-PLT: plazos vigilados y destinatarios (21.4)

El DDD asigna a MS-PLT `PlazoVigilado` y la unicidad de `RegistroRecordatorio`
por `(tipoPlazo, referenciaId, usuarioDestinatarioId, diasAnticipacion)`
(RN-PLT-06). Se propone un evento `PlazoBecaVigilado` sin PII con
`eventId` del sobre, `tipoPlazo`, `referenciaId`, `becaId`,
`postulanteEstudianteId`, `programaBecaId`, `periodoAcademicoId`,
`fechaVencimiento` y `estado: ABIERTO|CUMPLIDO|CANCELADO`. La clave lógica
debe ser estable por tipo y referencia; los cambios de fecha requieren una
versión o reemplazo explícito acordado. MS-PLT debe resolver
`postulanteEstudianteId` al usuario destinatario autorizado; el ID de
estudiante no está documentado como `usuarioDestinatarioId`. El evento de
cierre debe ser idempotente y no generar recordatorios posteriores.
Este evento consolidado es solo una opción de contrato: MS-BEC todavía no lo
publica y MS-PLT no ha elegido si lo necesita o si consume los hitos ya
disponibles. No se deben producir dos aperturas para un mismo plazo.

MS-BEC ya dispone localmente de `PausaBecaAprobada.fechaRevisionObligatoria`
para proponer el plazo de revisión de una pausa y de `BecaReactivadaTrasPausa`
con el mismo `pausaId` para su cierre. La suspensión directa publica
`DesembolsosBecaSuspendidos.fechaRevisionProgramada` solo si tiene fecha;
`DesembolsosBecaReanudados` conserva `suspensionId` para el cierre. La
suspensión originada por pausa lleva esa fecha en el evento de pausa, no en
ambos. Una suspensión indefinida no genera plazo inventado. Para reporte académico y ventana
de renovación se requieren las fechas oficiales de MS-PRG de las consultas
anteriores. Para RF-26, MS-PLT cierra el plazo de solicitud por `becaId` al recibir `RenovacionBecaSolicitada`. La entrega académica se documenta en [RF-24](evidencia-rf24.md).

## MS-POS y MS-AUD: aceptación de efectos externos

Las rutas de adjudicabilidad y otorgamiento de MS-POS ya están fijadas en el
DDD y detalladas en [identidad-integraciones](./identidad-integraciones.md).
Quedan por validar respuestas de reintento de `/otorgar` y consulta del estado
OTORGADA con la misma oferta tras una caída, sin volver a adjudicar.

MS-BEC publica `HechoHistorialBecario` por cada hecho persistido, con
`historialId`, `becaId`, `cadenaBecaId`, programa, periodo, entidad, estados,
autor, motivo controlado, OTP ID cuando aplica y `occurredAt` en el sobre.
MS-AUD debe aceptar la correspondencia de estos campos con su read model,
deduplicar por `eventId`, agrupar la cadena y demostrar consulta/reconstrucción
longitudinal. MS-BEC no puede afirmar por sí solo que existen las filas
inmutables, las vistas o las consultas de MS-AUD.

## Evidencia para cerrar la integración

Las pruebas WireMock de MS-BEC verifican los esquemas propuestos, los errores
de respuesta y el fallo cerrado. En `MS-PRG`, el contrato oficial del ciclo de
reservas (Tarea 1.3), la idempotencia/ACK perdido en PostgreSQL real y el
contrato v1 + Outbox de `PresupuestoProgramaConfirmado` (Tarea 1.6, con decisión
formal de consumo síncrono vía `/activar` en `MS-BEC`) ya están publicados y
verificados en [reservas-internas.md](../ms-prg/reservas-internas.md),
[eventos.md](../ms-prg/eventos.md), [asyncapi.json](../ms-prg/asyncapi.json) y
[evidencia-integracion.md](../ms-prg/evidencia-integracion.md). Para permanencia, véase el [recorrido RF-25](evidencia-rf25.md).
En los demás flujos que aún no tengan evidencia específica siguen
pendientes las pruebas E2E con los proveedores desplegados (movimientos,
renovación, pausas, OTP y plazos), ausencia de duplicados en MS-PLT/MS-AUD y el
recorrido entre microservicios para 16.14, 17.9 y 21.4.
