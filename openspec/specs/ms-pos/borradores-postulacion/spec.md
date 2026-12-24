# ms-pos/borradores-postulacion Specification

## Purpose

Definir el inicio y retomado idempotente de borradores de postulación (`BorradorPostulacion`) en `MS-POS`, validando prerrequisitos de perfil completo, vigencia síncrona de la convocatoria en `MS-PRG`, regla de no doble beneficio (`DEC-05`) contra `MS-PRG` y `MS-BEC`, unicidad concurrente en PostgreSQL y aislamiento en la consulta de borradores propios.

## Requirements

### Requirement: Inicio o retomado de borrador de postulación

El sistema `MS-POS` SHALL exponer `POST /api/v1/borradores-postulacion` para usuarios autenticados, creando un `BorradorPostulacion` en estado `EN_PROGRESO` cuando el postulante cumple todas las validaciones y no tiene borrador previo en esa convocatoria (`201 Created`), o retomando el borrador `EN_PROGRESO` existente (`200 OK`) sin crear duplicados.

#### Scenario: Creación exitosa de un nuevo borrador

- **GIVEN** un postulante autenticado con perfil `COMPLETO`, una convocatoria `PUBLICADA` dentro de su ventana vigente y sin conflictos de doble beneficio ni postulación previa
- **WHEN** envía `POST /api/v1/borradores-postulacion` con el `convocatoriaId`
- **THEN** el sistema crea el `BorradorPostulacion` en estado `EN_PROGRESO`, responde `201 Created` e incluye los documentos requeridos de la convocatoria para continuar hacia la carga de soporte.

#### Scenario: Retomado idempotente de un borrador existente

- **GIVEN** un postulante autenticado que ya posee un `BorradorPostulacion` en estado `EN_PROGRESO` para una convocatoria vigente
- **WHEN** vuelve a enviar `POST /api/v1/borradores-postulacion` para esa misma convocatoria
- **THEN** el sistema responde `200 OK` devolviendo el mismo borrador existente sin crear un segundo registro.

#### Scenario: Rechazo cuando la postulación ya fue enviada

- **GIVEN** un postulante autenticado cuyo borrador para la convocatoria ya se encuentra en estado `ENVIADO`
- **WHEN** intenta ejecutar `POST /api/v1/borradores-postulacion` para la misma convocatoria
- **THEN** el sistema responde `409 Conflict` con `codigo = POSTULACION_DUPLICADA` y no crea otro borrador.

### Requirement: Validación de perfil completo del postulante

El sistema `MS-POS` SHALL bloquear el inicio de un borrador si el usuario autenticado no tiene perfil registrado o si su `Postulante` está en estado `INCOMPLETO`, respondiendo `422 Unprocessable Entity` con `codigo = PERFIL_INCOMPLETO` e indicando la sección que debe completar antes de aplicar.

#### Scenario: Rechazo por usuario sin perfil registrado

- **GIVEN** un usuario autenticado que todavía no ha registrado su perfil de postulante
- **WHEN** intenta iniciar un borrador en una convocatoria
- **THEN** el sistema responde `422 Unprocessable Entity` con `codigo = PERFIL_INCOMPLETO` indicando que debe completar el registro de datos personales y académicos.

#### Scenario: Rechazo por perfil en estado incompleto

- **GIVEN** un postulante autenticado con `estadoPerfil = INCOMPLETO`
- **WHEN** intenta iniciar un borrador en una convocatoria
- **THEN** el sistema responde `422 Unprocessable Entity` con `codigo = PERFIL_INCOMPLETO` indicando que debe completar su perfil socioeconómico y grupo familiar.

### Requirement: Validación síncrona de vigencia de la convocatoria

El sistema `MS-POS` SHALL validar en tiempo real contra `MS-PRG` y el reloj del servidor que la convocatoria esté `PUBLICADA` y que el instante actual se encuentre entre `fechaApertura` y `fechaCierre` (inclusive), rechazando convocatorias inexistentes/no publicadas con `404` y convocatorias cerradas o fuera de ventana con `422 CONVOCATORIA_CERRADA`.

#### Scenario: Rechazo por convocatoria cerrada o vencida

