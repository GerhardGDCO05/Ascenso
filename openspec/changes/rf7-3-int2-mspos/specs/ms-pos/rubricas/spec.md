# Spec Delta

## ADDED Requirements

### Requirement: Clonación de una rúbrica como plantilla para una nueva convocatoria

El sistema `MS-POS` SHALL permitir al Coordinador de programa clonar una `RubricaEvaluacion` en estado `PUBLICADA` o `BLOQUEADA` hacia una convocatoria destino (del mismo programa por defecto o de otro `programaBecaDestinoId` opcional), creando una nueva rúbrica en `BORRADOR` con `rubricaOrigenClonadaId`, `fechaPublicacion`, `motivoBloqueo` y `fechaBloqueo` nulos, y una copia independiente de sus criterios.

#### Scenario: Clonación exitosa de una rúbrica publicada en el mismo programa

- **GIVEN** una rúbrica en estado `PUBLICADA` con criterios cuyos pesos suman `100.00`
- **WHEN** un `COORDINADOR_PROGRAMA` solicita clonarla para una nueva convocatoria sin enviar `programaBecaDestinoId` ni `nombre`
- **THEN** el sistema responde `201 Created` con una nueva rúbrica en estado `BORRADOR`, `soloLectura = false`, `programaBecaId` igual al de la rúbrica origen, `convocatoriaId` igual a la convocatoria destino, `nombre` heredado de la rúbrica origen, `rubricaOrigenClonadaId` igual al identificador de la rúbrica origen, `fechaPublicacion = null`, `motivoBloqueo = null`, `fechaBloqueo = null`, y todos los criterios copiados con nuevos identificadores y los mismos nombre, descripción, peso porcentual, rango de puntaje y orden.

#### Scenario: Clonación exitosa de una rúbrica bloqueada hacia otro programa con nombre personalizado

- **GIVEN** una rúbrica en estado `BLOQUEADA` con motivo y fecha de bloqueo registrados
- **WHEN** un `COORDINADOR_PROGRAMA` solicita clonarla indicando `programaBecaDestinoId`, `convocatoriaDestinoId` y un `nombre` personalizado válido
- **THEN** el sistema responde `201 Created` con una nueva rúbrica en estado `BORRADOR` asociada al programa y convocatoria destino, con el nombre personalizado normalizado, `rubricaOrigenClonadaId` apuntando a la rúbrica origen, `fechaPublicacion = null`, `motivoBloqueo = null` y `fechaBloqueo = null`.

#### Scenario: Rechazo por rúbrica origen en estado borrador

- **GIVEN** una rúbrica origen en estado `BORRADOR`
- **WHEN** un `COORDINADOR_PROGRAMA` intenta clonarla
- **THEN** el sistema responde `422 Unprocessable Entity` con `codigo = RUBRICA_ORIGEN_NO_CLONABLE` y no persiste ninguna rúbrica nueva.

#### Scenario: Rechazo por rúbrica origen inexistente

- **GIVEN** un identificador de rúbrica origen que no existe
- **WHEN** un `COORDINADOR_PROGRAMA` intenta clonarla
- **THEN** el sistema responde `404 Not Found` con `codigo = RUBRICA_NO_ENCONTRADA` y no persiste cambios.

#### Scenario: Rechazo por rúbrica duplicada en programa y convocatoria destino

- **GIVEN** una rúbrica origen `PUBLICADA` o `BLOQUEADA` y una rúbrica ya existente para la combinación `(programaDestinoId, convocatoriaDestinoId)` (incluida la misma pareja programa y convocatoria de origen)
- **WHEN** un `COORDINADOR_PROGRAMA` intenta clonarla hacia ese destino
- **THEN** el sistema responde `409 Conflict` con `codigo = RUBRICA_DUPLICADA` y no persiste cambios.

#### Scenario: Rechazo por datos de clonación inválidos

- **GIVEN** una solicitud de clonación con `convocatoriaDestinoId` vacío, `programaBecaDestinoId` presente pero vacío, o `nombre` presente pero vacío, solo espacios o mayor a `200` caracteres
- **WHEN** el sistema valida la solicitud
- **THEN** responde `400 Bad Request` con `codigo = VALIDACION_FALLIDA` y no persiste cambios.

### Requirement: Independencia y publicación de la rúbrica clonada

El sistema `MS-POS` SHALL garantizar que editar, agregar o eliminar criterios en una rúbrica clonada no altere la rúbrica origen ni sus criterios, y que la publicación de la rúbrica clonada exija nuevamente la suma exacta de pesos igual a `100.00`.

#### Scenario: Edición de la rúbrica clonada sin afectar la rúbrica original

