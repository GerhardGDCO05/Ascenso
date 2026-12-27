## ADDED Requirements

### Requirement: Listado paginado de ofertas de beca

`MS-BEC` SHALL exponer `GET /api/v1/becas/ofertas` con paginación estricta (`pagina` >= 1, `tamanoPagina` entre 1 y 50) y filtros opcionales por `busqueda` (código de beca, documento del estudiante o nombre de programa), `programaBecaId`, `periodoAcademicoId` y `estado`. Cada elemento SHALL resolver la URL de lectura de su carta PDF y omitir datos personales innecesarios.

#### Scenario: Consulta paginada por Dirección con filtros

- **GIVEN** un usuario autenticado con rol `DIRECCION`
- **WHEN** consulta `GET /api/v1/becas/ofertas?estado=PENDIENTE_RESPUESTA&pagina=1&tamanoPagina=10`
- **THEN** el sistema responde `200` con `items`, `pagina`, `tamanoPagina` y `totalRegistros`
- **AND** los elementos devueltos corresponden únicamente a ofertas en estado `PENDIENTE_RESPUESTA` ordenadas por fecha de emisión descendente
- **AND** cada elemento incluye `codigoBeca`, `numeroDocumentoEstudiante`, `nombrePrograma`, `montoOfertaPorPeriodo`, `estado` y `urlCartaPdf` resuelta.

#### Scenario: Búsqueda textual por código, cédula o programa

- **GIVEN** existen ofertas asociadas a `BECA-2026-0001` y al documento `V-25251772`
- **WHEN** un usuario autorizado consulta `GET /api/v1/becas/ofertas?busqueda=25251772`
- **THEN** el sistema responde `200` devolviendo de forma insensible a mayúsculas únicamente las ofertas cuyo código de beca, número de documento o nombre de programa coinciden con el término.

#### Scenario: Parámetros de paginación o estado fuera de rango

- **GIVEN** un usuario autenticado autorizado
- **WHEN** consulta `GET /api/v1/becas/ofertas?pagina=0&tamanoPagina=51` o envía un `estado` inválido
- **THEN** el sistema responde `400` con detalle de validación en formato ProblemDetails.

### Requirement: Autorización fail-closed en listado de ofertas

`GET /api/v1/becas/ofertas` SHALL restringir los resultados según el rol del solicitante: `POSTULANTE`/`BECARIO` solo ve ofertas de su `postulante_id`, `COORDINADOR_PROGRAMA` solo de su `programa_ids` y `DIRECCION` accede a todas. La ausencia o invalidez del claim requerido SHALL fallar cerrado con `403`.

#### Scenario: Postulante consulta sus propias ofertas

- **GIVEN** un usuario con rol `POSTULANTE` y claim `postulante_id` válido
- **WHEN** consulta `GET /api/v1/becas/ofertas`
- **THEN** el sistema responde `200` únicamente con las ofertas cuya beca pertenece a ese `postulante_id`
- **AND** si no posee el claim `postulante_id` o no es un GUID válido, responde `403`.

#### Scenario: Coordinador sin alcance o solicitando programa ajeno

- **GIVEN** un usuario con rol `COORDINADOR_PROGRAMA` sin rol `DIRECCION`
- **WHEN** consulta `GET /api/v1/becas/ofertas` con claim `programa_ids` vacío o con `programaBecaId` fuera de su alcance
- **THEN** el sistema responde `403` sin exponer ofertas de otros programas.

#### Scenario: Usuario sin rol permitido

- **GIVEN** un usuario autenticado sin rol `POSTULANTE`, `BECARIO`, `COORDINADOR_PROGRAMA` ni `DIRECCION`
- **WHEN** consulta `GET /api/v1/becas/ofertas`
- **THEN** el sistema responde `403`.

### Requirement: Listado paginado de cartera de becas

`MS-BEC` SHALL exponer `GET /api/v1/becas` con paginación estricta (`pagina` >= 1, `tamanoPagina` entre 1 y 50) y filtros opcionales por `busqueda` (código de beca, documento del estudiante o nombre de programa), `programaBecaId`, `periodoAcademicoId`, `estado` y `estadoCompromiso`. Cada resumen SHALL proyectar cobertura, montos, progreso de periodos y estado del compromiso firmado.

#### Scenario: Consulta de cartera filtrada por estado y compromiso

- **GIVEN** un usuario con rol `DIRECCION` o `COORDINADOR_PROGRAMA` con alcance
- **WHEN** consulta `GET /api/v1/becas?estado=ACTIVA&estadoCompromiso=EN_REVISION&pagina=1&tamanoPagina=10`
- **THEN** el sistema responde `200` con `items`, `pagina`, `tamanoPagina` y `totalRegistros`
- **AND** cada elemento incluye `becaId`, `codigoBeca`, `numeroDocumentoEstudiante`, `nombrePrograma`, `coberturaModalidad`, `porcentajeCobertura`, `montoComprometidoPeriodoActual`, `montoDesembolsadoPeriodoActual`, `periodosCursados`, `duracionTotalPeriodos`, `estado`, `requiereCompromisoFirmado`, `compromisoFirmadoAprobado`, `compromisoId` y `estadoCompromiso`.

#### Scenario: Becario consulta únicamente sus propias becas

- **GIVEN** un usuario con rol `BECARIO` o `POSTULANTE` y claim `postulante_id` válido
- **WHEN** consulta `GET /api/v1/becas`
- **THEN** el sistema responde `200` únicamente con las becas asociadas a su `postulante_id`
- **AND** si no posee `postulante_id` válido, responde `403`.

#### Scenario: Coordinador sin alcance o solicitando programa ajeno en becas

- **GIVEN** un usuario con rol `COORDINADOR_PROGRAMA` sin rol `DIRECCION`
- **WHEN** consulta `GET /api/v1/becas` sin `programa_ids` válidos o filtrando por un `programaBecaId` fuera de su alcance
- **THEN** el sistema responde `403` sin revelar registros ajenos.
