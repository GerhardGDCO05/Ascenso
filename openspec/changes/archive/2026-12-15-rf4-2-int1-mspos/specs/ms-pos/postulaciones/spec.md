# Delta Spec: Visualización y Notificación del Resultado de Elegibilidad (`MS-POS` — HU 4.2)

## ADDED Requirements

### Requirement: Visualización transparente y contextualizada del dictamen de elegibilidad en el portal

`MS-POS` SHALL exponer en `GET /api/v1/postulaciones/{postulacionId}/verificacion-elegibilidad` el estado vigente (`estadoPostulacion`, `causaNoElegibilidad`), `fechaVerificacion`, `reglasEvaluadas`, `reglasIncumplidas` (`esExcluyente && !cumple`), `mensajeEstadoPostulante`, `puedeConsultarFundacion` y `urlCanalConsultas` (`RF-32`).

#### Scenario: Visualización detallada de reglas excluyentes incumplidas cuando es No Elegible

- **GIVEN** una postulación en estado `NO_ELEGIBLE` con `causaNoElegibilidad = REGLA_ELEGIBILIDAD` por incumplir una o más reglas excluyentes
- **WHEN** el postulante titular consulta `GET /api/v1/postulaciones/{postulacionId}/verificacion-elegibilidad`
- **THEN** el sistema responde `200 OK` mostrando `estadoPostulacion = "NO_ELEGIBLE"`, `fechaVerificacion`, `reglasIncumplidas` con cada regla excluyente incumplida (`codigo`, `mensaje`, `valorEsperado`, `valorObtenido`), `puedeConsultarFundacion = true` y `urlCanalConsultas` no nulo.

#### Scenario: Visualización favorable sin mensajes de rechazo en En Verificación o En Evaluación

- **GIVEN** una postulación que superó la verificación automática de elegibilidad
- **WHEN** el postulante titular consulta `GET /api/v1/postulaciones/{postulacionId}/verificacion-elegibilidad`
- **THEN** el sistema responde `200 OK` con `esElegible = true`, `reglasIncumplidas` vacío, `motivoNoElegibilidad = null`, `puedeConsultarFundacion = false`, `estadoPostulacion` igual a `"EN_VERIFICACION"` (indicando espera de revisión documental) o `"EN_EVALUACION"` (sin revisión previa) y sin mensajes de rechazo.

### Requirement: Confidencialidad y control de acceso 403 Forbidden al dictamen de elegibilidad

El endpoint `GET /api/v1/postulaciones/{postulacionId}/verificacion-elegibilidad` SHALL autorizar exclusivamente al postulante titular del expediente o a roles internos administrativos autorizados de la Fundación (`COORDINADOR_PROGRAMA`, `DIRECCION`, `AUDITOR_INTERNO`, `AUDITOR_EXTERNO`). Cualquier otro usuario autenticado —incluidos otros postulantes y evaluadores (`MIEMBRO_COMITE`)— SHALL recibir `403 Forbidden` (`ACCESO_VERIFICACION_ELEGIBILIDAD_DENEGADO`).

#### Scenario: Rechazo con 403 Forbidden a otro postulante autenticado

- **GIVEN** una postulación existente perteneciente al postulante A
- **WHEN** un postulante B autenticado intenta consultar `GET /api/v1/postulaciones/{postulacionId}/verificacion-elegibilidad`
- **THEN** el sistema rechaza la solicitud con `403 Forbidden` y código `ACCESO_VERIFICACION_ELEGIBILIDAD_DENEGADO`.

#### Scenario: Rechazo con 403 Forbidden a un evaluador del comité

- **GIVEN** una postulación existente con dictamen `VerificacionElegibilidad`
- **WHEN** un usuario autenticado con rol `MIEMBRO_COMITE` (sin rol administrativo autorizado) intenta consultar `GET /api/v1/postulaciones/{postulacionId}/verificacion-elegibilidad`
- **THEN** el sistema rechaza la solicitud con `403 Forbidden` y código `ACCESO_VERIFICACION_ELEGIBILIDAD_DENEGADO`.

### Requirement: Evento de integración PostulacionDictaminadaNoElegible sin exposición de PII y con idempotencia

Al dictaminarse `NO_ELEGIBLE` por `REGLA_ELEGIBILIDAD`, `MS-POS` SHALL publicar asíncronamente el evento envuelto en `EventoIntegracion<PostulacionDictaminadaNoElegiblePayload>` con `eventId` único (UUIDv7 para *Idempotent Inbox* en `MS-PLT`), `producer = "ms-postulaciones"`, `accionEsperada`, `codigosReglasIncumplidas`, `resumenSinPii`, `urlAccion` al detalle del expediente y `permiteConsultaMensajeria = true`, sin incluir jamás montos exactos de ingresos ni composición familiar.

#### Scenario: Emisión de evento libre de PII socioeconómica con eventId y urlAccion

- **GIVEN** una postulación dictaminada `NO_ELEGIBLE` por exceder `TOPE_INGRESO_FAMILIAR`
- **WHEN** `MS-POS` publica el evento de integración tras confirmar la transacción
- **THEN** el mensaje publicado contiene `eventId` no vacío, `codigosReglasIncumplidas` con `"TOPE_INGRESO_FAMILIAR"`, `urlAccion` apuntando al detalle del expediente y `permiteConsultaMensajeria = true`, y no contiene ningún monto de ingreso ni dato del grupo familiar.
