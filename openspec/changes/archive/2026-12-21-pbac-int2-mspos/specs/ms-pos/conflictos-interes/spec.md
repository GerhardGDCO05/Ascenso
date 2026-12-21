## MODIFIED Requirements

### Requirement: Rol declarante derivado y validado contra el JWT

El sistema `MS-POS` SHALL derivar `rolDeclarante` (`RolConflicto`) exclusivamente desde los permisos PBAC del claim `permissions` del JWT: `evaluaciones:calificar` habilita declarar como `EVALUADOR` y `comites:gestionar` habilita declarar como `COORDINADOR`. El campo opcional `rolDeclarante` del cuerpo SHALL ser obligatorio únicamente cuando el usuario posea ambos permisos y SHALL ser rechazado si el usuario no posee el permiso correspondiente al rol solicitado. Un valor del cuerpo SHALL NOT elevar privilegios ni sustituir los permisos del token.

#### Scenario: Usuario con un solo rol ignora la ambigüedad

- **GIVEN** un usuario cuyo claim `permissions` contiene únicamente `comites:gestionar` (sin `evaluaciones:calificar`)
- **WHEN** declara un conflicto sin `rolDeclarante`
- **THEN** el conflicto se registra con `rolDeclarante = COORDINADOR`.

#### Scenario: Rol solicitado que el usuario no posee

- **GIVEN** un usuario cuyo claim `permissions` contiene únicamente `evaluaciones:calificar` (sin `comites:gestionar`)
- **WHEN** envía `rolDeclarante = COORDINADOR`
- **THEN** el sistema responde `403 Forbidden` con `codigo = ROL_DECLARANTE_NO_AUTORIZADO` y no persiste nada.

#### Scenario: Usuario con ambos roles sin indicar el rol

- **GIVEN** un usuario cuyo claim `permissions` contiene tanto `evaluaciones:calificar` como `comites:gestionar`
- **WHEN** declara un conflicto sin `rolDeclarante`
- **THEN** el sistema responde `422 Unprocessable Entity` con `codigo = ROL_DECLARANTE_REQUERIDO` y no persiste nada.

#### Scenario: Usuario con ambos roles indica uno válido

- **GIVEN** un usuario con `evaluaciones:calificar` y `comites:gestionar` que envía `rolDeclarante = EVALUADOR`
- **WHEN** declara el conflicto
- **THEN** se aplica el flujo de evaluador y el conflicto queda con `rolDeclarante = EVALUADOR`.

---

### Requirement: Consulta de conflictos y alertas de reemplazo pendiente

El sistema `MS-POS` SHALL exponer `GET /api/v1/postulaciones/{postulacionId}/conflictos-interes` y `GET /api/v1/conflictos-interes?convocatoriaId=&estadoSeguimiento=&pagina=&tamano=` (paginado, `1 <= tamano <= 100`, orden `fechaDeclaracion ASC`). Todo usuario con el permiso `conflictos_interes:gestionar` SHALL ver todos los conflictos de la postulación y acceder al listado paginado; un usuario con únicamente `evaluaciones:calificar` (sin `conflictos_interes:gestionar`) SHALL ver únicamente sus propias declaraciones (`usuarioDeclaranteId == sub`) en la consulta por postulación y SHALL NOT acceder al listado paginado. Las respuestas SHALL NOT incluir `ipOrigen`.

#### Scenario: Coordinador consulta alertas de reemplazo pendiente

- **GIVEN** tres conflictos de una convocatoria, uno `REEMPLAZO_PENDIENTE`, y un usuario autenticado con `conflictos_interes:gestionar`
- **WHEN** filtra por `estadoSeguimiento = REEMPLAZO_PENDIENTE` en `GET /api/v1/conflictos-interes`
- **THEN** recibe solo ese conflicto con `total = 1`.

#### Scenario: Evaluador solo ve su propio conflicto

- **GIVEN** conflictos de los evaluadores A y B sobre la postulación P, y que A porta `evaluaciones:calificar` sin `conflictos_interes:gestionar`
- **WHEN** A consulta `GET /api/v1/postulaciones/{P}/conflictos-interes`
- **THEN** recibe únicamente el suyo.

#### Scenario: Evaluador no accede al listado paginado

- **GIVEN** un usuario autenticado con `evaluaciones:calificar` sin `conflictos_interes:gestionar`
- **WHEN** consulta `GET /api/v1/conflictos-interes`
- **THEN** responde `403 Forbidden` con `codigo = PERMISO_DENEGADO`.

#### Scenario: Tamaño de página inválido

- **GIVEN** un usuario autenticado con `conflictos_interes:gestionar`
- **WHEN** solicita `tamano = 101`
- **THEN** responde `400 Bad Request` con `codigo = VALIDACION_FALLIDA`.

---

### Requirement: Autorización por rol sobre los conflictos de interés

El sistema `MS-POS` SHALL aplicar autorización PBAC estricta mediante el claim `permissions` del JWT (usuario autenticado), respondiendo `401 Unauthorized` sin token y `403 Forbidden` con `ProblemDetails` (`codigo = PERMISO_DENEGADO`, recurso `"los conflictos de interés"`) cuando falte el permiso requerido:
- `POST /api/v1/postulaciones/{postulacionId}/conflictos-interes` (`RegistroConflictoInteres`) → `evaluaciones:calificar` OR `comites:gestionar` (sin aceptar `evaluaciones:registrar_propia`; preserva el `403` para `DIRECCION`, que solo porta `conflictos_interes:gestionar`).
- `GET /api/v1/postulaciones/{postulacionId}/conflictos-interes` (`ConsultaConflictosInteresPostulacion`) → `evaluaciones:calificar` OR `conflictos_interes:gestionar`.
- `GET /api/v1/conflictos-interes` (`ListadoAlertasConflictosInteres`) y `POST /api/v1/postulaciones/{postulacionId}/conflictos-interes/{conflictoId}/delegacion` (`GestionDelegacionConflictoInteres`) → `conflictos_interes:gestionar`.

#### Scenario: Sin autenticación

- **GIVEN** una solicitud sin token
- **WHEN** invoca cualquier endpoint de conflictos de interés
- **THEN** responde `401 Unauthorized`.

#### Scenario: Rol sin permiso para registrar

- **GIVEN** un usuario `DIRECCION` (o cualquier usuario) cuyo claim `permissions` incluye `conflictos_interes:gestionar` pero NO incluye `evaluaciones:calificar` ni `comites:gestionar`
- **WHEN** intenta registrar un conflicto
- **THEN** responde `403 Forbidden` con `codigo = PERMISO_DENEGADO`.

#### Scenario: Acceso con rol personalizado portando los permisos PBAC correspondientes (OCP)

- **GIVEN** un usuario con rol personalizado portando `evaluaciones:calificar` o `comites:gestionar` para declarar, o `conflictos_interes:gestionar` para consultar todos, listar alertas y delegar
- **WHEN** invoca el endpoint correspondiente
- **THEN** la autorización se concede y la operación se ejecuta sin requerir nombres de rol fijos.

#### Scenario: Roles legados sin claim permissions y permiso evaluaciones:registrar_propia denegados

- **GIVEN** un usuario autenticado con rol `COORDINADOR_PROGRAMA`, `MIEMBRO_COMITE` o `DIRECCION` sin el claim `permissions` requerido (o portando únicamente `evaluaciones:registrar_propia`)
- **WHEN** invoca cualquiera de los 4 endpoints de conflictos de interés
- **THEN** responde `403 Forbidden` con `codigo = PERMISO_DENEGADO`.
