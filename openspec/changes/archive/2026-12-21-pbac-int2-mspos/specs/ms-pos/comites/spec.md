## MODIFIED Requirements

### Requirement: Autorización por rol sobre los comités evaluadores

El sistema `MS-POS` SHALL exigir autorización PBAC estricta con el permiso `comites:gestionar` en el claim `permissions` (política `GestionComitesEvaluadores`, usuario autenticado) para crear, consultar y modificar comités evaluadores en `api/v1/comites-evaluadores`. Todo usuario autenticado sin `comites:gestionar` —incluidos roles legados como `COORDINADOR_PROGRAMA`, `DIRECCION`, `ADMIN_FINANCIERO` o `MIEMBRO_COMITE` que no porten dicho permiso— SHALL recibir `403 Forbidden` con `codigo = PERMISO_DENEGADO` en formato `ProblemDetails` referenciando `"los comités evaluadores"` y la operación no se ejecuta. Una solicitud sin autenticar SHALL recibir `401 Unauthorized`. Los endpoints de `Postulantes` y `Rubricas` SHALL mantener su comportamiento.

#### Scenario: Coordinador autorizado

- **GIVEN** un usuario autenticado cuyo claim `permissions` incluye `comites:gestionar`
- **WHEN** invoca cualquier endpoint de comités
- **THEN** la autorización se concede.

#### Scenario: Rol financiero denegado

- **GIVEN** un usuario autenticado con rol `ADMIN_FINANCIERO` sin el permiso `comites:gestionar`
- **WHEN** intenta crear, consultar, agregar o desvincular miembros
- **THEN** responde `403 Forbidden` con `codigo = PERMISO_DENEGADO` y no ejecuta la operación.

#### Scenario: Miembro del comité denegado

- **GIVEN** un usuario autenticado con rol `MIEMBRO_COMITE` (con o sin `evaluaciones:calificar`) sin el permiso `comites:gestionar`
- **WHEN** intenta consultar o modificar un comité
- **THEN** responde `403 Forbidden` con `codigo = PERMISO_DENEGADO`.

#### Scenario: Acceso con rol personalizado portando comites:gestionar (OCP)

- **GIVEN** un usuario autenticado con un rol personalizado nuevo cuyo claim `permissions` incluye `comites:gestionar`
- **WHEN** invoca cualquier endpoint de `api/v1/comites-evaluadores`
- **THEN** la autorización se concede y la operación se ejecuta.

#### Scenario: Rol legado sin claim permissions denegado

- **GIVEN** un usuario autenticado con rol `COORDINADOR_PROGRAMA` o `DIRECCION` sin el permiso `comites:gestionar` en `permissions`
- **WHEN** intenta crear, consultar, agregar o desvincular miembros de un comité
- **THEN** responde `403 Forbidden` con `codigo = PERMISO_DENEGADO` y no ejecuta la operación.

#### Scenario: Sin autenticación

- **GIVEN** una solicitud sin token válido
- **WHEN** invoca un endpoint de comités
- **THEN** responde `401 Unauthorized`.

---

### Requirement: Autorización de la asignación de evaluación

El sistema `MS-POS` SHALL exigir autorización PBAC estricta mediante el claim `permissions` (usuario autenticado): `comites:gestionar` (política `GestionAsignacionesEvaluacion`) para `POST /api/v1/asignaciones-evaluacion`, `GET /api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}` y `GET /api/v1/asignaciones-evaluacion/comites/{comiteId}/carga`, y `evaluaciones:calificar` (política `ConsultaMisAsignaciones`, sin aceptar `evaluaciones:registrar_propia`) para `GET /api/v1/asignaciones-evaluacion/mis-asignaciones`. Cualquier usuario autenticado sin el permiso requerido (incluidos roles legados sin claim `permissions` o `ADMIN_FINANCIERO`) SHALL recibir `403 Forbidden` con `codigo = PERMISO_DENEGADO` en `ProblemDetails` referenciando `"las asignaciones de evaluación"`; sin token SHALL responder `401 Unauthorized`.

#### Scenario: Rol no permitido

- **GIVEN** un usuario autenticado sin el permiso PBAC requerido: rol legado (`COORDINADOR_PROGRAMA`, `MIEMBRO_COMITE`, `ADMIN_FINANCIERO`) sin claim `permissions`, usuario con `evaluaciones:calificar` en endpoints de `comites:gestionar`, usuario con `comites:gestionar` en `mis-asignaciones`, o usuario con únicamente `evaluaciones:registrar_propia`
- **WHEN** invoca el endpoint
- **THEN** responde `403 Forbidden` con `codigo = PERMISO_DENEGADO`.

