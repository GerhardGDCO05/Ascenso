# Contratos de eventos de MS-AUD

## Sobre común

`MS-AUD` usa el mismo sobre `EventoIntegracion<T>` que `MS-BEC`:

```json
{
  "eventId": "uuid",
  "occurredAt": "2026-12-02T12:00:00Z",
  "correlationId": "uuid",
  "producer": "ms-bec",
  "aggregateId": "uuid",
  "aggregateVersion": 1,
  "payload": {}
}
```

`eventId` es la clave de idempotencia: `MS-AUD` registra cada decisión una sola
vez por `eventId`, aunque RabbitMQ la entregue varias veces.

Para que MassTransit reconozca el tipo de mensaje, el productor declara
`EventoIntegracion<T>` y `DecisionAuditable` en el espacio de nombres
`Ascenso.Contratos.Auditoria` (sin compartir ensamblados entre microservicios).

## Consumidos por MS-AUD

| Payload                                                                                           | Intercambio                           | Cola                           | Historia                                 |
| :------------------------------------------------------------------------------------------------ | :------------------------------------ | :----------------------------- | :--------------------------------------- |
| `DecisionAuditable`                                                                               | `Ascenso.Auditoria:DecisionAuditable` | `ms-aud.registro-auditoria`    | `HU-35A` (`RF-35`)                       |
| `EventoSeguridadOTP` | `Ascenso.Plataforma:EventoSeguridadOTP` | `ms-aud.seguridad-otp` | `RN-PLT-03` (`RF-35`) |
| `HechoHistorialBecario`                                                                           | `Ascenso.Becas:HechoHistorialBecario` | `ms-aud.historial-becario`     | `HU-28A` (`RF-28`)                       |
| `PausaBecaSolicitada`, `PausaBecaAprobada`, `BecaReactivadaTrasPausa`                             | `Ascenso.Becas:<payload>`             | `ms-aud.pausas-beca`           | `RF-27` (aporte a `RF-28`)               |
| `ReporteAcademicoEntregado`, `EvaluacionPermanenciaRegistrada`, `ConsecuenciaPermanenciaAplicada` | `Ascenso.Becas:<payload>`             | `ms-aud.seguimiento-academico` | Seguimiento académico (aporte a `RF-28`) |

### `DecisionAuditable`

Toda decisión que cambie el estado de una postulación o beca (aprobación,
rechazo, otorgamiento, activación, suspensión, reanudación, revocación,
renovación o cierre de oferta) se publica con este payload.

| Campo                    | Tipo              | Obligatorio | Descripción                                                                                                                      |
| :----------------------- | :---------------- | :---------- | :------------------------------------------------------------------------------------------------------------------------------- |
| `tipoAccion`             | `string`          | Sí          | `APROBACION`, `RECHAZO`, `OTORGAMIENTO`, `ACTIVACION`, `SUSPENSION`, `REANUDACION`, `REVOCACION`, `RENOVACION`, `CIERRE_OFERTA` o `ADMINISTRACION` |
| `fechaHoraDecision`      | `datetime` (UTC)  | Sí          | Momento exacto de la decisión                                                                                                    |
| `usuarioAutorId`         | `uuid`            | Sí          | Usuario que tomó la decisión                                                                                                     |
| `rolAutor`               | `string`          | Sí          | Rol del usuario (`COORDINADOR_PROGRAMA`, `DIRECCION`, `SISTEMA`, …)                                                              |
| `nombreAutor`            | `string`          | Sí          | Nombre del responsable que se muestra en la bitácora                                                                             |
| `entidadAfectada`        | `string`          | Sí          | `Postulacion`, `Beca`, `OfertaBeca`, …                                                                                           |
| `idEntidadAfectada`      | `uuid`            | Sí          | Identificador de la entidad afectada                                                                                             |
| `estadoAnterior`         | `string`          | No          | Estado previo en MAYÚSCULAS                                                                                                      |
| `estadoNuevo`            | `string`          | Sí          | Estado resultante en MAYÚSCULAS                                                                                                  |
| `motivoJustificado`      | `string` (≤ 2000) | Sí          | Justificación de la decisión (`RN-AUD-01`)                                                                                       |
| `postulanteEstudianteId` | `uuid`            | No          | Postulante o becario afectado                                                                                                    |
| `becaId`                 | `uuid`            | No          | Beca afectada                                                                                                                    |
| `programaBecaId`         | `uuid`            | No          | Programa de la decisión                                                                                                          |
| `operacionCriticaConOtp` | `bool`            | No          | `true` si la decisión se confirmó con OTP                                                                                        |

