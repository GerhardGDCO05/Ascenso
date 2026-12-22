## MODIFIED Requirements

### Requirement: Autorización por rol sobre la consolidación y alertas de discrepancia

El sistema `MS-POS` SHALL exigir autorización PBAC estricta mediante el claim `permissions` del JWT (usuario autenticado) en todos los endpoints públicos de `api/v1/resultados-consolidados` y `api/v1/rankings`:
- `evaluaciones:leer_resultados` (política `ConsultaConsolidacion`) para `GET /api/v1/resultados-consolidados/postulaciones/{postulacionId}`, `GET /api/v1/resultados-consolidados/convocatorias/{convocatoriaId}` y `GET /api/v1/rankings/convocatorias/{convocatoriaId}`.
- `evaluaciones:consolidar` (política `GestionConsolidacion`) para `POST /api/v1/resultados-consolidados/postulaciones/{postulacionId}`, `POST /api/v1/resultados-consolidados/postulaciones/{postulacionId}/discrepancia/revisar` y `POST /api/v1/rankings/convocatorias/{convocatoriaId}/confirmar`.
- `evaluaciones:consolidar` OR `evaluaciones:calificar` (política `ResolucionCasosLimiteRanking`) para `POST /api/v1/rankings/convocatorias/{convocatoriaId}/casos-limite/resolver`; cuando el usuario autenticado NO posea `evaluaciones:consolidar`, la capa de aplicación SHALL exigir además que el usuario corresponda a la jefatura activa del comité evaluador de la convocatoria (`ComiteEvaluador.jefaturaUsuarioId`), manteniendo siempre activo `IVerificadorConflictoInteresDecisor` (`RN-POS-06`).
Para el endpoint interno `GET /internal/v1/postulaciones/{postulacionId}/adjudicable` (`ConsultaAdjudicabilidadInterna`), SHALL preservar sin cambios la autorización existente (`COORDINADOR_PROGRAMA`, `DIRECCION` o token de servicio). Cualquier otro actor autenticado sin el permiso requerido (incluidos roles legados sin claim `permissions`) SHALL recibir `403 Forbidden` con `codigo = PERMISO_DENEGADO` en `ProblemDetails` referenciando `"los resultados consolidados y alertas de discrepancia"`; sin token SHALL responder `401 Unauthorized`.

#### Scenario: Dirección consulta en solo lectura, resuelve casos límite por delegación y es denegada en el resto de escrituras

- **GIVEN** un usuario autenticado (p. ej. `DIRECCION`, `AUDITOR_INTERNO` o rol personalizado) que porta únicamente `evaluaciones:leer_resultados` sin `evaluaciones:consolidar`
- **WHEN** consulta `GET /api/v1/resultados-consolidados/postulaciones/{postulacionId}`, `GET /api/v1/resultados-consolidados/convocatorias/{convocatoriaId}` o `GET /api/v1/rankings/convocatorias/{convocatoriaId}`
- **THEN** la autorización se concede y la consulta se ejecuta
- **AND** cuando intenta invocar escrituras sin `evaluaciones:consolidar` (`POST /api/v1/resultados-consolidados/postulaciones/{postulacionId}`, `POST .../discrepancia/revisar`, `POST .../confirmar` o `POST .../casos-limite/resolver`), responde `403 Forbidden` con `codigo = PERMISO_DENEGADO`
- **AND** cuando un usuario de `DIRECCION` (o cualquier rol personalizado) porta `evaluaciones:consolidar` (asignación oficial en `MS-PLT`/Keycloak), queda autorizado para resolver casos límite (sujeto a `IVerificadorConflictoInteresDecisor`) y para las escrituras gobernadas por `evaluaciones:consolidar`.

#### Scenario: Miembro de comité y administrador financiero denegados en todos los endpoints

- **GIVEN** un usuario autenticado con rol `MIEMBRO_COMITE` (con o sin `evaluaciones:calificar`) o `ADMIN_FINANCIERO` sin `evaluaciones:leer_resultados` ni `evaluaciones:consolidar`
- **WHEN** invoca cualquier endpoint de lectura o escritura de resultados consolidados, ranking (consulta o confirmación) o adjudicabilidad interna
- **THEN** el sistema responde `403 Forbidden` con `codigo = PERMISO_DENEGADO` en `ProblemDetails` y no ejecuta la operación.

#### Scenario: Autorización diferenciada para resolución de casos límite entre coordinador, dirección, jefatura activa y otros miembros del comité

