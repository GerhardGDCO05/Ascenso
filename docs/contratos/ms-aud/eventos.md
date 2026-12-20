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

| Payload                 | Intercambio                           | Cola                        | Historia           |
| :---------------------- | :------------------------------------ | :-------------------------- | :----------------- |
| `DecisionAuditable`     | `Ascenso.Auditoria:DecisionAuditable` | `ms-aud.registro-auditoria` | `HU-35A` (`RF-35`) |
| `HechoHistorialBecario` | `Ascenso.Becas:HechoHistorialBecario` | `ms-aud.historial-becario`  | `HU-28A` (`RF-28`) |

### `DecisionAuditable`

Toda decisión que cambie el estado de una postulación o beca (aprobación,
rechazo, otorgamiento, activación, suspensión, reanudación, revocación,
renovación o cierre de oferta) se publica con este payload.

| Campo                    | Tipo              | Obligatorio | Descripción                                                                                                                      |
| :----------------------- | :---------------- | :---------- | :------------------------------------------------------------------------------------------------------------------------------- |
| `tipoAccion`             | `string`          | Sí          | `APROBACION`, `RECHAZO`, `OTORGAMIENTO`, `ACTIVACION`, `SUSPENSION`, `REANUDACION`, `REVOCACION`, `RENOVACION` o `CIERRE_OFERTA` |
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

### Errores

Una decisión sin campos obligatorios o con un `tipoAccion` desconocido no se
reintenta: pasa directamente a la cola de error `ms-aud.registro-auditoria_error`
para su revisión. Lo mismo ocurre con un `HechoHistorialBecario` incompleto, que
pasa a `ms-aud.historial-becario_error`. Los demás fallos se reintentan con espera exponencial
(5 intentos, de 1 a 30 segundos).