Los cierres por oferta rechazada, expirada o anulada se publican con
`tipoAccion = CIERRE_OFERTA`, no como `REVOCACION` (`DEC-03`).

### Administración y seguridad de MS-PLT

Con `Mensajeria__Habilitada=true`, MS-PLT envía `DecisionAuditable` después de
confirmar la transacción local. El tipo `ADMINISTRACION` se reserva para el
productor `ms-plt`. El campo `estadoNuevo` contiene la operación registrada
sobre la entidad afectada.

| Entidad | Operaciones |
| --- | --- |
| `Rol` | `ROL_PERMISOS_ACTUALIZADO` |
| `Usuario` | `USUARIO_INTERNO_CREADO`, `USUARIO_INTERNO_ROLES_ACTUALIZADOS`, `USUARIO_INTERNO_ACTIVADO`, `USUARIO_INTERNO_DESACTIVADO` |
| `PERIODO_ACADEMICO` | `PERIODO_ACADEMICO_CREADO`, `PERIODO_ACADEMICO_ACTUALIZADO`, `PERIODO_ACADEMICO_ACTIVADO`, `PERIODO_ACADEMICO_ELIMINADO` |

El sobre conserva el identificador, la correlación y la versión del evento de
origen. Para una eliminación sin evento de dominio se genera un identificador de
auditoría y se usa como correlación. Se conserva el motivo de desactivación o de
cambio de periodo cuando existe. Las operaciones sin motivo de usuario incluyen
la descripción de la acción. El JSON interno de detalle queda fuera del mensaje.