- **GIVEN** una convocatoria cuyo comité activo define una `jefaturaUsuarioId` específica
- **WHEN** invoca `POST /api/v1/rankings/convocatorias/{convocatoriaId}/casos-limite/resolver`: un usuario con `evaluaciones:consolidar` (coordinador, Dirección o rol personalizado), la jefatura activa del comité portando `evaluaciones:calificar` (sin `evaluaciones:consolidar`), un evaluador distinto de la jefatura activa portando solo `evaluaciones:calificar`, o un usuario sin ninguno de ambos permisos
- **THEN** el sistema autoriza al usuario con `evaluaciones:consolidar` (sin consultar jefatura) y a la jefatura activa del comité con `evaluaciones:calificar` (manteniendo siempre activo el bloqueo `403 CONFLICTO_INTERES_DECISOR` si el decisor tiene conflicto sobre el grupo afectado)
- **AND** rechaza con `403 Forbidden` (`codigo = PERMISO_DENEGADO` en `ProblemDetails`) al evaluador distinto de la jefatura activa y a los usuarios sin permiso PBAC.

#### Scenario: Acceso con rol personalizado portando evaluaciones:leer_resultados o evaluaciones:consolidar (OCP)

- **GIVEN** un usuario autenticado con un rol personalizado nuevo cuyo claim `permissions` incluye `evaluaciones:leer_resultados` para lecturas o `evaluaciones:consolidar` para consolidar, revisar discrepancias, confirmar y resolver casos límite
- **WHEN** invoca los endpoints públicos correspondientes de `api/v1/resultados-consolidados` o `api/v1/rankings`
- **THEN** la autorización se concede y la operación se ejecuta sin cambios de código.

#### Scenario: Roles legados sin claim permissions y permiso evaluaciones:registrar_propia denegados

- **GIVEN** un usuario autenticado con rol `COORDINADOR_PROGRAMA`, `DIRECCION`, `MIEMBRO_COMITE` o `ADMIN_FINANCIERO` sin claim `permissions` (o portando únicamente `evaluaciones:registrar_propia`)
- **WHEN** invoca cualquier endpoint público de `api/v1/resultados-consolidados` o `api/v1/rankings`
- **THEN** el sistema responde `403 Forbidden` con `codigo = PERMISO_DENEGADO` en `ProblemDetails` y no ejecuta la operación.

#### Scenario: Solicitud sin autenticación

- **GIVEN** una solicitud sin token JWT válido
- **WHEN** invoca cualquier endpoint de `api/v1/resultados-consolidados`, `api/v1/rankings` (incluida la resolución de casos límite) o `internal/v1/postulaciones/{postulacionId}/adjudicable`
- **THEN** el sistema responde `401 Unauthorized`.

#### Scenario: Token de servicio interno autorizado en la consulta de adjudicabilidad

- **GIVEN** una solicitud con token JWT de servicio que incluye scope `postulaciones.internal.read` o permiso `postulaciones:leer`
- **WHEN** consulta `GET /internal/v1/postulaciones/{postulacionId}/adjudicable`
- **THEN** la autorización se concede y la consulta se ejecuta
- **AND** si ese mismo token intenta acceder a `api/v1/rankings` sin el permiso PBAC público requerido, recibe `403 Forbidden` con `codigo = PERMISO_DENEGADO`.

---

### Requirement: Resolución manual y auditada de empates en la línea de corte y casos límite presupuestarios (HU 10.1)

El sistema `MS-POS` SHALL permitir a un usuario autenticado con permiso `evaluaciones:consolidar` (coordinación, Dirección en delegación `RN-POS-06` o rol personalizado equivalente) o a la jefatura activa del comité portando `evaluaciones:calificar` resolver manualmente un empate en frontera (`EMPATE_POR_CUPO` o `EMPATE_POR_PRESUPUESTO`) o un `CASO_LIMITE_PRESUPUESTARIO` en estado `PROVISIONAL`, con evaluaciones consolidadas y periodo de revisión cerrado, exigiendo selección válida dentro del grupo que quepa en cupo y presupuesto efectivos y justificación de 10 a 1000 caracteres.

#### Scenario: Resolución exitosa de empate por cupo en la línea de corte por el coordinador

- **GIVEN** una convocatoria en estado `PROVISIONAL` con periodo de revisión cerrado, todas las evaluaciones completadas y consolidadas, `cuposDisponiblesEfectivos = 2`, presupuesto suficiente y tres postulaciones con puntajes `95.00`, `88.00` (A) y `88.00` (B)
- **WHEN** un usuario autenticado con permiso `evaluaciones:consolidar` invoca `POST /api/v1/rankings/convocatorias/{convocatoriaId}/casos-limite/resolver` seleccionando únicamente a la postulación B con una justificación válida de al menos 10 caracteres
- **THEN** el sistema responde `200 OK` con el ranking provisional actualizado mostrando `tieneEmpateEnLineaDeCorte = false`, `tieneCasoLimiteResuelto = true`, B en posición `2` clasificada como `DENTRO_DE_CUPO` y A en posición `3` clasificada como `LISTA_DE_ESPERA`
- **AND** persiste atómicamente sobre ambas postulaciones del grupo afectado `tipoCasoLimite = EMPATE_POR_CUPO`, `seleccionadoEnCasoLimite` (`true` para B, `false` para A), `justificacionDesempateCasoLimite` normalizada, `decididoPorUsuarioId` del token y `fechaDecisionCasoLimite` UTC del servidor.

