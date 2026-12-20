# Delta Spec: Anulación Excepcional de Dictamen de No Elegibilidad (`MS-POS` — HU 4.3)

## ADDED Requirements

### Requirement: Habilitación contextual de la anulación excepcional de elegibilidad

Al consultar `GET /api/v1/postulaciones/{postulacionId}/verificacion-elegibilidad`, `MS-POS` SHALL indicar `puedeAnularElegibilidad = true` únicamente cuando la postulación esté en estado `NO_ELEGIBLE` con `causaNoElegibilidad = REGLA_ELEGIBILIDAD`, el dictamen no haya sido anulado y el actor sea `COORDINADOR_PROGRAMA` (con alcance) o `DIRECCION` sin conflicto de interés declarado.

#### Scenario: Coordinador sin conflicto visualiza la opción de anular no elegibilidad

- **GIVEN** una postulación en estado `NO_ELEGIBLE` con `causaNoElegibilidad = REGLA_ELEGIBILIDAD`
- **WHEN** un `COORDINADOR_PROGRAMA` sin conflicto de interés consulta `GET /api/v1/postulaciones/{postulacionId}/verificacion-elegibilidad`
- **THEN** el sistema responde `200 OK` con el desglose completo de `VerificacionElegibilidad` y `puedeAnularElegibilidad = true`.

### Requirement: Validación estricta de precondiciones, justificación y conflicto de interés al anular

El endpoint `POST /api/v1/postulaciones/{postulacionId}/anular-elegibilidad` SHALL exigir rol `COORDINADOR_PROGRAMA` o `DIRECCION`, justificación no vacía de al menos 10 caracteres (`400 JUSTIFICACION_REQUERIDA`), ausencia de conflicto de interés (`403`), estado `NO_ELEGIBLE` con causa `REGLA_ELEGIBILIDAD` (`409 TRANSICION_INVALIDA`) y concurrencia optimista (`409 CONCURRENCY_CONFLICT`).

#### Scenario: Rechazo por justificación ausente o menor a 10 caracteres

- **GIVEN** una postulación en estado `NO_ELEGIBLE` por `REGLA_ELEGIBILIDAD`
- **WHEN** el coordinador solicita anular la elegibilidad con una justificación vacía o de menos de 10 caracteres
- **THEN** el sistema responde `400 Bad Request` con código `JUSTIFICACION_REQUERIDA` sin modificar la postulación.

#### Scenario: Bloqueo por conflicto de interés o por causa documental

- **GIVEN** una postulación donde el usuario autenticado posee un `ConflictoInteres` declarado, o una postulación `NO_ELEGIBLE` cuya causa es `DOCUMENTACION_NO_SUBSANADA`
- **WHEN** intenta ejecutar `POST /api/v1/postulaciones/{postulacionId}/anular-elegibilidad`
- **THEN** el sistema rechaza la solicitud (`403` por conflicto de interés o `409 TRANSICION_INVALIDA` por causa documental) sin alterar el expediente.

### Requirement: Transición atómica, historial de estados, compuerta documental y publicación asíncrona

Al confirmarse una anulación válida, `MS-POS` SHALL actualizar `VerificacionElegibilidad` (`anuladaPorCoordinador = true`, autor, fecha y justificación), transicionar `NO_ELEGIBLE → EN_VERIFICACION` sin re-ejecutar el motor automático, registrar `HistorialEstadoPostulacion`, respetar `requiereRevisionDocumentalPrevia` y publicar asíncronamente `ElegibilidadAnuladaPorExcepcion`.

#### Scenario: Anulación exitosa con revisión documental previa requerida

- **GIVEN** una postulación `NO_ELEGIBLE` por `REGLA_ELEGIBILIDAD` en una convocatoria con `requiereRevisionDocumentalPrevia = true`
- **WHEN** el coordinador sin conflicto de interés confirma la anulación con justificación válida
- **THEN** `VerificacionElegibilidad` queda marcada con `anuladaPorCoordinador = true`, la postulación pasa a `EN_VERIFICACION` (esperando aprobación documental), se registra el cambio en `HistorialEstadoPostulacion` y se publica `ElegibilidadAnuladaPorExcepcion`.

#### Scenario: Conflicto de concurrencia optimista ante dos anulaciones simultáneas

- **GIVEN** una postulación `NO_ELEGIBLE` con versión `V`
- **WHEN** dos usuarios intentan anular simultáneamente la misma postulación con versión `V`
- **THEN** solo la primera petición prospera y la segunda recibe `409 Conflict` con código `CONCURRENCY_CONFLICT`.