- **GIVEN** una convocatoria en estado `CERRADA` o cuya `fechaCierre` (23:59:59 UTC-4) ya fue superada por el reloj del servidor
- **WHEN** un postulante intenta iniciar o retomar un borrador en esa convocatoria
- **THEN** el sistema responde `422 Unprocessable Entity` con `codigo = CONVOCATORIA_CERRADA` y no crea el borrador.

#### Scenario: Rechazo por convocatoria inexistente o en borrador

- **GIVEN** una convocatoria inexistente o en estado `BORRADOR` o `CANCELADA` en `MS-PRG`
- **WHEN** un postulante intenta iniciar un borrador
- **THEN** el sistema responde `404 Not Found` con `codigo = CONVOCATORIA_NO_ENCONTRADA`.

### Requirement: Validación de regla de no doble beneficio

El sistema `MS-POS` SHALL consultar la política del programa en `MS-PRG` y las becas activas del postulante en `MS-BEC` de forma *fail-closed*, bloqueando el inicio del borrador con `422 Unprocessable Entity` (`codigo = DOBLE_BENEFICIO`) si el postulante ya posee una beca `ACTIVA` de cobertura `TOTAL` al aplicar a otro programa `TOTAL`, o si posee una beca `ACTIVA` en el mismo periodo académico sin acumulación permitida en ambos programas.

#### Scenario: Rechazo por doble beca de cobertura total

- **GIVEN** un postulante con una beca `ACTIVA` de modalidad `TOTAL` en `MS-BEC` y una convocatoria cuyo programa es de modalidad `TOTAL`
- **WHEN** intenta iniciar un borrador de postulación
- **THEN** el sistema responde `422 Unprocessable Entity` con `codigo = DOBLE_BENEFICIO` indicando el conflicto de cobertura total.

#### Scenario: Rechazo por beca activa en el mismo periodo sin acumulación

- **GIVEN** un postulante con una beca `ACTIVA` en el mismo `periodoAcademicoId` de la convocatoria donde el programa actual o el destino tiene `permiteAcumulacion = false`
- **WHEN** intenta iniciar un borrador de postulación
- **THEN** el sistema responde `422 Unprocessable Entity` con `codigo = DOBLE_BENEFICIO` indicando que no se permite acumulación en el periodo.

#### Scenario: Aceptación cuando ambos programas permiten acumulación

- **GIVEN** un postulante con una beca `ACTIVA` de modalidad `PARCIAL` con `permiteAcumulacion = true` en el mismo periodo y una convocatoria de modalidad `PARCIAL` con `permiteAcumulacion = true`
- **WHEN** intenta iniciar un borrador de postulación
- **THEN** el sistema permite crear el borrador y responde `201 Created`.

#### Scenario: Falla cerrada ante indisponibilidad de MS-BEC o MS-PRG

- **GIVEN** que `MS-BEC` o `MS-PRG` no responde, excede el timeout o devuelve un error inesperado
- **WHEN** el postulante intenta iniciar un borrador
- **THEN** el sistema responde `503 Service Unavailable` con `codigo = DEPENDENCIA_NO_DISPONIBLE` y no persiste ningún borrador.

### Requirement: Unicidad concurrente en base de datos

El sistema `MS-POS` SHALL garantizar mediante una restricción única compuesta `(postulante_id, convocatoria_id)` en `postulaciones.borradores_postulacion` que dos solicitudes concurrentes del mismo postulante para la misma convocatoria nunca generen borradores duplicados.

#### Scenario: Resiliencia ante doble clic concurrente

- **GIVEN** dos solicitudes simultáneas de `POST /api/v1/borradores-postulacion` del mismo postulante para la misma convocatoria
- **WHEN** PostgreSQL rechaza la segunda inserción por violación de la restricción única `(postulante_id, convocatoria_id)`
- **THEN** la base de datos impide el duplicado y la aplicación resuelve devolviendo el borrador `EN_PROGRESO` existente (`200 OK`) o `409 POSTULACION_DUPLICADA` si ya fue enviado.

### Requirement: Consulta de borradores propios del postulante

