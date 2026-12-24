# ms-pos/postulaciones Specification

## Purpose
Definir el resumen previo al envío, la formalización atómica de `Postulacion` en estado `Recibida`, el congelamiento de `DocumentoPostulacion`, el control de concurrencia e idempotencia, la trazabilidad de envío, la publicación asíncrona del evento `PostulacionRecibida` y la consulta de postulaciones propias en `MS-POS`.

## Requirements

### Requirement: Resumen previo al envío del borrador

El sistema `MS-POS` SHALL exponer `GET /api/v1/borradores-postulacion/{borradorId}/resumen-envio` para usuarios autenticados, devolviendo los datos clave del postulante, el detalle de documentos obligatorios y opcionales cargados, la lista exacta de documentos obligatorios faltantes y una bandera `puedeEnviar` que solo es `true` cuando el borrador está `EN_PROGRESO` y todos los documentos obligatorios tienen un soporte cargado.

#### Scenario: Resumen con documentos obligatorios faltantes

- **GIVEN** un postulante autenticado con un borrador `EN_PROGRESO` al que le falta al menos un documento marcado como obligatorio
- **WHEN** consulta `GET /api/v1/borradores-postulacion/{borradorId}/resumen-envio`
- **THEN** el sistema responde `200 OK` con `puedeEnviar = false` e indica exactamente los documentos obligatorios faltantes.

#### Scenario: Resumen completo con opcionales omitidos

- **GIVEN** un postulante autenticado con todos los documentos obligatorios cargados y uno o más documentos opcionales sin cargar
- **WHEN** consulta `GET /api/v1/borradores-postulacion/{borradorId}/resumen-envio`
- **THEN** el sistema responde `200 OK` con `puedeEnviar = true` y `documentosObligatoriosFaltantes` vacío.

### Requirement: Revalidación integral y completitud obligatoria en el envío

El sistema `MS-POS` SHALL revalidar en servidor al ejecutar `POST /api/v1/borradores-postulacion/{borradorId}/enviar` la propiedad y estado `EN_PROGRESO` del borrador, perfil `COMPLETO`, convocatoria `PUBLICADA` vigente (`<= 23:59:59 UTC-4`), no doble beneficio y completitud de todos los documentos obligatorios (permitiendo omitir opcionales).

#### Scenario: Rechazo por documento obligatorio faltante

- **GIVEN** un borrador `EN_PROGRESO` al que le falta al menos un documento obligatorio
- **WHEN** el postulante ejecuta `POST /api/v1/borradores-postulacion/{borradorId}/enviar`
- **THEN** el sistema responde `422 Unprocessable Entity` con `codigo = DOCUMENTOS_OBLIGATORIOS_INCOMPLETOS` detallando los requisitos faltantes y sin crear la postulación.

#### Scenario: Rechazo por convocatoria cerrada, perfil incompleto o doble beneficio al momento del envío

- **GIVEN** un borrador con documentos obligatorios cargados pero cuya convocatoria ya superó `23:59:59 UTC-4`, o cuyo postulante tiene perfil `INCOMPLETO`, o presenta un conflicto de doble beneficio
- **WHEN** el postulante intenta enviar el borrador
- **THEN** el sistema rechaza la operación con el código específico (`422 CONVOCATORIA_CERRADA`, `422 PERFIL_INCOMPLETO`, `409 DOBLE_BENEFICIO_ACTIVO` o `409 CONFLICTO_BECA_ACTIVA`) sin crear la postulación ni cerrar el borrador.

### Requirement: Creación atómica en estado Recibida y congelamiento de documentos

El sistema `MS-POS` SHALL ejecutar en una única transacción atómica el cierre del `BorradorPostulacion` a estado `ENVIADO`, la creación de la `Postulacion` oficial en estado `RECIBIDA` con código único de comprobante y fecha/hora exacta de envío, y el congelamiento de todos sus `DocumentoPostulacion` en modo solo lectura (`congelado = true`, `estado = CONGELADO`), respondiendo `201 Created` con el comprobante de recepción.

#### Scenario: Envío formal exitoso con congelamiento de documentos

