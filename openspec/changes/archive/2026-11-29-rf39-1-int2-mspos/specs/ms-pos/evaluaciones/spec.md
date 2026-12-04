## MODIFIED Requirements

### Requirement: Inmutabilidad tras el envío definitivo

El sistema `MS-POS` SHALL impedir cualquier modificación o reenvío de una `Evaluacion` una vez alcanzada la transición a `ENVIADA_DEFINITIVA` o `INVALIDADA_POR_CONFLICTO`. La única transición permitida desde `ENVIADA_DEFINITIVA` SHALL ser `INVALIDADA_POR_CONFLICTO`, ejecutada exclusivamente por la declaración de un `ConflictoInteres` del evaluador autor (`RN-POS-06`) y conservando puntajes, comentarios y `fechaEnvio` originales. `INVALIDADA_POR_CONFLICTO` SHALL ser un estado terminal.

#### Scenario: Intento de editar una evaluación ya enviada

- **GIVEN** una evaluación en estado `ENVIADA_DEFINITIVA`
- **WHEN** el evaluador intenta guardar un borrador o cambiar puntuaciones o comentarios sobre la misma asignación
- **THEN** el sistema responde `409 Conflict` con `codigo = EVALUACION_YA_ENVIADA` y no altera las puntuaciones, el puntaje ponderado ni la versión.

#### Scenario: Intento de reenviar una evaluación ya enviada

- **GIVEN** una evaluación en estado `ENVIADA_DEFINITIVA`
- **WHEN** el evaluador solicita nuevamente el envío definitivo
- **THEN** el sistema responde `409 Conflict` con `codigo = EVALUACION_YA_ENVIADA`.

#### Scenario: Intento de modificar una evaluación invalidada por conflicto

- **GIVEN** una evaluación en estado `INVALIDADA_POR_CONFLICTO`
- **WHEN** se intenta modificarla o enviarla
- **THEN** el sistema responde `409 Conflict` con `codigo = EVALUACION_INVALIDADA`.

#### Scenario: Invalidación de una evaluación enviada por conflicto del autor

- **GIVEN** una evaluación `ENVIADA_DEFINITIVA` con puntaje ponderado `80.00` de un evaluador que declara un `ConflictoInteres` sobre la postulación
- **WHEN** la declaración se confirma
- **THEN** la evaluación pasa a `INVALIDADA_POR_CONFLICTO` con `motivoInvalidacion` informado, conserva `80.00` y `fechaEnvio`, e incrementa `version`.

#### Scenario: Invalidación de un borrador por conflicto del autor

- **GIVEN** una evaluación `BORRADOR` de un evaluador que declara conflicto
- **WHEN** la declaración se confirma
- **THEN** la evaluación pasa a `INVALIDADA_POR_CONFLICTO` y no puede reabrirse.

#### Scenario: Una evaluación invalidada no puede invalidarse de nuevo

- **GIVEN** una evaluación `INVALIDADA_POR_CONFLICTO`
- **WHEN** se intenta invalidarla nuevamente
- **THEN** el dominio rechaza la operación con `409 Conflict` y `codigo = EVALUACION_INVALIDADA`.
