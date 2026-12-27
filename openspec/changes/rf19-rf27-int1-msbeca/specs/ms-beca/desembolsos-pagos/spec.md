## ADDED Requirements

### Requirement: Listado paginado de desembolsos

`MS-BEC` SHALL exponer `GET /api/v1/becas/desembolsos` con paginación estricta (`pagina >= 1`, `tamanoPagina` entre 1 y 50) y filtros opcionales por `busqueda`, `estado`, `programaBecaId`, `periodoAcademicoId` y `becaId`. Cada fila SHALL proyectar los metadatos necesarios para operar la cuota e incluir `incidenciaAbiertaId` cuando exista una incidencia abierta.

#### Scenario: Consulta paginada por Administración Financiera o Dirección

- **GIVEN** un usuario autenticado con rol `DIRECCION` o `ADMIN_FINANCIERO`
- **WHEN** consulta `GET /api/v1/becas/desembolsos?estado=PROGRAMADO&pagina=1&tamanoPagina=10`
- **THEN** el sistema responde `200` con `items`, `pagina`, `tamanoPagina` y `totalRegistros`
- **AND** cada elemento incluye `id`, `becaId`, `codigoBeca`, `programaBecaId`, `periodoAcademicoId`, `calendarioId`, `numeroCuota`, `destinatario`, `montoProgramado`, `montoEjecutado`, `fechaProgramada`, `estado`, `esVigente` e `incidenciaAbiertaId`.

#### Scenario: Coordinador restringido a su alcance o fallo cerrado

- **GIVEN** un usuario con rol `COORDINADOR_PROGRAMA` sin `DIRECCION` ni `ADMIN_FINANCIERO`
- **WHEN** consulta `GET /api/v1/becas/desembolsos` sin `programa_ids` válidos o filtrando por un `programaBecaId` fuera de su alcance
- **THEN** el sistema responde `403` sin revelar cuotas de otros programas.

#### Scenario: Parámetros de paginación o estado fuera de rango

- **GIVEN** un usuario autorizado
- **WHEN** consulta `GET /api/v1/becas/desembolsos?pagina=0&tamanoPagina=51` o envía un `estado` inválido
- **THEN** el sistema responde `400` con detalle de validación en formato ProblemDetails.

### Requirement: Consulta segura de datos de pago de una beca

`MS-BEC` SHALL exponer `GET /api/v1/becas/{becaId}/datos-pago` para devolver los metadatos de las cuentas de pago registradas para una beca sin exponer nunca el número de cuenta completo en claro ni el ciphertext AES-GCM. La consulta SHALL exigir alcance válido sobre el programa de la beca.

#### Scenario: Consulta de cuenta activa y reemplazada

- **GIVEN** un usuario con rol `ADMIN_FINANCIERO`, `COORDINADOR_PROGRAMA` con alcance o `DIRECCION`
- **WHEN** consulta `GET /api/v1/becas/{becaId}/datos-pago`
- **THEN** el sistema responde `200` con la lista ordenada por estado activo y fecha descendente
- **AND** cada elemento incluye `datosPagoBecarioId`, `nombreBanco`, `codigoBanco`, `tipoCuenta`, `ultimosCuatroDigitos` (opcional/enmascarado), `documentoTitular`, `estado` y `fechaRegistro`
- **AND** la respuesta omite `numeroCuentaCifradoAesGcm` y cualquier número de cuenta completo.

#### Scenario: Acceso denegado fuera de alcance

- **GIVEN** un usuario sin rol permitido o un coordinador sin alcance sobre el programa de la beca
- **WHEN** consulta `GET /api/v1/becas/{becaId}/datos-pago`
- **THEN** el sistema responde `403`.

### Requirement: Identificador de postulante en el evento BecaActivada

El evento de integración `BecaActivada` SHALL incluir de manera retrocompatible el campo opcional `postulanteEstudianteId` (sin datos personales adicionales) para permitir la sincronización automática de roles en otros microservicios.

#### Scenario: Activación de beca incluye postulanteEstudianteId sin PII

- **WHEN** una oferta es aceptada y se activa la beca
- **THEN** el sobre `BecaActivada` incluye `postulanteEstudianteId` con el identificador del titular de la beca
- **AND** no incluye nombre, número de documento, correo ni datos bancarios.