Los bloqueos e intentos durante un bloqueo llegan por el
[canal de seguridad OTP de MS-PLT](../ms-plt/otp-consumo.md#4-evento-de-seguridad-eventoseguridadotp-para-ms-aud).
MS-AUD registra `SEGURIDAD_OTP` sobre `AutorizacionOtp` con estado `BLOQUEADA`,
el identificador de usuario y el motivo del evento. El contrato omite el nombre
y el rol, representados por `Nombre no informado` y `NO_INFORMADO`. La bitácora
omite la IP y mantiene `operacionCriticaConOtp=false`. El consumidor de
`DecisionAuditable` rechaza `SEGURIDAD_OTP` para evitar un segundo canal.

Ambos consumidores deduplican por `eventId`. La publicación de Plataforma es
de mejor esfuerzo después del commit. Si falla el envío se registra el fallo,
sin revertir la operación ni garantizar reenvío desde el productor. Con
mensajería deshabilitada se conserva el adaptador local de log.

### `HechoHistorialBecario` (publicado por MS-BEC)

MS-AUD consume el contrato tal como lo define
[MS-BEC](../ms-bec/eventos.md) y lo proyecta en el read model
`audit.evento_historial_becario`. La cola `ms-aud.historial-becario` se enlaza
al intercambio que declara MS-BEC, y el tipo de mensaje se reconoce por su URN
`urn:message:Ascenso.Becas.Application.IntegracionEventos:EventoIntegracion[[Ascenso.Becas.Application.IntegracionEventos:HechoHistorialBecario]]`,
sin compartir ensamblados.

- `occurredAt` del sobre es la fecha del hecho en la línea de tiempo.
- `eventId` es la clave de idempotencia: un reenvío se confirma sin otra fila.
- Son obligatorios todos los identificadores, `tipoEntidad`, `estadoNuevo` y
  `motivoJustificado`. `estadoAnterior` y `autorizacionOtpId` son opcionales.

### `HechoReportable`

Hechos de negocio que alimentan la reportería institucional. Se publican con el
sobre `EventoIntegracion<HechoReportable>` del espacio de nombres
`Ascenso.Contratos.Auditoria`, igual que `DecisionAuditable`. `occurredAt` es
la fecha del hecho y `eventId` evita contarlo dos veces.

| `tipoHecho`                      | Productor | Obligatorios además de programa y periodo         |
| :------------------------------- | :-------- | :------------------------------------------------ |
| `POSTULACION_RECIBIDA`           | MS-POS    | `postulanteEstudianteId`                          |
| `BECA_ACTIVADA`                  | MS-BEC    | `becaId`                                          |
| `BECA_FINALIZADA`                | MS-BEC    | `becaId` (concluida, revocada o cerrada)          |
| `PRESUPUESTO_ASIGNADO`           | MS-PRG    | `monto` > 0 y `moneda` ISO 4217                   |
| `DESEMBOLSO_CONFIRMADO`          | MS-BEC    | `becaId`, `monto` > 0 y `moneda`                  |
| `DESEMBOLSO_REVERTIDO`           | MS-BEC    | `becaId`, `monto` > 0 y `moneda`                  |
| `FONDO_DONANTE_ASIGNADO`         | MS-PRG    | `donanteId`, `monto` > 0 y `moneda` (HU-33A)      |
| `RESULTADO_ACADEMICO_REGISTRADO` | MS-BEC    | `becaId` y `promedioAcademico` de 0 a 20 (HU-33A) |

| Campo                    | Tipo      | Obligatorio | Descripción                                                                         |
| :----------------------- | :-------- | :---------- | :---------------------------------------------------------------------------------- |
| `tipoHecho`              | `string`  | Sí          | Uno de los códigos de la tabla anterior                                             |
| `programaBecaId`         | `uuid`    | Sí          | Programa de becas                                                                   |
| `periodoAcademicoId`     | `uuid`    | Sí          | Periodo académico                                                                   |
| `universidadAliadaId`    | `uuid`    | No          | Universidad aliada, si aplica                                                       |
| `carreraId`              | `uuid`    | No          | Carrera, si aplica                                                                  |
| `postulanteEstudianteId` | `uuid`    | Según tipo  | Postulante (solo identificador, sin datos PII)                                      |
| `becaId`                 | `uuid`    | Según tipo  | Beca                                                                                |
| `monto`                  | `decimal` | Según tipo  | Monto con dos decimales                                                             |
| `moneda`                 | `string`  | Según tipo  | Código ISO 4217 (`USD`, `VES`, …)                                                   |
| `donanteId`              | `uuid`    | Según tipo  | Donante del fondo (`FONDO_DONANTE_ASIGNADO`)                                        |
| `rangoIngresoFamiliar`   | `string`  | No          | Código del rango que define MS-POS, solo en `BECA_ACTIVADA` (por ejemplo `RANGO_2`) |
| `promedioAcademico`      | `decimal` | Según tipo  | Promedio del periodo en escala de 0 a 20                                            |

`rangoIngresoFamiliar` es un código, nunca un monto: MS-AUD rechaza valores que
empiecen por un dígito o que tengan espacios o puntos, porque el ingreso exacto no
debe salir de MS-POS (`RN-AUD-02`).

Un presupuesto publicado sin universidad ni carrera solo se suma cuando el
panel no filtra por esas dimensiones.

### Errores

Una decisión sin campos obligatorios o con un `tipoAccion` desconocido no se
reintenta: pasa directamente a la cola de error `ms-aud.registro-auditoria_error`
para su revisión. Lo mismo ocurre con un `HechoHistorialBecario` incompleto, que
pasa a `ms-aud.historial-becario_error`, y con un `HechoReportable` incompleto
o de tipo desconocido, que pasa a `ms-aud.reporte-institucional_error`. Los demás fallos se reintentan con espera exponencial
(5 intentos, de 1 a 30 segundos).

### Hitos de pausa de `MS-BEC` (`RF-27`)

`MS-AUD` consume los tres hitos tal como los define
`docs/contratos/ms-bec/eventos.md` y los agrega a la línea de tiempo del
becario con `tipoEntidad = PAUSA_APLAZAMIENTO` y
`entidadReferenciaId = pausaId`. Como los payloads solo traen `becaId`, el
becario, la cadena, el programa y el periodo se toman del último hecho de esa
beca. Si la beca todavía no tiene hechos, la entrega se reintenta y, agotados
los reintentos, queda en la cola de error.

| Hito                      | Estado anterior   | Estado nuevo      | Motivo registrado                            |
| :------------------------ | :---------------- | :---------------- | :------------------------------------------- |
| `PausaBecaSolicitada`     | —                 | `SOLICITADA`      | `SOLICITUD_PAUSA` o `SOLICITUD_APLAZAMIENTO` |
| `PausaBecaAprobada`       | —                 | `APROBADA_ACTIVA` | `PAUSA_APROBADA_DESEMBOLSOS_DETENIDOS`       |
| `BecaReactivadaTrasPausa` | `APROBADA_ACTIVA` | `REACTIVADA`      | `REACTIVACION_CON_EVALUACION_FAVORABLE`      |

Los contratos no informan el autor; se registra el autor del sistema
`01950000-0000-7000-8000-00000000b3c0`. El coordinador que decide queda en el
hecho de la beca (`ACTIVA → SUSPENDIDA`) que `MS-BEC` publica con la misma
correlación.

### Hitos de seguimiento académico de `MS-BEC`

`MS-AUD` consume los tres hitos de seguimiento académico (`BC-07`) que publica
`MS-BEC` y los agrega a la línea de tiempo del becario. Igual que las pausas,
el becario, la cadena y el programa se toman del último hecho de la beca; el
periodo se toma del reporte cuando el evento lo informa. Si la beca todavía no
tiene hechos, la entrega se reintenta. No se guardan calificaciones ni texto
libre.

| Hito                              | Tipo de entidad (referencia)                         | Estado anterior         | Estado nuevo                                   | Motivo registrado                                                              |
| :-------------------------------- | :--------------------------------------------------- | :---------------------- | :--------------------------------------------- | :----------------------------------------------------------------------------- |
| `ReporteAcademicoEntregado`       | `REPORTE_ACADEMICO` (`reporteAcademicoId`)           | —                       | `ENTREGADO`                                    | `ENTREGA_EN_PLAZO` o `ENTREGA_TARDIA`                                          |
| `EvaluacionPermanenciaRegistrada` | `EVALUACION_PERMANENCIA` (`evaluacionPermanenciaId`) | —                       | `CUMPLE_CONDICIONES` o `NO_CUMPLE_CONDICIONES` | `SIN_CONSECUENCIA` o `CONSECUENCIA_RECOMENDADA_<CONSECUENCIA>`                 |
| `ConsecuenciaPermanenciaAplicada` | `EVALUACION_PERMANENCIA` (`evaluacionPermanenciaId`) | `NO_CUMPLE_CONDICIONES` | `CONSECUENCIA_APLICADA`                        | `CONSECUENCIA_<CONSECUENCIA>` (`LLAMADO_ATENCION`, `SUSPENSION`, `REVOCACION`) |

Son hitos informativos: el estado vigente de la beca solo cambia con los hechos
`tipoEntidad = BECA` de `HechoHistorialBecario`. Un llamado de atención, por
ejemplo, aparece en la línea de tiempo pero la beca sigue `ACTIVA`; una
suspensión o revocación llega además como hecho `BECA` desde `MS-BEC`. La
alerta de entrega tardía (`AlertaReporteAcademicoTardio`) es para `MS-PLT` y
`MS-AUD` no la consume.

#### Aceptación de los campos aditivos de RF-25

El 28 de diciembre de 2026 se acepta por delegación del equipo de `MS-AUD`
la recepción de `postulanteEstudianteId` en la entrega y la consecuencia,
y de `programaBecaId` en la evaluación. El lector admite su presencia o
ausencia. La proyección conserva como fuente de contexto el último hecho
de la beca y mantiene el reintento cuando falta ese antecedente.

La [verificación de reentrega](../ms-bec/evidencia-rf25.md#verificación-de-consumidores-y-reentrega)
identificó los 13 hitos por `eventId` sin duplicar filas. Las dos decisiones
auditables corresponden a las transiciones de suspensión y revocación.
El [acuerdo de consumo](../ms-bec/evidencia-rf25.md#aceptación-funcional-de-rf-25)
mantiene separadas las proyecciones de historial y los hechos institucionales.

## RF-23 · Estado financiero por programa

La cola durable `ms-aud.movimiento-financiero-programa` recibe exclusivamente
el [evento v1 de MS-PRG](../ms-prg/eventos.md) del intercambio fanout
`Ascenso.Programas:MovimientoFinancieroPrograma` con clave vacía. El consumidor
comprueba productor, versión de contrato, correlación y coincidencia entre
`aggregateId` y `programaBecaId`. Los decimales, compromisos, conteos y cupos
proceden del corte. `HechoReportable` conserva sus consumidores y queda fuera
del cálculo de RF-23.

Cada fila de `audit.corte_financiero` actúa como entrada de Inbox y corte
inmutable en una sola escritura. Una reentrega idéntica por `eventId` termina
sin efectos. Un saldo distinto bajo la misma identidad o una colisión de
versión origina un error. La lectura elige el mayor `aggregateVersion` por
programa, independientemente de la fecha de entrega. Se conserva el periodo
como texto tal como llega en v1. La fecha de corte es `occurredAt` en UTC.

`comprometido` incluye ofertas pendientes, renovaciones en curso y saldos
pendientes de becas activas y suspendidas. `presupuestoReservado` ya forma
parte de esa suma. El disponible es el total asignado menos comprometido
y desembolsado (RN-PRG-03). `liberadoRevocadas` suma solo movimientos
`REVOCACION` con `REVOCACION_DEFINITIVA` del periodo y moneda del corte.
Es informativo y no vuelve a incrementar el disponible. Según DEC-03, el
cierre de una oferta no aporta a ese acumulado.

### Consulta y exportación

- `GET /api/v1/reportes/programas/{programaId}/financiero` devuelve
  `{ "corte": { … }, "liberadoRevocadas": … }` con el último corte proyectado.
- `GET /api/v1/reportes/programas/{programaId}/financiero/exportacion` descarga
  un XLSX agregado para el donante. En `audit.exportacion_financiera` se guardan
  el evento de origen, el usuario, la fecha UTC y el SHA-256 del archivo.
- Ambas consultas requieren autenticación, segundo factor, `sub` válido,
  `programas:leer` y uno de los perfiles de HU 23.1. Dirección y Administración
  Financiera tienen alcance institucional. El coordinador debe acreditar el
  identificador en `programa_ids`. Se responde 401 sin sesión o segundo factor,
  403 ante acceso denegado y 404 sin proyección para un programa autorizado.

Aplicar la migración `ReporteFinancieroPrograma` y enlazar la cola antes de
publicar movimientos. La lectura es eventualmente consistente. Para programas
anteriores se requiere reproducir los eventos históricos con sus identificadores
originales para reconstruir el acumulado de revocaciones. Un único corte
actual recupera el saldo, pero no ese histórico.