El sistema `MS-POS` SHALL exponer `GET /api/v1/borradores-postulacion/mios` y `GET /api/v1/borradores-postulacion/{borradorId}` para que el postulante autenticado consulte exclusivamente sus propios borradores, respondiendo `404 BORRADOR_NO_ENCONTRADO` si el borrador no existe o pertenece a otro postulante, e incluyendo en el detalle los documentos requeridos, los documentos ya cargados y el indicador de completitud de obligatorios.

#### Scenario: Listado de borradores propios

- **GIVEN** un postulante autenticado con borradores registrados
- **WHEN** consulta `GET /api/v1/borradores-postulacion/mios`
- **THEN** el sistema responde `200 OK` únicamente con los borradores asociados a su `postulanteId`.

#### Scenario: Aislamiento de borrador ajeno

- **GIVEN** un borrador perteneciente a otro postulante
- **WHEN** el usuario autenticado consulta `GET /api/v1/borradores-postulacion/{borradorId}`
- **THEN** el sistema responde `404 Not Found` con `codigo = BORRADOR_NO_ENCONTRADO`.

#### Scenario: Detalle con documentos cargados e indicador de completitud

- **GIVEN** un postulante autenticado con un borrador que tiene 1 de 2 documentos obligatorios cargados
- **WHEN** consulta `GET /api/v1/borradores-postulacion/{borradorId}`
- **THEN** el sistema responde `200 OK` con el listado de documentos requeridos (diferenciando obligatorios y opcionales), los metadatos de los documentos ya cargados y el conteo `obligatoriosCargados = 1` de `totalObligatorios = 2`.

### Requirement: Carga y reemplazo de documentos de soporte en el borrador

El sistema `MS-POS` SHALL exponer `PUT /api/v1/borradores-postulacion/{borradorId}/documentos/{documentoRequeridoId}` (`multipart/form-data`) para que el postulante titular suba o reemplace individualmente un archivo en Firebase Storage, registrando su metadato de forma atómica sin alterar los demás documentos del borrador ni generar duplicados.

#### Scenario: Carga individual exitosa de un documento válido

- **GIVEN** un postulante autenticado con un borrador `EN_PROGRESO` en una convocatoria vigente y un archivo PDF válido menor o igual a 5 MB
- **WHEN** envía `PUT /api/v1/borradores-postulacion/{borradorId}/documentos/{documentoRequeridoId}`
- **THEN** el sistema sube el archivo a Firebase Storage, persiste su metadato asociado al borrador y responde `200 OK` con el metadato del documento cargado.

#### Scenario: Reemplazo atómico de un documento ya cargado

- **GIVEN** un borrador `EN_PROGRESO` que ya tiene un archivo cargado para un `documentoRequeridoId`
- **WHEN** el postulante sube un nuevo archivo válido para el mismo `documentoRequeridoId`
- **THEN** el sistema actualiza la referencia del documento sin crear duplicados y elimina el archivo anterior en almacenamiento.

### Requirement: Validación de formato, tamaño e integridad de archivos cargados

El sistema `MS-POS` SHALL validar en servidor que el archivo no esté vacío (`> 0` bytes), no exceda el tamaño máximo configurado (tope `5 MB`), corresponda a un tipo MIME permitido por el requisito de la convocatoria y tenga cabecera binaria válida, rechazando incumplimientos con `422 DOCUMENTO_SOPORTE_INVALIDO`.

#### Scenario: Rechazo por tamaño excedido, formato no permitido o archivo vacío o corrupto

- **GIVEN** un archivo de `0` bytes, mayor a `5 MB`, con MIME no permitido por el requisito o con contenido binario corrupto
- **WHEN** el postulante intenta cargarlo al borrador
- **THEN** el sistema responde `422 Unprocessable Entity` con `codigo = DOCUMENTO_SOPORTE_INVALIDO`
- **AND** no sube el archivo ni altera los demás documentos del borrador.

### Requirement: Eliminación y previsualización privada con URL firmada temporal

