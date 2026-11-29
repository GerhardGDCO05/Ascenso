## ADDED Requirements

### Requirement: Bloqueo del decisor con conflicto de interés real en casos límite y excepción de evaluador único

El sistema `MS-POS` SHALL consultar el puerto `IVerificadorConflictoInteresDecisor`, implementado por un adaptador real sobre `ConflictoInteres` que reemplaza al adaptador *no-op*, antes de ejecutar `ResolverCasoLimiteRanking` (RF-10) y `AutorizarExcepcionEvaluadorUnico`. El adaptador SHALL reportar conflicto cuando el usuario decisor tenga un `ConflictoInteres` declarado sobre al menos una de las postulaciones consultadas de la convocatoria indicada. En la excepción de evaluador único el alcance SHALL ser exactamente la `postulacionId` de la excepción y su `convocatoriaId` SHALL derivarse de las asignaciones vigentes de esa postulación. Ante conflicto, ambas operaciones SHALL responder `403 Forbidden` con `codigo = CONFLICTO_INTERES_DECISOR` sin persistir cambios. El mismo puerto SHALL ser el mecanismo de bloqueo reutilizable por RF-04 `AnularElegibilidad` cuando exista.

#### Scenario: El adaptador real reemplaza al no-op en RF-10

- **GIVEN** un caso límite activo y un coordinador con `ConflictoInteres` sobre una postulación del grupo en la misma convocatoria
- **WHEN** intenta resolver el caso límite
- **THEN** responde `403 Forbidden` con `codigo = CONFLICTO_INTERES_DECISOR` y no persiste decisiones.

#### Scenario: Conflicto del decisor sobre una postulación ajena al grupo

- **GIVEN** un coordinador con conflicto sobre una postulación que no pertenece al grupo del caso límite
- **WHEN** resuelve el caso límite
- **THEN** la resolución procede normalmente.

#### Scenario: Conflicto declarado en otra convocatoria

- **GIVEN** un usuario con conflicto sobre una postulación de la convocatoria X
- **WHEN** consulta por postulaciones de la convocatoria Y
- **THEN** el adaptador reporta que no hay conflicto.

#### Scenario: Excepción de evaluador único bloqueada por conflicto

- **GIVEN** un coordinador con conflicto declarado sobre P, que tiene una única asignación vigente
- **WHEN** intenta autorizar `excepcion-evaluador-unico` sobre P
- **THEN** responde `403 Forbidden` con `codigo = CONFLICTO_INTERES_DECISOR`, no crea la `ExcepcionEvaluadorUnico` y no dispara consolidación.

#### Scenario: Excepción de evaluador único sobre otra postulación

- **GIVEN** un coordinador con conflicto sobre P y ninguno sobre Q
- **WHEN** autoriza la excepción sobre Q
- **THEN** la excepción se crea normalmente.

#### Scenario: Excepción sin asignaciones vigentes conserva el rechazo de dominio existente

- **GIVEN** una postulación sin asignaciones vigentes
- **WHEN** un coordinador intenta autorizar la excepción
- **THEN** se mantiene el rechazo de dominio vigente (`EXCEPCION_EVALUADOR_UNICO_NO_APLICABLE`) sin consultar al verificador.

### Requirement: Evaluaciones invalidadas por conflicto excluidas de la consolidación

El sistema `MS-POS` SHALL excluir de la consolidación y del recálculo toda `Evaluacion` en `INVALIDADA_POR_CONFLICTO`, incluso si antes fue `ENVIADA_DEFINITIVA`, y SHALL no contar su asignación como vigente para el mínimo de evaluadores de `RN-POS-04`.

#### Scenario: Recálculo tras invalidación de una evaluación enviada

- **GIVEN** una postulación con consolidación `PROVISIONAL` (sin decisión de caso límite) de tres evaluaciones definitivas y una de ellas invalidada por conflicto sin asignación pendiente
- **WHEN** se elimina el provisional previo en la transacción del conflicto y se solicita la consolidación automática tras el commit
- **THEN** el nuevo puntaje consolidado se calcula únicamente con las dos evaluaciones `ENVIADA_DEFINITIVA` restantes.

#### Scenario: Invalidación deja menos de dos evaluaciones definitivas sin resultado provisional obsoleto

- **GIVEN** una postulación con consolidación `PROVISIONAL` de dos evaluaciones definitivas y una de ellas invalidada por conflicto
- **WHEN** se confirma el conflicto y se solicita la consolidación automática tras el commit
- **THEN** el resultado provisional previo fue eliminado en la transacción del conflicto, el consolidador no crea uno nuevo y la postulación queda sin resultado consolidado (bloqueando `ConfirmarRanking`).

#### Scenario: Ranking confirmado o con decisión de caso límite no se recalcula por conflicto posterior

- **GIVEN** una postulación con ranking `CONFIRMADO` o con decisión formal de caso límite (RF-10)
- **WHEN** un evaluador intenta declarar conflicto
- **THEN** la declaración se rechaza con `409 CONSOLIDACION_CERRADA` y el resultado consolidado permanece intacto.
