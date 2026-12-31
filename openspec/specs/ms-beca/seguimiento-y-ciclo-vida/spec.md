# ms-beca/seguimiento-y-ciclo-vida Specification

## Purpose

Exponer en `MS-BEC` listados transversales paginados y fail-closed para solicitudes de renovación, pausas/aplazamientos y reportes académicos, habilitando la operación completa de RF-24 a RF-27 sin requerir identificadores UUID manuales.

## Requirements

### Requirement: Listado paginado de renovaciones

`MS-BEC` SHALL exponer `GET /api/v1/becas/renovaciones` con paginación estricta (`pagina >= 1`, `tamanoPagina` entre 1 y 50) y filtros opcionales por `busqueda`, `estado`, `programaBecaId`, `periodoAcademicoId` y `becaId`. El acceso SHALL ser fail-closed según el rol y los claims de la sesión.

#### Scenario: Consulta por rol autorizado

- **GIVEN** un usuario autenticado con rol `DIRECCION`, `COORDINADOR_PROGRAMA` con `programa_ids` o `BECARIO` con `postulante_id`
- **WHEN** consulta `GET /api/v1/becas/renovaciones?pagina=1&tamanoPagina=10`
- **THEN** el sistema responde `200` con `items`, `pagina`, `tamanoPagina` y `totalRegistros` filtrados al alcance del usuario
- **AND** cada elemento incluye `id`, `becaId`, `codigoBeca`, `programaBecaId`, `periodoOrigenId`, `periodoSolicitadoId`, `fechaLimiteVentanaRenovacion`, `estado`, `montoSolicitado`, `montoReservadoRenovacion`, `reservaPresupuestoId`, `motivoDecision` y `fechaDecision`.

#### Scenario: Ausencia de claim o programa ajeno

- **GIVEN** un coordinador sin `programa_ids` o solicitando un programa ajeno, o un becario sin `postulante_id` válido
- **WHEN** consulta `GET /api/v1/becas/renovaciones`
- **THEN** el sistema responde `403`.

### Requirement: Listado paginado de pausas y aplazamientos

`MS-BEC` SHALL exponer `GET /api/v1/pausas` con paginación estricta (`pagina >= 1`, `tamanoPagina` entre 1 y 50) y filtros opcionales por `busqueda`, `estado`, `tipoPausa`, `programaBecaId` y `becaId`. Cada elemento SHALL resolver `urlSoportePdf` tras autorizar la consulta.

#### Scenario: Consulta de pausas con soporte PDF resuelto

- **GIVEN** un usuario con rol `DIRECCION`, `COORDINADOR_PROGRAMA` con alcance o `BECARIO` con `postulante_id`
- **WHEN** consulta `GET /api/v1/pausas?estado=SOLICITADA&pagina=1&tamanoPagina=10`
- **THEN** el sistema responde `200` con `items`, `pagina`, `tamanoPagina` y `totalRegistros`
- **AND** cada elemento incluye `pausaId`, `numeroSolicitud`, `becaId`, `codigoBeca`, `programaBecaId`, `tipoPausa`, `motivo`, `fechaInicio`, `fechaFinEstimada`, `duracionPeriodosSolicitada`, `estado`, `urlSoportePdf`, `suspensionDesembolsoId`, `fechaRevisionObligatoria` y `fechaSolicitud`.

#### Scenario: Acceso denegado por falta de alcance

- **GIVEN** un usuario sin rol permitido o sin el claim requerido para su rol
- **WHEN** consulta `GET /api/v1/pausas`
- **THEN** el sistema responde `403`.

### Requirement: Listado paginado de reportes académicos

`MS-BEC` SHALL exponer `GET /api/v1/becas/reportes-academicos` con paginación estricta (`pagina >= 1`, `tamanoPagina` entre 1 y 50) y filtros opcionales por `busqueda`, `programaBecaId`, `periodoAcademicoId`, `estado` y `becaId`. Cada elemento SHALL resolver `urlComprobanteNotasFirebase` e incluir su evaluación de permanencia cuando exista.

#### Scenario: Consulta por coordinación, dirección o becario

- **GIVEN** un usuario con rol `DIRECCION`, `COORDINADOR_PROGRAMA` con alcance o `BECARIO` con `postulante_id`
- **WHEN** consulta `GET /api/v1/becas/reportes-academicos?pagina=1&tamanoPagina=10`
- **THEN** el sistema responde `200` con `items`, `pagina`, `tamanoPagina` y `totalRegistros` restringidos a su alcance
- **AND** cada elemento incluye `codigoBeca`, `programaBecaId`, `urlComprobanteNotasFirebase` resuelta y `evaluacion` si fue evaluado.

#### Scenario: Consulta por enlace universitario restringida a su alcance

- **GIVEN** un usuario con rol `ENLACE_UNIVERSIDAD` sin roles administrativos globales
- **WHEN** consulta `GET /api/v1/becas/reportes-academicos`
- **THEN** el sistema responde `200` solo con reportes autorizados para su universidad o `403` si no posee alcance verificable.