- **GIVEN** un postulante autenticado con borrador `EN_PROGRESO` que cumple todas las validaciones y tiene todos sus documentos obligatorios cargados
- **WHEN** confirma el envío mediante `POST /api/v1/borradores-postulacion/{borradorId}/enviar`
- **THEN** el sistema responde `201 Created` con el comprobante (`codigoPostulacion`, `estado = RECIBIDA`, `fechaEnvio` y documentos con `congelado = true`) y deja el borrador en estado `ENVIADO` bloqueando ediciones posteriores.

### Requirement: Concurrencia e idempotencia ante envíos simultáneos

El sistema `MS-POS` SHALL aplicar bloqueo optimista sobre `BorradorPostulacion` y restricción única `(postulante_id, convocatoria_id)` en `postulaciones.postulaciones` para garantizar que peticiones simultáneas sobre el mismo borrador o convocatoria nunca generen postulaciones duplicadas, rechazando la petición concurrente con `409 Conflict` (`POSTULACION_DUPLICADA` o `BORRADOR_NO_EDITABLE`).

#### Scenario: Rechazo seguro ante envío duplicado o concurrente

- **GIVEN** un borrador que ya fue enviado o una postulación existente para el par `(postulante_id, convocatoria_id)`
- **WHEN** se procesa una segunda petición de envío
- **THEN** el sistema responde `409 Conflict` y mantiene un único registro de `Postulacion` en la base de datos.

### Requirement: Trazabilidad y publicación asíncrona de PostulacionRecibida

Tras confirmar la transacción de envío, el sistema `MS-POS` SHALL registrar el hito inmutable en auditoría (`IPublicadorAuditoria`) y publicar el evento `PostulacionRecibida` (`IPublicadorEventosPostulacion`) para disparar de forma desacoplada la notificación al postulante y la verificación automática de elegibilidad.

#### Scenario: Registro de auditoría y publicación del evento tras el commit

- **GIVEN** un envío formal que supera todas las validaciones y confirma la transacción en base de datos
- **WHEN** finaliza el commit
- **THEN** el sistema registra el evento de auditoría con código y fecha de envío y publica `PostulacionRecibida` con `postulacionId`, `codigoPostulacion`, `postulanteId`, `convocatoriaId` y `fechaEnvio`.

### Requirement: Consulta de postulaciones propias y comprobante

El sistema `MS-POS` SHALL exponer `GET /api/v1/postulaciones/mias` y `GET /api/v1/postulaciones/{postulacionId}` para que el postulante autenticado consulte sus postulaciones enviadas, su comprobante y sus documentos congelados, respondiendo `404 POSTULACION_NO_ENCONTRADA` cuando la postulación no existe o pertenece a otro postulante.

#### Scenario: Aislamiento por propietario al consultar una postulación

- **GIVEN** una postulación perteneciente a otro postulante
- **WHEN** un postulante autenticado solicita `GET /api/v1/postulaciones/{postulacionId}`
- **THEN** el sistema responde `404 Not Found` con `codigo = POSTULACION_NO_ENCONTRADA`.

### Requirement: Revisión documental y rechazo con plazo por el coordinador

El sistema `MS-POS` SHALL permitir únicamente a usuarios autenticados con permiso atómico `postulaciones:revisar_documentos` (PBAC estricto, sin conflicto de interés) aprobar o rechazar documentos de una postulación en `EN_VERIFICACION` con elegibilidad `APROBADA` o `ANULADA_POR_EXCEPCION`, exigiendo motivo y `fechaLimiteCorreccion` al rechazar y publicando `DocumentoPostulacionRechazado`.

#### Scenario: Rechazo de documento con motivo y asignación de plazo de gracia

- **GIVEN** un usuario autenticado con permiso `postulaciones:revisar_documentos` (incluso con un rol personalizado nuevo) sin conflicto de interés revisando una postulación en `EN_VERIFICACION` con elegibilidad aprobada
- **WHEN** rechaza un documento proporcionando un motivo válido
- **THEN** el documento cambia a `RECHAZADO` con el motivo y la `fechaLimiteCorreccion` (por defecto `Convocatoria.FechaLimiteSubsanacionDocumentos`), queda habilitado para subsanación y se publica `DocumentoPostulacionRechazado`.