- **GIVEN** una rúbrica clonada en estado `BORRADOR` a partir de una rúbrica origen `PUBLICADA` o `BLOQUEADA`
- **WHEN** el coordinador agrega, edita o elimina criterios en la rúbrica clonada
- **THEN** solo cambia la rúbrica clonada y la rúbrica origen conserva intactos su estado, sus criterios, sus pesos y sus fechas.

#### Scenario: Publicación de la rúbrica clonada exige suma exacta de 100.00

- **GIVEN** una rúbrica clonada cuyos criterios fueron modificados de modo que la suma de pesos es distinta de `100.00`
- **WHEN** el coordinador intenta publicarla
- **THEN** el sistema responde `422 Unprocessable Entity` con `codigo = PESOS_INVALIDOS` y la rúbrica clonada permanece en `BORRADOR`
- **AND** cuando el coordinador ajusta los criterios para que sumen exactamente `100.00` y vuelve a publicarla, responde `200 OK` con estado `PUBLICADA`.

### Requirement: Coherencia persistida de la referencia de clonación

El sistema `MS-POS` SHALL garantizar en la base de datos que `rubricaOrigenClonadaId`, cuando no es nulo, apunte a una rúbrica existente distinta de sí misma y no permita el borrado en cascada de rúbricas clonadas al eliminar la rúbrica origen.

#### Scenario: Rechazo de auto-referencia de clonación

- **GIVEN** una fila de rúbrica cuyo `rubrica_origen_clonada_id` es igual a su propio `id`
- **WHEN** se intenta persistir en la base de datos
- **THEN** la restricción `CHECK` rechaza la operación.

#### Scenario: Protección de integridad referencial sin cascada

- **GIVEN** una rúbrica origen que tiene al menos una rúbrica clonada apuntando a su identificador
- **WHEN** se intenta eliminar físicamente la rúbrica origen en la base de datos
- **THEN** la clave foránea rechaza la eliminación sin borrar en cascada las rúbricas clonadas.

## MODIFIED Requirements

### Requirement: Autorización por rol sobre las rúbricas

El sistema `MS-POS` SHALL exigir la política de escritura `CoordinadorPrograma` (rol `COORDINADOR_PROGRAMA` en el claim `roles`) para crear, clonar, editar, eliminar criterios y publicar rúbricas, y una política de lectura independiente (`LecturaRubrica`, que permite `COORDINADOR_PROGRAMA` y `MIEMBRO_COMITE`, este último solo en lectura) para consultarlas. Cualquier otro rol SHALL recibir `403 Forbidden` con `ProblemDetails` y `codigo = PERMISO_DENEGADO`, sin alterar los endpoints de Postulantes.

#### Scenario: Acceso del coordinador

- **GIVEN** un usuario autenticado con rol `COORDINADOR_PROGRAMA`
- **WHEN** invoca cualquier operación de rúbricas, incluida la clonación
- **THEN** el sistema procesa la solicitud según las reglas de negocio.

#### Scenario: Acceso del administrador financiero

- **GIVEN** un usuario autenticado con rol `ADMIN_FINANCIERO`
- **WHEN** intenta crear, clonar, editar, publicar o consultar una rúbrica
- **THEN** el sistema responde `403 Forbidden` con `codigo = PERMISO_DENEGADO` y no ejecuta la operación.

#### Scenario: Acceso de un miembro de comité

- **GIVEN** un usuario autenticado con rol `MIEMBRO_COMITE`
- **WHEN** consulta una rúbrica por identificador
- **THEN** el sistema responde `200 OK` con la rúbrica en solo lectura
- **AND** si intenta crear una rúbrica, clonar una rúbrica, agregar, editar o eliminar criterios o publicar, responde `403 Forbidden` con `codigo = PERMISO_DENEGADO` y no ejecuta la operación.

#### Scenario: Usuario sin autenticar

- **GIVEN** una solicitud sin token válido
- **WHEN** invoca cualquier operación de rúbricas, incluida la clonación
- **THEN** el sistema responde `401 Unauthorized`.

### Requirement: Consulta de la rúbrica

El sistema `MS-POS` SHALL devolver la rúbrica con `id`, `programaBecaId`, `convocatoriaId`, `nombre`, `estado`, `soloLectura`, `fechaPublicacion`, `motivoBloqueo`, `fechaBloqueo`, la lista de criterios ordenada por `orden`, la suma de pesos, la diferencia respecto de `100.00` y `rubricaOrigenClonadaId` (nulo cuando no fue clonada).

#### Scenario: Consulta exitosa

- **GIVEN** una rúbrica existente (creada desde cero o clonada)
- **WHEN** el coordinador o un miembro de comité la consulta por identificador
- **THEN** el sistema responde `200 OK` con todos sus datos (`soloLectura`, `fechaPublicacion`, `motivoBloqueo`, `fechaBloqueo`), criterios ordenados, suma de pesos, diferencia y `rubricaOrigenClonadaId` (`null` si fue creada desde cero o el identificador de origen si fue clonada).
