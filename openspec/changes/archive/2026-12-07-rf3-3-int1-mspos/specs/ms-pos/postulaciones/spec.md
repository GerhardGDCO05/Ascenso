# ms-pos/postulaciones Specification

## Purpose

Definir el resumen previo al envío, la formalización atómica de `Postulacion` en estado `Recibida`, el congelamiento de `DocumentoPostulacion`, el control de concurrencia e idempotencia, la trazabilidad de envío, la publicación asíncrona del evento `PostulacionRecibida` y la consulta de postulaciones propias en `MS-POS`.

## ADDED Requirements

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