#### Scenario: Rechazo de acceso a miembro del comité o coordinador con conflicto de interés

- **GIVEN** un usuario con rol `MIEMBRO_COMITE` sin el permiso `postulaciones:revisar_documentos` o un operador con conflicto de interés declarado sobre la postulación
- **WHEN** intenta aprobar, rechazar o reabrir documentos de la postulación
- **THEN** el sistema bloquea la operación (`403 Forbidden` con `codigo = PERMISO_DENEGADO` o `409 Conflict`) sin alterar el estado del expediente.

#### Scenario: Rechazo de acceso por rol sin permiso PBAC y acceso permitido con rol personalizado

- **GIVEN** un usuario con rol `COORDINADOR_PROGRAMA` sin `postulaciones:revisar_documentos`, y otro usuario con un rol personalizado nuevo que sí posee `postulaciones:revisar_documentos`
- **WHEN** ambos intentan aprobar, rechazar o reabrir subsanación documental
- **THEN** el primero recibe `403 Forbidden` (`codigo = PERMISO_DENEGADO`) y el segundo es autorizado sin cambios de código.

---

### Requirement: Subsanación versionada dentro del plazo de corrección

El sistema `MS-POS` SHALL permitir al postulante titular subir un archivo corregido (`<= 5 MB`, PDF/PNG/JPG) exclusivamente para un documento en estado `RECHAZADO` o `NO_SUBSANADO` reabierto mientras `Postulacion.Estado == EN_VERIFICACION` y `ahora <= fechaLimiteCorreccion`, incluso si la convocatoria global ya cerró, creando la versión `N+1` inmutable en `HistorialDocumentoPostulacion`, cambiando el documento a `CORREGIDO` y publicando `DocumentoPostulacionSubsanado`.

#### Scenario: Subsanación exitosa con convocatoria global cerrada pero plazo de corrección vigente

- **GIVEN** un postulante cuyo documento está `RECHAZADO` con `ahora <= fechaLimiteCorreccion` aunque `Convocatoria.FechaCierre` ya expiró
- **WHEN** sube un archivo PDF/PNG/JPG válido de tamaño `<= 5 MB` mediante `PUT /api/v1/postulaciones/{postulacionId}/documentos/{documentoRequeridoId}/subsanar`
- **THEN** el sistema guarda el archivo como versión `N+1` sin eliminar la versión previa, registra el historial inmutable, cambia el documento a `CORREGIDO` y publica `DocumentoPostulacionSubsanado`.

#### Scenario: Bloqueo por plazo de subsanación vencido

- **GIVEN** un documento en `RECHAZADO` cuya `fechaLimiteCorreccion` ya fue superada (`ahora > fechaLimiteCorreccion`)
- **WHEN** el postulante intenta subir la corrección
- **THEN** el sistema responde `409 Conflict` con `codigo = PLAZO_SUBSANACION_VENCIDO` y no modifica el documento.

### Requirement: Vencimiento automático de subsanaciones expiradas

El sistema `MS-POS` SHALL ejecutar un proceso periódico en segundo plano (`VencerSubsanacionDocumentosJob`) que, cuando `ahora > fechaLimiteCorreccion` sin subsanación, transicione el documento a `NO_SUBSANADO` y la postulación de `EN_VERIFICACION` a `NO_ELEGIBLE` con `causaNoElegibilidad = DOCUMENTACION_NO_SUBSANADA`, respetando concurrencia optimista.

#### Scenario: Vencimiento automático hacia No Elegible por documentación no subsanada

- **GIVEN** una postulación en `EN_VERIFICACION` con un documento en `RECHAZADO` cuyo plazo venció (`ahora > fechaLimiteCorreccion`)
- **WHEN** se ejecuta el proceso de vencimiento de subsanaciones
- **THEN** el documento pasa a `NO_SUBSANADO` y la postulación pasa a `NO_ELEGIBLE` con `causaNoElegibilidad = DOCUMENTACION_NO_SUBSANADA`.

### Requirement: Reapertura excepcional de subsanación documental

