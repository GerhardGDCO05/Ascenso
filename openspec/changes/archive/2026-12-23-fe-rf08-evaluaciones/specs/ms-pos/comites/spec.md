## MODIFIED Requirements

### Requirement: Asignaciones propias del evaluador con evaluación ciega

El sistema `MS-POS` SHALL permitir al usuario autenticado con permiso `evaluaciones:calificar` consultar sus propias asignaciones paginadas con filtro opcional por `estado`, incluyendo de forma aditiva `rubricaEvaluacionId` (`null` si la convocatoria no tiene comité o rúbrica vinculada) y omitiendo la identidad del postulante y de los coevaluadores (`RN-POS-04`).

#### Scenario: El evaluador ve solo sus asignaciones

- **GIVEN** asignaciones de varios evaluadores, donde una convocatoria del evaluador autenticado cuenta con un comité evaluador y una Rúbrica de Evaluación asociada
- **WHEN** el evaluador autenticado consulta `GET /api/v1/asignaciones-evaluacion/mis-asignaciones`
- **THEN** responde `200 OK` solo con las asignaciones de su propio usuario, con el total para paginar, `pagina` desde 1, `tamano` máximo 100, orden por `fechaLimiteEvaluacion` e `id`, y los campos `asignacionEvaluacionId`, `postulacionId`, `convocatoriaId`, `estado`, `fechaAsignacion`, `fechaLimiteEvaluacion` y `rubricaEvaluacionId` con el identificador de la rúbrica vigente para esa convocatoria
- **AND** omite cualquier campo que revele la identidad del postulante o de los coevaluadores.

#### Scenario: Asignación perteneciente a una convocatoria sin comité o sin rúbrica vinculada

- **GIVEN** un evaluador autenticado con una asignación propia cuya convocatoria todavía no tiene comité recuperable o no tiene una Rúbrica de Evaluación creada
- **WHEN** consulta `GET /api/v1/asignaciones-evaluacion/mis-asignaciones`
- **THEN** el sistema responde `200 OK` sin fallar la consulta y retorna `rubricaEvaluacionId` igual a `null` para dicha asignación, conservando íntegros los demás campos de evaluación ciega.

#### Scenario: Reutilización de resolución de rúbrica por convocatoria dentro de la misma página

- **GIVEN** un evaluador autenticado con múltiples asignaciones en la misma página que comparten el mismo `convocatoriaId`
- **WHEN** consulta `GET /api/v1/asignaciones-evaluacion/mis-asignaciones`
- **THEN** todas las asignaciones de esa convocatoria reciben el mismo `rubricaEvaluacionId` resuelto una sola vez por cada `convocatoriaId` distinto de la página actual.

#### Scenario: Filtro y paginación

- **GIVEN** un evaluador con asignaciones en distintos estados
- **WHEN** consulta con `estado = PENDIENTE`, `pagina` y `tamano`
- **THEN** recibe solo las `PENDIENTE` de esa página con su correspondiente `rubricaEvaluacionId`; un `tamano` mayor que 100, una `pagina` menor que 1 o un `estado` inválido responden `400 Bad Request`.
