# ms-pos/postulaciones Specification

## Purpose

Extender `ms-pos/postulaciones` con el motor automático de validación de reglas básicas de elegibilidad (`RF-04`), dictamen inmutable `VerificacionElegibilidad`, transiciones automáticas síncronas al enviar, política fail-closed `503` y publicación de eventos hacia `MS-AUD` y `MS-PLT`.

## ADDED Requirements

### Requirement: Ejecución síncrona del motor de elegibilidad al enviar una postulación

Al confirmarse el envío formal de una postulación (`RECIBIDA`), `MS-POS` SHALL transicionarla automáticamente a `EN_VERIFICACION` dentro de la misma transacción y evaluar las 7 reglas estructuradas (`UNIVERSIDAD_CONVENIO_VIGENTE`, `CARRERA_ELEGIBLE`, `CONDICION_ACADEMICA`, `PROMEDIO_MINIMO`, `EDAD_RANGO`, `TOPE_INGRESO_FAMILIAR`, `NO_DOBLE_BENEFICIO`).

#### Scenario: Evaluación automática completa sobre datos estructurados del postulante

- **GIVEN** un postulante con perfil completo que envía su borrador a una convocatoria publicada
- **WHEN** se procesa `POST /api/v1/borradores-postulacion/{borradorId}/enviar`
- **THEN** el sistema crea la postulación en `RECIBIDA`, la transiciona síncronamente a `EN_VERIFICACION`, evalúa las 7 reglas estructuradas y persiste `VerificacionElegibilidad` con todos sus `DetalleReglaEvaluada`.

### Requirement: Persistencia inmutable del dictamen VerificacionElegibilidad

El sistema `MS-POS` SHALL persistir un registro inmutable `VerificacionElegibilidad` asociado a la postulación, incluyendo `fechaVerificacion`, `resultado`, `esElegible`, `motivoNoElegibilidad` y el listado completo de `DetalleReglaEvaluada` (`codigo`, `cumple`, `esExcluyente`, `valorEsperado`, `valorObtenido`, `mensaje`), consultable vía `GET /api/v1/postulaciones/{postulacionId}/verificacion-elegibilidad`.

#### Scenario: Consulta del dictamen de elegibilidad por propietario o coordinador

- **GIVEN** una postulación que ya cuenta con un dictamen `VerificacionElegibilidad`
- **WHEN** el postulante titular o un `COORDINADOR_PROGRAMA` consulta `GET /api/v1/postulaciones/{postulacionId}/verificacion-elegibilidad`
- **THEN** el sistema responde `200 OK` con el dictamen completo y el detalle de cada regla evaluada.

### Requirement: Transiciones estrictas según el dictamen de elegibilidad

Si falla al menos una regla con `esExcluyente = true`, `MS-POS` SHALL transicionar `EN_VERIFICACION → NO_ELEGIBLE` con `causaNoElegibilidad = REGLA_ELEGIBILIDAD`. Si todas las excluyentes se cumplen, SHALL permanecer en `EN_VERIFICACION` (`EstadoElegibilidadAutomatica = APROBADA`) cuando `requiereRevisionDocumentalPrevia = true`, o transicionar `EN_VERIFICACION → EN_EVALUACION` cuando `requiereRevisionDocumentalPrevia = false`.

#### Scenario: Descarte automático a No Elegible por incumplir regla excluyente

- **GIVEN** un postulante cuyo promedio o ingreso familiar incumple los criterios configurados en la convocatoria
- **WHEN** envía su postulación
- **THEN** la postulación queda en `NO_ELEGIBLE` con `causaNoElegibilidad = REGLA_ELEGIBILIDAD`, `motivoNoElegibilidad` detallado, fuera de revisión documental y evaluación, y se publica `PostulacionDictaminadaNoElegible`.

#### Scenario: Permanencia en En Verificación cuando requiere revisión documental previa

- **GIVEN** un postulante que cumple todas las reglas excluyentes en una convocatoria con `requiereRevisionDocumentalPrevia = true`
- **WHEN** envía su postulación
- **THEN** la postulación permanece en `EN_VERIFICACION` con `estadoElegibilidadAutomatica = APROBADA` lista para revisión documental (HU 3.4).

#### Scenario: Avance automático a En Evaluación cuando no requiere revisión documental previa

- **GIVEN** un postulante que cumple todas las reglas excluyentes en una convocatoria con `requiereRevisionDocumentalPrevia = false`
- **WHEN** envía su postulación
- **THEN** la postulación transiciona automáticamente a `EN_EVALUACION` y se publica `PostulacionElegibleParaEvaluacion`.

### Requirement: Política fail-closed ante indisponibilidad de integraciones internas

Si durante la validación síncrona falla la comunicación con `MS-PRG` o `MS-BEC` por timeout (`3s`) o indisponibilidad, `MS-POS` SHALL abortar la transacción y responder `503 Service Unavailable` sin crear la postulación ni emitir un dictamen incompleto.

#### Scenario: Aborto seguro con 503 cuando MS-PRG o MS-BEC no responde

- **GIVEN** que la consulta al catálogo académico (`MS-PRG`), política del programa (`MS-PRG`) o becas activas (`MS-BEC`) falla por indisponibilidad o timeout
- **WHEN** el postulante intenta enviar su borrador
- **THEN** el sistema responde `503 Service Unavailable`, no cierra el borrador, no crea la postulación y no guarda ningún dictamen parcial.