#### Scenario: Acceso concedido con rol personalizado portando el permiso PBAC (OCP)

- **GIVEN** un usuario con rol personalizado y permiso `comites:gestionar` para gestión/consultas de asignaciones, o con rol personalizado y permiso `evaluaciones:calificar` para `mis-asignaciones`
- **WHEN** invoca el endpoint correspondiente de `api/v1/asignaciones-evaluacion`
- **THEN** la autorización se concede y la operación se ejecuta.

#### Scenario: Sin autenticación

- **GIVEN** una solicitud sin token válido
- **WHEN** invoca cualquier endpoint de asignaciones
- **THEN** responde `401 Unauthorized`.

---

### Requirement: Consulta de la excepción de evaluador único

El sistema `MS-POS` SHALL permitir a todo usuario autenticado con permiso `comites:gestionar` OR `asignaciones:autorizar_excepcion` consultar la excepción de evaluador único de una postulación (`GET /api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico`), incluyendo quién la autorizó, cuándo (UTC) y su justificación.

#### Scenario: Postulación con excepción

- **GIVEN** una postulación con excepción autorizada y un usuario autenticado con permiso `comites:gestionar` o con permiso `asignaciones:autorizar_excepcion` (incluido un usuario que siga la cabecera `Location` tras su propio `201 Created`)
- **WHEN** consulta `GET /api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico`
- **THEN** responde `200 OK` con `id`, `postulacionId`, `justificacion`, `usuarioAutorizadorId` y `fechaAutorizacion`.

#### Scenario: Postulación sin excepción

- **GIVEN** una postulación sin excepción y un usuario con `comites:gestionar` o `asignaciones:autorizar_excepcion`
- **WHEN** la consulta
- **THEN** responde `404 Not Found` con `codigo = EXCEPCION_NO_ENCONTRADA`.

---

### Requirement: Autorización por rol de la excepción de evaluador único

El endpoint de autorización de la excepción (`POST /api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico`, política `AutorizacionExcepcionEvaluadorUnico`) SHALL exigir autorización PBAC estricta con el permiso `asignaciones:autorizar_excepcion` (manteniendo activo `IVerificadorConflictoInteresDecisor` conforme a `RN-POS-06`). El endpoint de consulta (`GET /api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico`, política `ConsultaExcepcionEvaluadorUnico`) SHALL exigir `comites:gestionar` OR `asignaciones:autorizar_excepcion`, evitando `403 Forbidden` cuando un autorizador sin `comites:gestionar` (como `DIRECCION`) sigue el `Location` de su propio `201 Created`. Cualquier usuario autenticado sin el permiso requerido SHALL recibir `403 Forbidden` con `ProblemDetails` y `codigo = PERMISO_DENEGADO` referenciando `"las asignaciones de evaluación"`; sin token SHALL responder `401 Unauthorized`.

#### Scenario: Delegación a Dirección para autorizar la excepción

- **GIVEN** un usuario autenticado con rol `DIRECCION` (o rol personalizado) que porta `asignaciones:autorizar_excepcion` (sin `comites:gestionar`) y sin conflicto de interés sobre la postulación
- **WHEN** invoca `POST /api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico` con justificación válida y luego sigue la cabecera `Location` con `GET`
- **THEN** la autorización se concede y responde `201 Created` seguido de `200 OK` en la consulta; si tiene conflicto de interés declarado sobre la postulación, el `POST` responde `403 Forbidden` con `codigo = CONFLICTO_INTERES_DECISOR`.

#### Scenario: Roles no permitidos

- **GIVEN** un usuario autenticado solo con rol legado (`COORDINADOR_PROGRAMA`, `DIRECCION`, `MIEMBRO_COMITE` o `ADMIN_FINANCIERO`) sin claim `permissions`, o con `comites:gestionar` sin `asignaciones:autorizar_excepcion` intentando `POST`, o solo con `evaluaciones:calificar` intentando `POST` o `GET`
- **WHEN** intenta autorizar o consultar la excepción
- **THEN** responde `403 Forbidden` con `codigo = PERMISO_DENEGADO`.

#### Scenario: Acceso con rol personalizado portando asignaciones:autorizar_excepcion o comites:gestionar (OCP)

- **GIVEN** un usuario con rol personalizado portando `asignaciones:autorizar_excepcion` (para `POST` y `GET`) o portando `comites:gestionar` (para `GET`)
- **WHEN** invoca el endpoint correspondiente
- **THEN** la autorización se concede sin cambios de código.

#### Scenario: Sin autenticación

- **GIVEN** una solicitud sin token
- **WHEN** invoca cualquiera de los dos endpoints
- **THEN** responde `401 Unauthorized`.