#### Scenario: Resolución exitosa de empate o caso límite por la jefatura activa del comité evaluador

- **GIVEN** una convocatoria en estado `PROVISIONAL` con un empate en la línea de corte activo y un `ComiteEvaluador` activo cuya `jefaturaUsuarioId` corresponde al usuario autenticado con permiso `evaluaciones:calificar` (sin `evaluaciones:consolidar`)
- **WHEN** dicha jefatura invoca `POST /api/v1/rankings/convocatorias/{convocatoriaId}/casos-limite/resolver` con selección y justificación válidas
- **THEN** el sistema autoriza la operación, responde `200 OK` con el caso límite resuelto y registra `decididoPorUsuarioId = jefaturaUsuarioId`.

#### Scenario: Resolución exitosa de caso límite presupuestario sin empate

- **GIVEN** una convocatoria en estado `PROVISIONAL` con periodo de revisión cerrado, `cuposDisponiblesEfectivos = 5`, `presupuestoDisponibleEfectivo = 2500.00` y tres postulaciones con puntajes `94.00` (`$2,000.00`), `89.00` (`$2,000.00`, excede los `$500.00` restantes) y `80.00` (`$400.00`, cabe en los `$500.00` restantes)
- **WHEN** un usuario con `evaluaciones:consolidar` o la jefatura del comité con `evaluaciones:calificar` resuelve el caso límite seleccionando la postulación de `80.00` con justificación obligatoria
- **THEN** el sistema responde `200 OK`, registra `tipoCasoLimite = CASO_LIMITE_PRESUPUESTARIO` y `seleccionadoEnCasoLimite = true` sobre la postulación de `80.00`, manteniéndola clasificada como `DENTRO_DE_CUPO` mientras la postulación de `89.00` conserva su posición de mérito en `LISTA_DE_ESPERA`.

#### Scenario: Rechazo cuando no existe caso límite activo que resolver

- **GIVEN** una convocatoria en estado `PROVISIONAL` sin empate en la línea de corte ni candidatos elegibles en un caso límite presupuestario frente a la disponibilidad real de `MS-PRG`
- **WHEN** un usuario autorizado intenta invocar `POST /api/v1/rankings/convocatorias/{convocatoriaId}/casos-limite/resolver`
- **THEN** el sistema responde `422 Unprocessable Entity` con `codigo = CASO_LIMITE_NO_DETECTADO` y no persiste cambios.

#### Scenario: Rechazo por selección fuera del grupo afectado o que excede cupo o presupuesto efectivo

- **GIVEN** una convocatoria con un empate activo entre las postulaciones A y B para `1` cupo restante y `$1,000.00` de presupuesto restante
- **WHEN** el decisor intenta seleccionar una postulación ajena al grupo en conflicto o seleccionar simultáneamente a A y B excediendo el cupo o presupuesto disponible
- **THEN** el sistema responde `422 Unprocessable Entity` con `codigo = SELECCION_CASO_LIMITE_INVALIDA` o `codigo = SELECCION_CASO_LIMITE_EXCEDE_DISPONIBILIDAD`, respectivamente, y no persiste cambios.

#### Scenario: Rechazo por justificación ausente, fuera de longitud o precondiciones incumplidas

- **GIVEN** una solicitud de resolución con justificación vacía, solo espacios, menor de 10 caracteres o mayor de 1000 caracteres, o con ranking ya confirmado, evaluaciones pendientes/sin consolidar, periodo de revisión abierto/no iniciado/cancelado, convocatoria inexistente o `MS-PRG` indisponible
- **WHEN** se invoca el endpoint de resolución de caso límite
- **THEN** el sistema responde respectivamente `400 Bad Request` (`ValidationProblemDetails` en API) o `422 JUSTIFICACION_CASO_LIMITE_REQUERIDA`, `409 RANKING_YA_CONFIRMADO`, `409 EVALUACIONES_PENDIENTES`, `409` (`PERIODO_REVISION_ABIERTO` / `PERIODO_REVISION_NO_INICIADO` / `CONVOCATORIA_CANCELADA`), `404` (`CONVOCATORIA_NO_ENCONTRADA` / `PROGRAMA_NO_ENCONTRADO`) o `503 DEPENDENCIA_NO_DISPONIBLE`.

#### Scenario: Rechazo cuando el decisor tiene conflicto de interés declarado sobre el grupo afectado

- **GIVEN** una convocatoria con un caso límite activo donde el verificador de conflictos de interés reporta un conflicto del usuario decisor con al menos una postulación del grupo afectado (`RN-POS-06`)
- **WHEN** dicho usuario intenta resolver el caso límite
- **THEN** el sistema responde `403 Forbidden` con `codigo = CONFLICTO_INTERES_DECISOR` y no persiste cambios.
