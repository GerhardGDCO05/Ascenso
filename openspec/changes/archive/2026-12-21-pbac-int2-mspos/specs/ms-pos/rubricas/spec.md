## MODIFIED Requirements

### Requirement: Autorización por rol sobre las rúbricas

El sistema `MS-POS` SHALL exigir autorización PBAC estricta basada exclusivamente en el claim `permissions` del JWT (y usuario autenticado): `rubricas:gestionar` (política `CoordinadorPrograma`) para crear, clonar, agregar, editar o eliminar criterios y publicar rúbricas, y `rubricas:gestionar` OR `evaluaciones:calificar` (política `LecturaRubrica`) para consultar una rúbrica por identificador (`GET /api/v1/rubricas/{id}`). Un usuario autenticado sin el permiso requerido (incluso si porta roles legados como `COORDINADOR_PROGRAMA`, `MIEMBRO_COMITE` o `ADMIN_FINANCIERO` sin el permiso correspondiente) SHALL recibir `403 Forbidden` con `ProblemDetails` y `codigo = PERMISO_DENEGADO` referenciando `"las rúbricas de evaluación"`, sin alterar los demás módulos. Una solicitud sin autenticar SHALL recibir `401 Unauthorized` (prioridad `401` sobre `403`).

#### Scenario: Acceso del coordinador

- **GIVEN** un usuario autenticado con permiso `rubricas:gestionar` en el claim `permissions` (como `COORDINADOR_PROGRAMA` o `DIRECCION`)
- **WHEN** invoca cualquier operación de rúbricas, incluida la clonación
- **THEN** el sistema procesa la solicitud según las reglas de negocio.

#### Scenario: Acceso del administrador financiero

- **GIVEN** un usuario autenticado con rol `ADMIN_FINANCIERO` sin los permisos `rubricas:gestionar` ni `evaluaciones:calificar`
- **WHEN** intenta crear, clonar, editar, publicar o consultar una rúbrica
- **THEN** el sistema responde `403 Forbidden` con `codigo = PERMISO_DENEGADO` y no ejecuta la operación.

#### Scenario: Acceso de un miembro de comité

- **GIVEN** un usuario autenticado con permiso `evaluaciones:calificar` y sin `rubricas:gestionar`
- **WHEN** consulta una rúbrica por identificador (`GET /api/v1/rubricas/{id}`)
- **THEN** el sistema responde `200 OK` con la rúbrica en solo lectura
- **AND** si intenta crear una rúbrica, clonar una rúbrica, agregar, editar o eliminar criterios o publicar, responde `403 Forbidden` con `codigo = PERMISO_DENEGADO` y no ejecuta la operación.

#### Scenario: Acceso con rol personalizado portando rubricas:gestionar (OCP)

- **GIVEN** un usuario autenticado con un rol personalizado nuevo cuyo claim `permissions` incluye `rubricas:gestionar`
- **WHEN** invoca cualquier operación de escritura, clonación o lectura de `api/v1/rubricas`
- **THEN** el sistema concede la autorización sin cambios de código.

#### Scenario: Rol legado sin permiso PBAC y permiso evaluaciones:registrar_propia denegados

- **GIVEN** un usuario autenticado con rol `COORDINADOR_PROGRAMA` o `MIEMBRO_COMITE` sin claim `permissions`, o cuyo claim `permissions` contiene únicamente `evaluaciones:registrar_propia`
- **WHEN** intenta consultar o modificar cualquier operación de `api/v1/rubricas`
- **THEN** el sistema responde `403 Forbidden` con `codigo = PERMISO_DENEGADO` y no ejecuta la operación.

#### Scenario: Usuario sin autenticar

- **GIVEN** una solicitud sin token válido
- **WHEN** invoca cualquier operación de rúbricas, incluida la clonación
- **THEN** el sistema responde `401 Unauthorized`.
