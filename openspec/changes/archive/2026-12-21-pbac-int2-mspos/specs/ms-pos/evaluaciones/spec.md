## MODIFIED Requirements

### Requirement: Autorización por rol sobre las evaluaciones

El sistema `MS-POS` SHALL exigir autorización PBAC estricta basada exclusivamente en el claim `permissions` del JWT (usuario autenticado): el permiso `evaluaciones:calificar` (política `GestionMisEvaluaciones`, sin aceptar `evaluaciones:registrar_propia`) para los 5 endpoints del evaluador (`PUT /api/v1/evaluaciones/asignaciones/{id}/borrador`, `POST /api/v1/evaluaciones/asignaciones/{id}/enviar`, `GET /api/v1/evaluaciones/asignaciones/{id}`, `GET /api/v1/evaluaciones/mis-evaluaciones` y `GET /api/v1/evaluaciones/postulaciones/{postulacionId}/coevaluadores`), y el permiso `comites:gestionar` (política `SupervisionEvaluaciones`) para la consulta de supervisión por postulación (`GET /api/v1/evaluaciones/postulaciones/{postulacionId}`). Todo usuario autenticado sin el permiso requerido (incluidos roles legados sin claim `permissions` o `ADMIN_FINANCIERO`) SHALL recibir `403 Forbidden` con `codigo = PERMISO_DENEGADO` en `ProblemDetails` referenciando `"las evaluaciones de postulaciones"`; sin token SHALL responder `401 Unauthorized`.

#### Scenario: Administrador financiero denegado en todos los endpoints

- **GIVEN** un usuario autenticado con rol `ADMIN_FINANCIERO` sin los permisos `evaluaciones:calificar` ni `comites:gestionar`
- **WHEN** invoca cualquier operación de escritura o lectura de evaluaciones, incluida la consulta de coevaluadores
- **THEN** el sistema responde `403 Forbidden` con `codigo = PERMISO_DENEGADO` y no ejecuta la operación.

#### Scenario: Coordinador intenta puntuar o acceder a rutas exclusivas de evaluador

- **GIVEN** un usuario autenticado con permiso `comites:gestionar` (sin `evaluaciones:calificar`)
- **WHEN** intenta guardar borrador, enviar evaluación, consultar evaluaciones propias de evaluador o consultar la ruta de coevaluadores
- **THEN** el sistema responde `403 Forbidden` con `codigo = PERMISO_DENEGADO`.

#### Scenario: Miembro de comité intenta acceder a la consulta de supervisión por postulación

- **GIVEN** un usuario autenticado con permiso `evaluaciones:calificar` (sin `comites:gestionar`)
- **WHEN** intenta consultar las evaluaciones consolidadas de supervisión de una postulación (`GET /api/v1/evaluaciones/postulaciones/{postulacionId}`)
- **THEN** el sistema responde `403 Forbidden` con `codigo = PERMISO_DENEGADO`.

#### Scenario: Acceso con rol personalizado portando evaluaciones:calificar o comites:gestionar (OCP)

- **GIVEN** un usuario autenticado con un rol personalizado portando `evaluaciones:calificar` en los 5 endpoints de evaluador, o portando `comites:gestionar` en la consulta de supervisión por postulación
- **WHEN** invoca el endpoint correspondiente de `api/v1/evaluaciones`
- **THEN** la autorización se concede y la operación se ejecuta conforme a las reglas de evaluación ciega y ventana de revisión.

#### Scenario: Rechazo de evaluaciones:registrar_propia y roles legados sin permiso PBAC

- **GIVEN** un usuario autenticado con rol `MIEMBRO_COMITE` o `COORDINADOR_PROGRAMA` sin el permiso PBAC requerido, o un usuario cuyo claim `permissions` contiene únicamente `evaluaciones:registrar_propia` sin `evaluaciones:calificar`
- **WHEN** invoca cualquier operación de escritura o lectura de evaluaciones, incluida la consulta de coevaluadores o supervisión
- **THEN** el sistema responde `403 Forbidden` con `codigo = PERMISO_DENEGADO` y no ejecuta la operación.

#### Scenario: Solicitud sin autenticación

- **GIVEN** una solicitud sin token válido
- **WHEN** invoca cualquier endpoint de evaluaciones, incluida la consulta de coevaluadores
- **THEN** el sistema responde `401 Unauthorized`.