El sistema `MS-POS` SHALL permitir únicamente a usuarios autenticados con permiso atómico `postulaciones:revisar_documentos` (sin conflicto de interés) reabrir la subsanación documental en postulaciones `NO_ELEGIBLE` por `DOCUMENTACION_NO_SUBSANADA`, exigiendo justificación (`>= 10` caracteres) y nueva fecha futura, devolviendo a `EN_VERIFICACION`, registrando auditoría RF-35 y publicando `SubsanacionDocumentalReabierta`.

#### Scenario: Reapertura exitosa y posterior subsanación de documento no subsanado

- **GIVEN** una postulación en `NO_ELEGIBLE` por `DOCUMENTACION_NO_SUBSANADA` y un usuario con permiso `postulaciones:revisar_documentos` sin conflicto de interés
- **WHEN** ejecuta la reapertura con justificación válida (`>= 10` caracteres) y una fecha futura
- **THEN** la postulación vuelve a `EN_VERIFICACION`, los documentos `NO_SUBSANADO` quedan habilitados hasta la nueva fecha límite (permitiendo `NO_SUBSANADO → CORREGIDO`), se audita la acción y se publica `SubsanacionDocumentalReabierta`.

#### Scenario: Rechazo de reapertura por causa distinta a documentación no subsanada

- **GIVEN** una postulación en `NO_ELEGIBLE` con `causaNoElegibilidad = REGLA_ELEGIBILIDAD` y un usuario con permiso `postulaciones:revisar_documentos`
- **WHEN** intenta ejecutar `ReabrirSubsanacionDocumental`
- **THEN** el sistema rechaza la operación (`409 Conflict`) sin modificar el estado de la postulación.

### Requirement: Avance automático a evaluación al aprobar todos los documentos obligatorios

El sistema `MS-POS` SHALL transicionar automáticamente la postulación de `EN_VERIFICACION` a `EN_EVALUACION` cuando todos los documentos obligatorios alcanzan el estado `APROBADO` y la elegibilidad automática se encuentra `APROBADA` o `ANULADA_POR_EXCEPCION`.

#### Scenario: Transición automática a En Evaluación al aprobar el último obligatorio

- **GIVEN** una postulación en `EN_VERIFICACION` con elegibilidad aprobada o anulada por excepción y un último documento obligatorio pendiente de aprobación
- **WHEN** el coordinador aprueba ese documento obligatorio
- **THEN** el documento pasa a `APROBADO` y la postulación transiciona automáticamente a `EN_EVALUACION`.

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

### Requirement: Otorgamiento interno de postulación adjudicable

El sistema `MS-POS` SHALL exponer `POST /internal/v1/postulaciones/{postulacionId:guid}/otorgar` sin cuerpo JSON para transicionar una `Postulacion` adjudicable de `EN_EVALUACION` a `OTORGADA` (`RF-15`). SHALL exigir `Idempotency-Key` no vacío tras `Trim()` (máximo 128 caracteres), aceptar `X-Correlation-Id` opcional (o usar `postulacionId`), validar existencia (`404`), registrar historial y `PostulacionOtorgada` y responder `204 No Content`.

#### Scenario: Otorgamiento exitoso de postulación confirmada dentro de cupo con correlación explícita

- **GIVEN** una `Postulacion` existente en estado `EN_EVALUACION` cuyo resultado consolidado tiene ranking `CONFIRMADO` y clasificación `DENTRO_DE_CUPO`, y un llamador interno autorizado
- **WHEN** invoca `POST /internal/v1/postulaciones/{postulacionId}/otorgar` con `Idempotency-Key: otorgar-<ofertaId>` y un `X-Correlation-Id` con `Guid` válido no vacío
- **THEN** el sistema responde `204 No Content`, transiciona la postulación a `OTORGADA`, registra `HistorialEstadoPostulacion` (`EN_EVALUACION → OTORGADA`, `motivo = "Otorgamiento confirmado por MS-BEC [Idempotency-Key: otorgar-<ofertaId>]"`, `correlacionId = X-Correlation-Id`, actor resuelto y fecha UTC) y registra el evento puro de dominio `PostulacionOtorgada`.

#### Scenario: Otorgamiento exitoso de postulación promovida desde lista de espera sin X-Correlation-Id válido

