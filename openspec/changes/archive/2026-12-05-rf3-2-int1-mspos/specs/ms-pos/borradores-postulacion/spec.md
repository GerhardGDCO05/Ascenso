## MODIFIED Requirements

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

## ADDED Requirements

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
