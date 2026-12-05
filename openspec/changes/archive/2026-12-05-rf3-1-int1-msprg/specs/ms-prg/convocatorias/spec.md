## MODIFIED Requirements

### Requirement: Documentos requeridos antes de publicar

El sistema `MS-PRG` SHALL permitir consultar, agregar, editar y quitar `DocumentoRequerido` (obligatorios u opcionales, con descripción/instrucciones, formatos permitidos y tamaño máximo entre `1` y `5` MB) únicamente mientras la convocatoria esté en `BORRADOR`, exigiendo al menos un documento requerido para publicar y bloqueando con `409 CONVOCATORIA_NO_EDITABLE` cualquier mutación en estado `PUBLICADA`, `CERRADA` o `CANCELADA`.

#### Scenario: Asociación de documento requerido en borrador

- **GIVEN** una convocatoria en estado `BORRADOR`
- **WHEN** se agrega un documento requerido con tipo, nombre, obligatoriedad, formatos permitidos y tamaño máximo entre `1` y `5` MB
- **THEN** el sistema responde `201 Created`
- **AND** el documento queda asociado a la convocatoria.

#### Scenario: Edición y eliminación de documento requerido en borrador

- **GIVEN** una convocatoria en estado `BORRADOR` con un documento requerido registrado
- **WHEN** el coordinador edita sus instrucciones, obligatoriedad, formatos o tamaño máximo (`PUT`) o lo elimina (`DELETE`)
- **THEN** el sistema responde `200 OK` con el cambio aplicado mientras la convocatoria siga en `BORRADOR`.

#### Scenario: Rechazo por tamaño fuera de rango o sin formatos permitidos

- **GIVEN** una convocatoria en estado `BORRADOR`
- **WHEN** se intenta crear o editar un documento requerido con tamaño máximo `<= 0` o `> 5` MB, o sin formatos permitidos
- **THEN** el sistema responde `400 Bad Request` con `codigo = DOCUMENTO_REQUERIDO_INVALIDO`
- **AND** no modifica la convocatoria.

#### Scenario: Rechazo por nombre duplicado dentro de la misma convocatoria

- **GIVEN** una convocatoria en estado `BORRADOR` que ya tiene un documento requerido con el mismo nombre
- **WHEN** se intenta agregar o renombrar otro documento con ese nombre en la misma convocatoria
- **THEN** el sistema responde `409 Conflict` con `codigo = DOCUMENTO_REQUERIDO_DUPLICADO`
- **AND** no persiste el duplicado.

#### Scenario: Rechazo de alta, edición o eliminación en convocatoria publicada o posterior

- **GIVEN** una convocatoria en estado `PUBLICADA`, `CERRADA` o `CANCELADA`
- **WHEN** se intenta agregar (`POST`), editar (`PUT`) o eliminar (`DELETE`) un documento requerido
- **THEN** el sistema responde `409 Conflict` con `codigo = CONVOCATORIA_NO_EDITABLE`
- **AND** mantiene congelada la configuración documental.

#### Scenario: Rechazo de publicación sin documentos requeridos

- **GIVEN** una convocatoria en `BORRADOR` sin documentos requeridos
- **WHEN** se ejecuta `POST /api/v1/convocatorias/{id}/publicar`
- **THEN** el sistema responde `422 Unprocessable Entity` con `codigo = CONVOCATORIA_SIN_DOCUMENTOS`
- **AND** la convocatoria permanece en `BORRADOR`.

## ADDED Requirements

### Requirement: Consulta de documentos requeridos de una convocatoria

El sistema `MS-PRG` SHALL exponer `GET /api/v1/convocatorias/{convocatoriaId}/documentos-requeridos` para usuarios con permiso `convocatorias:leer`, devolviendo la lista de documentos requeridos configurados para la convocatoria o `404 CONVOCATORIA_NO_ENCONTRADA` si no existe.

#### Scenario: Consulta exitosa de documentos requeridos

- **GIVEN** una convocatoria existente con documentos requeridos configurados
- **WHEN** un usuario autorizado consulta `GET /api/v1/convocatorias/{convocatoriaId}/documentos-requeridos`
- **THEN** el sistema responde `200 OK` con la lista de documentos requeridos.

### Requirement: Unicidad y rango documental en base de datos

El sistema `MS-PRG` SHALL imponer en PostgreSQL sobre `programas.documentos_requeridos` la restricción `CHECK` `tamanio_maximo_mb BETWEEN 1 AND 5` y el índice único compuesto `ux_documentos_requeridos_convocatoria_nombre` sobre `(convocatoria_id, nombre)`.

#### Scenario: Rechazo de nombre duplicado a nivel de persistencia

- **GIVEN** un documento requerido persistido para una convocatoria
- **WHEN** dos peticiones concurrentes o una escritura directa intentan insertar el mismo nombre en la misma convocatoria
- **THEN** PostgreSQL rechaza la inserción duplicada y el sistema responde `409 Conflict` con `codigo = DOCUMENTO_REQUERIDO_DUPLICADO`.