- **GIVEN** una `Postulacion` existente en estado `EN_EVALUACION` cuyo resultado consolidado está en ranking `CONFIRMADO` con clasificación `LISTA_DE_ESPERA` y su `EntradaListaEspera` se encuentra promovida (`EstaPromovida == true`)
- **WHEN** un llamador interno autorizado invoca `POST /internal/v1/postulaciones/{postulacionId}/otorgar` con `Idempotency-Key` válida y sin `X-Correlation-Id` (o con un valor que no sea `Guid` válido)
- **THEN** el sistema responde `204 No Content`, transiciona la postulación a `OTORGADA` y persiste `HistorialEstadoPostulacion` utilizando `postulacionId` como `correlacionId`.

#### Scenario: Rechazo por encabezado Idempotency-Key ausente, vacío o mayor a 128 caracteres

- **GIVEN** un llamador interno autorizado y un `postulacionId` válido
- **WHEN** invoca `POST /internal/v1/postulaciones/{postulacionId}/otorgar` omitiendo `Idempotency-Key`, enviando solo espacios o enviando una clave con más de 128 caracteres tras `Trim()`
- **THEN** el sistema responde `400 Bad Request` con `ProblemDetails` de validación (`codigo = IDEMPOTENCY_KEY_REQUERIDA` cuando falta o está vacía, o código de validación cuando supera 128 caracteres) sin consultar ni modificar la postulación.

#### Scenario: Rechazo cuando la postulación no existe

- **GIVEN** un `postulacionId` que no corresponde a ninguna `Postulacion` registrada
- **WHEN** un llamador interno autorizado invoca `POST /internal/v1/postulaciones/{postulacionId}/otorgar` con una `Idempotency-Key` válida
- **THEN** el sistema responde `404 Not Found` con `ProblemDetails` y `codigo = POSTULACION_NO_ENCONTRADA`.

### Requirement: Idempotencia sin tabla adicional al otorgar una postulación

Cuando una `Postulacion` ya se encuentra en estado `OTORGADA`, `MS-POS` SHALL verificar en `HistorialEstadoPostulacion` si la transición hacia `OTORGADA` registra exactamente la misma `Idempotency-Key` mediante el formato determinista `Otorgamiento confirmado por MS-BEC [Idempotency-Key: <clave>]`. Si coincide, SHALL responder `204 No Content` sin mutar la entidad ni incrementar `Version`; si no coincide, SHALL responder `409 Conflict` con `codigo = POSTULACION_YA_OTORGADA`.

#### Scenario: Reintento idempotente con la misma Idempotency-Key sobre postulación ya otorgada

- **GIVEN** una `Postulacion` que ya transicionó a `OTORGADA` con `Idempotency-Key: otorgar-oferta-1` y versión `V`
- **WHEN** se reintenta `POST /internal/v1/postulaciones/{postulacionId}/otorgar` con la misma clave `otorgar-oferta-1`
- **THEN** el sistema responde `204 No Content` sin ejecutar escrituras en base de datos, conservando `Estado = OTORGADA`, la misma `Version = V` y un único registro de historial hacia `OTORGADA`.

#### Scenario: Rechazo con conflicto al intentar otorgar con distinta Idempotency-Key

- **GIVEN** una `Postulacion` que ya transicionó a `OTORGADA` con `Idempotency-Key: otorgar-oferta-1`
- **WHEN** se invoca `POST /internal/v1/postulaciones/{postulacionId}/otorgar` con una clave diferente `otorgar-oferta-2` (o con un prefijo/subcadena distinta)
- **THEN** el sistema responde `409 Conflict` con `ProblemDetails` y `codigo = POSTULACION_YA_OTORGADA`, sin alterar el agregado ni su historial.

### Requirement: Guardas de estado, adjudicabilidad y concurrencia optimista al otorgar

Si la `Postulacion` está en un estado distinto de `EN_EVALUACION` y `OTORGADA`, `MS-POS` SHALL responder `409 Conflict` (`TRANSICION_INVALIDA`). En `EN_EVALUACION`, SHALL aplicar la regla compartida de adjudicabilidad (`Confirmado && DentroDeCupo`, o `Confirmado && ListaDeEspera && EstaPromovida`) y rechazar con `422 Unprocessable Entity` (`POSTULACION_NO_OTORGABLE`) si no se cumple. Ante colisión de `Version` al persistir, SHALL responder `409 Conflict` (`CONFLICTO_CONCURRENCIA`).