El sistema `MS-POS` SHALL exponer `DELETE /api/v1/borradores-postulacion/{borradorId}/documentos/{documentoRequeridoId}` para eliminar un documento cargado en un borrador vigente y `GET /api/v1/borradores-postulacion/{borradorId}/documentos/{documentoRequeridoId}/previsualizacion` para entregar una URL firmada temporal restringida al titular del borrador.

#### Scenario: Eliminación exitosa de un documento en borrador vigente

- **GIVEN** un borrador `EN_PROGRESO` en una convocatoria vigente con un documento cargado
- **WHEN** el postulante envía `DELETE /api/v1/borradores-postulacion/{borradorId}/documentos/{documentoRequeridoId}`
- **THEN** el sistema elimina el metadato de la base de datos, solicita el borrado del objeto en almacenamiento y responde `204 No Content`.

#### Scenario: Generación de URL firmada temporal para previsualización

- **GIVEN** un borrador propio con un documento cargado
- **WHEN** el postulante consulta `GET /api/v1/borradores-postulacion/{borradorId}/documentos/{documentoRequeridoId}/previsualizacion`
- **THEN** el sistema responde `200 OK` con una URL firmada temporal y su fecha de expiración.

### Requirement: Bloqueo de gestión documental por convocatoria cerrada o borrador enviado

El sistema `MS-POS` SHALL rechazar cualquier carga, reemplazo o eliminación de documentos cuando la convocatoria ya superó su fecha de cierre (`23:59:59 UTC-4`) con `422 CONVOCATORIA_CERRADA` o cuando el borrador ya fue enviado formalmente con `409 BORRADOR_NO_EDITABLE`.

#### Scenario: Rechazo de carga o eliminación con convocatoria cerrada

- **GIVEN** una convocatoria cuya `fechaCierre` (`23:59:59 UTC-4`) ya fue superada por el reloj del servidor
- **WHEN** el postulante intenta subir, reemplazar o eliminar un documento del borrador
- **THEN** el sistema responde `422 Unprocessable Entity` con `codigo = CONVOCATORIA_CERRADA`.

#### Scenario: Rechazo de carga o eliminación en borrador ya enviado

- **GIVEN** un borrador en estado `ENVIADO`
- **WHEN** el postulante intenta subir, reemplazar o eliminar un documento
- **THEN** el sistema responde `409 Conflict` con `codigo = BORRADOR_NO_EDITABLE`.

### Requirement: Unicidad documental concurrente por borrador y requisito

El sistema `MS-POS` SHALL imponer en PostgreSQL una restricción única compuesta `(borrador_postulacion_id, documento_requerido_id)` y una restricción `CHECK (tamanio_bytes > 0 AND tamanio_bytes <= 5242880)` sobre `postulaciones.documentos_soporte_borrador`.

#### Scenario: Protección ante inserción duplicada por concurrencia

- **GIVEN** un documento ya registrado para un par `(borrador_postulacion_id, documento_requerido_id)`
- **WHEN** una operación concurrente intenta insertar un segundo registro para el mismo par
- **THEN** PostgreSQL rechaza el duplicado mediante `ux_documentos_soporte_borrador_documento_requerido`.

### Requirement: Reactivación segura de borrador descartado ante condición de carrera y control de versión
El sistema `MS-POS` SHALL reactivar un borrador en estado `DESCARTADO` cuando una colisión de unicidad concurrente ocurre al iniciar o retomar la postulación, y SHALL exponer `Version` en el DTO del borrador aceptando `VersionEsperada` opcional al descartar para mantener retrocompatibilidad.

#### Scenario: Colisión de unicidad concurrente sobre borrador descartado
- **WHEN** dos solicitudes simultáneas intentan iniciar borrador para la misma convocatoria y el registro existente está en estado `DESCARTADO`
- **THEN** el manejador recarga el borrador para actualización, invoca `Reactivar(usuarioId, ahora)`, persiste los cambios y devuelve el borrador activo en `EN_PROGRESO`

#### Scenario: Descarte de borrador con `VersionEsperada` desactualizada
- **WHEN** el usuario intenta descartar un borrador enviando una `VersionEsperada` distinta a la versión persistida
- **THEN** el sistema responde `409 Conflict` con código de conflicto de concurrencia en español
