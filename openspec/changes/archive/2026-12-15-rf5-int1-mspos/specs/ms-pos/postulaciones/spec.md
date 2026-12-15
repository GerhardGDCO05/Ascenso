# Delta Spec: Retiro Voluntario de Postulación (`MS-POS` — HU 5 / RF-05)

## ADDED Requirements

### Requirement: Visibilidad condicional de la opción de retiro voluntario

`MS-POS` SHALL exponer `puedeRetirar = true` en `PostulacionDto` únicamente cuando la postulación se encuentre en estado `RECIBIDA` o `EN_VERIFICACION`, y `puedeRetirar = false` en `EN_EVALUACION`, `NO_ELEGIBLE`, `OTORGADA`, `RECHAZADA` o `RETIRADA`.

#### Scenario: Indicador puedeRetirar habilitado solo en estados previos a evaluación

- **GIVEN** una postulación perteneciente al postulante autenticado
- **WHEN** consulta su postulación en estado `EN_VERIFICACION` versus una postulación en estado `EN_EVALUACION`
- **THEN** `puedeRetirar` es `true` en `EN_VERIFICACION` y `false` en `EN_EVALUACION`.

### Requirement: Retiro voluntario exclusivo del titular con conservación íntegra y estado terminal

El endpoint `POST /api/v1/postulaciones/{postulacionId}/retirar` SHALL autorizar únicamente al postulante titular (`403 Forbidden` para cualquier otro usuario), permitir el retiro sin OTP ni justificación obligatoria únicamente en `RECIBIDA` o `EN_VERIFICACION` (`409 TRANSICION_INVALIDA` en cualquier otro estado), transicionar a `RETIRADA` de forma irreversible, registrar `HistorialEstadoPostulacion` y conservar intacto el expediente en base de datos.

#### Scenario: Retiro voluntario exitoso por el postulante titular

- **GIVEN** una postulación del postulante autenticado en estado `EN_VERIFICACION` con documentos congelados y dictamen de elegibilidad
- **WHEN** el titular confirma `POST /api/v1/postulaciones/{postulacionId}/retirar` sin enviar OTP ni justificación
- **THEN** el sistema responde `200 OK`, cambia el estado a `RETIRADA` (`puedeRetirar = false`), registra la transición en `HistorialEstadoPostulacion` y conserva intactos documentos y `VerificacionElegibilidad`.

#### Scenario: Bloqueo de retiro en En Evaluación o por tercero no titular

- **GIVEN** una postulación en estado `EN_EVALUACION` o una petición realizada por un usuario distinto al titular
- **WHEN** se invoca `POST /api/v1/postulaciones/{postulacionId}/retirar`
- **THEN** el sistema rechaza la solicitud con `409 TRANSICION_INVALIDA` si la postulación está en `EN_EVALUACION`, o con `403 Forbidden` si el solicitante no es el titular.

### Requirement: Concurrencia optimista y publicación asíncrona al retirar una postulación

`MS-POS` SHALL validar concurrencia optimista (`version`) al retirar una postulación (`409 CONCURRENCY_CONFLICT` ante modificación simultánea) y, tras confirmar la transacción, SHALL publicar `PostulacionRetiradaVoluntariamente` envuelto en `EventoIntegracion<T>` con `eventId` UUIDv7 hacia `MS-AUD` y `MS-PLT`.

#### Scenario: Rechazo por concurrencia optimista ante promoción simultánea a En Evaluación

- **GIVEN** una postulación en `EN_VERIFICACION` que es promovida simultáneamente a `EN_EVALUACION` por un coordinador
- **WHEN** se intenta guardar el retiro voluntario con una versión obsoleta
- **THEN** el sistema rechaza la operación con `409 CONCURRENCY_CONFLICT` sin corromper el estado de la postulación.

#### Scenario: Emisión asíncrona de PostulacionRetiradaVoluntariamente sin PII

- **GIVEN** un retiro voluntario confirmado correctamente
- **WHEN** finaliza la transacción local en `MS-POS`
- **THEN** se registra la auditoría RF-35 y se publica el evento `PostulacionRetiradaVoluntariamente` con `eventId` UUIDv7 y sin datos socioeconómicos sensibles para notificar al postulante y cerrar plazos vigilados en `MS-PLT`.