#### Scenario: Rechazo por transición inválida desde un estado distinto de En Evaluación y Otorgada

- **GIVEN** una `Postulacion` en estado `RECIBIDA`, `EN_VERIFICACION`, `NO_ELEGIBLE`, `RECHAZADA` o `RETIRADA`
- **WHEN** un llamador interno autorizado solicita su otorgamiento con `Idempotency-Key` válida
- **THEN** el sistema responde `409 Conflict` con `ProblemDetails` y `codigo = TRANSICION_INVALIDA` sin alterar el estado de la postulación.

#### Scenario: Rechazo con 422 cuando la postulación en evaluación no es adjudicable

- **GIVEN** una `Postulacion` en estado `EN_EVALUACION` que carece de resultado consolidado, tiene ranking en estado `PROVISIONAL`, o está en `LISTA_DE_ESPERA` sin promoción (`EstaPromovida == false`)
- **WHEN** un llamador interno autorizado solicita su otorgamiento con `Idempotency-Key` válida
- **THEN** el sistema responde `422 Unprocessable Entity` con `ProblemDetails` y `codigo = POSTULACION_NO_OTORGABLE` sin transicionar la postulación ni guardar cambios.

#### Scenario: Conflicto de concurrencia optimista ante modificaciones simultáneas

- **GIVEN** una `Postulacion` adjudicable en estado `EN_EVALUACION` con versión `V` cargada simultáneamente por dos transacciones concurrentes
- **WHEN** la primera transacción confirma un cambio incrementando `Version` y la segunda intenta persistir el otorgamiento con la versión obsoleta `V`
- **THEN** el sistema detecta la colisión optimista y responde `409 Conflict` con `ProblemDetails` y `codigo = CONFLICTO_CONCURRENCIA`.

### Requirement: Autorización M2M y resolución del actor en el otorgamiento interno

El endpoint `POST /internal/v1/postulaciones/{postulacionId:guid}/otorgar` SHALL exigir autenticación JWT (`401`) y autorizar únicamente tokens con scope `postulaciones.internal.write` (`scope`/`scp`) o permiso `postulaciones:escribir` (`permissions`), devolviendo `403 Forbidden` (`PERMISO_DENEGADO`) en otro caso. Para auditoría SHALL usar el `UsuarioId` del token (si es un `Guid` válido no vacío) o `UsuarioSistema.Id`.

#### Scenario: Autorización M2M válida con scope postulaciones.internal.write o permiso postulaciones:escribir

- **GIVEN** una petición con token de servicio autenticado que incluye `scope`/`scp` `"postulaciones.internal.write"` (incluso sin claim `sub` GUID) o claim `permissions` `"postulaciones:escribir"`
- **WHEN** invoca `POST /internal/v1/postulaciones/{postulacionId}/otorgar` con una `Idempotency-Key` válida sobre una postulación adjudicable
- **THEN** la autorización se concede, la operación responde `204 No Content` y el actor registrado en `HistorialEstadoPostulacion` es el `UsuarioId` del token cuando existe un GUID válido no vacío o `UsuarioSistema.Id` en caso contrario.

#### Scenario: Rechazo 401 sin credenciales y 403 con scope o rol insuficiente

- **GIVEN** una petición sin token de autenticación, o una petición autenticada que solo posee `postulaciones.internal.read` o roles de usuario final (`POSTULANTE`, `COORDINADOR_PROGRAMA`) sin `postulaciones.internal.write` ni `postulaciones:escribir`
- **WHEN** invoca `POST /internal/v1/postulaciones/{postulacionId}/otorgar`
- **THEN** la petición anónima recibe `401 Unauthorized` y la petición sin permisos de escritura interna recibe `403 Forbidden` con `ProblemDetails` y `codigo = PERMISO_DENEGADO`.

### Requirement: Aprovisionamiento de clientScopes internos de MS-POS en Keycloak

