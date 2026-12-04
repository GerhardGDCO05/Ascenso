## ADDED Requirements

### Requirement: Transición de asignación a reasignada por conflicto desde cualquier estado vigente

El sistema `MS-POS` SHALL permitir que una `AsignacionEvaluacion` en `PENDIENTE`, `EN_PROGRESO` o `COMPLETADA` pase a `REASIGNADA_POR_CONFLICTO` exclusivamente por la declaración de un `ConflictoInteres` del evaluador asignado, para cumplir `RN-POS-06` (invalidación de la evaluación previa, incluida la ya enviada). `REASIGNADA_POR_CONFLICTO` SHALL ser terminal y SHALL NOT admitir transiciones posteriores. Esta regla extiende la tabla de transiciones de `EstadoAsignacionEvaluacion`, que originalmente solo contemplaba `PENDIENTE` y `EN_PROGRESO` como origen.

#### Scenario: Asignación completada reasignada por conflicto

- **GIVEN** una asignación `COMPLETADA`
- **WHEN** su evaluador declara conflicto de interés sobre la postulación
- **THEN** la asignación pasa a `REASIGNADA_POR_CONFLICTO` y deja de contar como vigente.

#### Scenario: Asignación ya reasignada no admite nuevas transiciones

- **GIVEN** una asignación `REASIGNADA_POR_CONFLICTO`
- **WHEN** se intenta iniciarla, completarla o reasignarla de nuevo
- **THEN** el dominio rechaza la operación con `AsignacionNoEvaluable` y no cambia su estado.

### Requirement: Exclusión de evaluadores con conflicto de interés en la asignación

El sistema `MS-POS` SHALL excluir de toda asignación (manual o automática, RF-06 y reemplazo por conflicto) a los usuarios con un `ConflictoInteres` declarado sobre la postulación (`RN-POS-04`: evaluadores "sin `ConflictoInteres`"). Este requisito SHALL prevalecer sobre la regla que permite re-asignar a un usuario cuya asignación previa estaba `REASIGNADA_POR_CONFLICTO` cuando dicha reasignación fue originada por su propio conflicto declarado. Una solicitud manual que incluya a un evaluador con conflicto SHALL rechazarse completa con `422 Unprocessable Entity` y `codigo = EVALUADOR_CON_CONFLICTO_INTERES`.

#### Scenario: Asignación manual de un evaluador con conflicto

- **GIVEN** un evaluador A con conflicto declarado sobre P
- **WHEN** el coordinador incluye a A en la asignación de P
- **THEN** responde `422` con `codigo = EVALUADOR_CON_CONFLICTO_INTERES` y no se persiste ninguna asignación de la solicitud.

#### Scenario: Selección automática omite a los evaluadores con conflicto

- **GIVEN** un comité con tres miembros elegibles de los cuales uno tiene conflicto sobre P
- **WHEN** el coordinador solicita selección automática de dos evaluadores
- **THEN** solo se asignan los dos miembros sin conflicto.

#### Scenario: Selección automática sin suficientes evaluadores sin conflicto

- **GIVEN** un comité donde, descartados los miembros con conflicto, no hay suficientes elegibles
- **WHEN** el coordinador solicita selección automática
- **THEN** responde `422` con `codigo = EVALUACIONES_INSUFICIENTES` y no se persiste nada.

### Requirement: Cierre de reemplazos pendientes al completar la asignación

El sistema `MS-POS` SHALL, cuando cualquier asignación nueva de RF-06 (manual o automática) cree nuevas asignaciones vigentes sobre una postulación con conflictos en `REEMPLAZO_PENDIENTE`, vincular cada nueva asignación al conflicto pendiente más antiguo (orden `fechaDeclaracion ASC`) llevándolo a `REEMPLAZADO` con `asignacionReemplazoId`, dentro de la misma transacción, sin exceder la cantidad de asignaciones nuevas creadas.

#### Scenario: Asignación manual cierra un reemplazo pendiente

- **GIVEN** un conflicto de evaluador en `REEMPLAZO_PENDIENTE` y un nuevo miembro elegible
- **WHEN** el coordinador asigna a ese miembro a la postulación
- **THEN** el conflicto pasa a `REEMPLAZADO` con `asignacionReemplazoId` igual a la nueva asignación.

#### Scenario: Más asignaciones nuevas que conflictos pendientes

- **GIVEN** un único conflicto `REEMPLAZO_PENDIENTE` y dos asignaciones nuevas
- **WHEN** se confirma la asignación
- **THEN** solo el conflicto pendiente se cierra y la segunda asignación no altera ningún otro conflicto.