El realm compartido de Keycloak `ascenso` SHALL declarar los `clientScopes` `postulaciones.internal.read` y `postulaciones.internal.write` con inclusión en el scope del token (`include.in.token.scope = "true"`) y asignarlos en `defaultClientScopes` del cliente de servicio `ms-bec-internal`, manteniendo sincronizado el fixture local derivado mediante el script de generación del repositorio.

#### Scenario: Scopes internos de MS-POS disponibles para ms-bec-internal en Keycloak

- **GIVEN** la definición compartida del realm `ascenso` y el fixture local derivado para desarrollo/E2E
- **WHEN** `ms-bec-internal` solicita un token `client_credentials` en Keycloak
- **THEN** ambos `clientScopes` (`postulaciones.internal.read` y `postulaciones.internal.write`) están declarados con `include.in.token.scope = "true"`, figuran en `defaultClientScopes` de `ms-bec-internal` y el fixture local derivado supera la verificación automatizada de sincronización.

### Requirement: Validación fail-closed de 2FA en anulación y alcance por programa sin bloquear titularidad
El sistema `MS-POS` SHALL exigir verificación de segundo factor (2FA) por defecto (`true`) en la anulación excepcional de elegibilidad, permitiendo desactivación únicamente mediante configuración explícita. Además, SHALL aplicar el alcance `programa_ids` de forma *fail-closed* para accesos administrativos no globales sin bloquear nunca al postulante titular sobre su propia postulación.

#### Scenario: Anulación rechazada cuando falta el segundo factor por defecto
- **WHEN** un coordinador autenticado sin evidencia de 2FA en el token invoca la anulación excepcional de elegibilidad con la configuración por defecto
- **THEN** el sistema responde `403 Forbidden` con `codigo = SEGUNDO_FACTOR_REQUERIDO` y mensaje de negocio sin mencionar infraestructura interna

#### Scenario: Acceso administrativo denegado si coordinador no global carece de `programa_ids`
- **WHEN** un coordinador sin alcance global y con lista `programa_ids` nula o vacía solicita el detalle, archivo o verificación de una postulación ajena
- **THEN** el sistema deniega el acceso con `403 Forbidden` o `404 Not Found` según corresponda sin exponer el expediente

#### Scenario: Titular con rol dual de coordinador conserva acceso a su propia postulación
- **WHEN** un usuario con rol de coordinador restringido a otro programa consulta su propia postulación donde es el postulante titular
- **THEN** el sistema responde `200 OK` con su expediente completo

### Requirement: Validación de ventana de convocatoria en resumen previo al envío y mensajes sin fugas técnicas
El sistema `MS-POS` SHALL evaluar `convocatoria.EstaAbiertaEn(ahora)` mediante `TimeProvider` inyectado al construir el resumen previo al envío, y SHALL devolver motivos y mensajes de excepción en español de negocio sin exponer nombres internos de microservicios, proveedores de identidad ni claves técnicas.

#### Scenario: Resumen previo al envío indica bloqueo tras el cierre de la convocatoria
- **WHEN** el postulante consulta `GET /api/v1/borradores-postulacion/{id}/resumen-envio` después de la fecha y hora de cierre de la convocatoria
- **THEN** el sistema responde `200 OK` con `puedeEnviar = false` e indica que la convocatoria ya cerró

#### Scenario: Motivo de historial y errores libres de jerga técnica
- **WHEN** el sistema registra un otorgamiento en el historial o devuelve una excepción de integración o segundo factor
- **THEN** los textos visibles al usuario no contienen `MS-PRG`, `MS-BEC`, `Keycloak` ni `Idempotency-Key` crudo

### Requirement: Concurrencia optimista con mensaje de dominio en español
El sistema `MS-POS` SHALL traducir los conflictos de concurrencia de persistencia a un error de dominio `409 Conflict` con mensaje comprensible en español, sin filtrar el mensaje técnico en inglés del motor de persistencia.

#### Scenario: Conflicto de actualización concurrente devuelve mensaje en español
- **WHEN** dos operaciones intentan modificar la misma postulación con la misma versión y la segunda falla por concurrencia
- **THEN** el sistema responde `409 Conflict` con mensaje de dominio en español sin texto en inglés de EF Core
