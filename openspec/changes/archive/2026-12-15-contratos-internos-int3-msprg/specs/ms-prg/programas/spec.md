## ADDED Requirements

### Requirement: Contrato Interno de Consulta de Condiciones de Programa
El sistema `MS-PRG` SHALL exponer `GET /internal/v1/programas/{programaBecaId:guid}/condiciones?carreraId={guid}&periodoId={guid}` bajo el permiso PBAC `programas:leer`, devolviendo un DTO 1:1 con `ProgramasClient.cs` (programa, cobertura, permanencia, arancel vigente y convenio). MUST responder `422 CONVENIO_VENCIDO` si no hay convenio vigente (`RN-PRG-05`), `404` si falta programa, carrera elegible, permanencia o arancel vigente, y `400` si los parámetros son inválidos.

#### Scenario: Consulta exitosa de condiciones vigentes de un programa para carrera y período
- **GIVEN** un `ProgramaBeca` existente con `CondicionesPermanencia` configuradas, una `CarreraElegible` activa incluida en `CriteriosElegibilidad.CarrerasElegiblesIds` perteneciente a una `UniversidadAliada` activa con `Convenio` en estado `VIGENTE` y `FechaFin >= fechaReferencia`, y un `CostoMatriculaReferencia` en estado `VIGENTE` para esa carrera y el `periodoId`
- **WHEN** un cliente de servicio con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/condiciones?carreraId={carreraId}&periodoId={periodoId}`
- **THEN** el sistema responde `200 OK` con el DTO completo (`programaBecaId`, `codigo`, `nombre`, `duracionPeriodos`, `permiteAcumulacion`, `requiereCompromisoFirmado`, `estado`, `carreraId`, `periodoAcademicoId`, `universidadAliadaId`, `politicaCobertura`, `condicionesPermanencia`, `costoMatricula` con `fechaVigenciaDesde` y `fechaVigenciaHasta` proyectadas a `DateOnly`, y `convenio` con `universidadAliadaId`, `convenioId`, `estado = "VIGENTE"` y `fechaFin`).

#### Scenario: Rechazo con 422 CONVENIO_VENCIDO cuando la universidad no tiene convenio vigente
- **GIVEN** un `ProgramaBeca` y una `CarreraElegible` válida cuya `UniversidadAliada` propietaria se encuentra inactiva o sin ningún `Convenio` vigente en la fecha de referencia (`RN-PRG-05`)
- **WHEN** se consulta `GET /internal/v1/programas/{programaBecaId}/condiciones?carreraId={carreraId}&periodoId={periodoId}`
- **THEN** el sistema rechaza la operación con `422 Unprocessable Entity` y cuerpo `ProblemDetails` con `codigo = "CONVENIO_VENCIDO"`.

#### Scenario: Respuesta 404 cuando falta programa, carrera elegible, permanencia o arancel vigente
- **GIVEN** un `programaBecaId` inexistente, una `carreraId` que no existe, está inactiva o no forma parte de `CriteriosElegibilidad.CarrerasElegiblesIds`, un programa sin `CondicionesPermanencia` o la ausencia de un `CostoMatriculaReferencia` en estado `VIGENTE` para `(carreraId, periodoId)`
- **WHEN** se consulta `GET /internal/v1/programas/{programaBecaId}/condiciones?carreraId={carreraId}&periodoId={periodoId}`
- **THEN** el sistema responde `404 Not Found`.

#### Scenario: Rechazo 400 cuando los parámetros de consulta son inválidos
- **GIVEN** una solicitud a `GET /internal/v1/programas/{programaBecaId}/condiciones` donde `programaBecaId`, `carreraId` o `periodoId` es `Guid.Empty` o falta algún parámetro obligatorio
- **WHEN** el sistema valida los parámetros de entrada
- **THEN** responde `400 Bad Request`.

### Requirement: Contrato Interno de Consulta de Disponibilidad de Programa
El sistema `MS-PRG` SHALL exponer `GET /internal/v1/programas/{programaBecaId:guid}/disponibilidad` bajo el permiso PBAC `programas:leer`, devolviendo un DTO 1:1 con `DisponibilidadRankingClient.cs` (`programaBecaId`, `moneda`, `presupuestoDisponible`, `comprometidoRenovacionesPendientes`, `cuposDisponibles`), donde `presupuestoDisponible` expresa el saldo bruto antes de descontar `comprometidoRenovacionesPendientes`.

#### Scenario: Consulta exitosa de disponibilidad sin renovaciones pendientes
- **GIVEN** un `ProgramaBeca` existente con `Moneda = "USD"`, `CuposDisponibles = 5`, `PresupuestoDisponible = 12000.00` y sin reservas de tipo `RENOVACION` pendientes ni confirmadas
- **WHEN** un cliente con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/disponibilidad`
- **THEN** el sistema responde `200 OK` con `programaBecaId`, `moneda = "USD"`, `presupuestoDisponible = 12000.00`, `comprometidoRenovacionesPendientes = 0.00` y `cuposDisponibles = 5`.

#### Scenario: Consulta exitosa de disponibilidad con renovaciones pendientes evitando doble descuento
- **GIVEN** un `ProgramaBeca` existente con `PresupuestoDisponible = 8000.00` y reservas de tipo `RENOVACION` en estado `Reservada` o `Confirmada` cuya sumatoria de monto es `2000.00`
- **WHEN** se consulta `GET /internal/v1/programas/{programaBecaId}/disponibilidad`
- **THEN** el sistema responde `200 OK` con `presupuestoDisponible = 10000.00` (`PresupuestoDisponible + 2000.00`) y `comprometidoRenovacionesPendientes = 2000.00`, preservando la identidad `presupuestoDisponible - comprometidoRenovacionesPendientes == ProgramaBeca.PresupuestoDisponible`.

#### Scenario: Respuesta 404 cuando el programa no existe en disponibilidad
- **GIVEN** un `programaBecaId` que no corresponde a ningún `ProgramaBeca` registrado
- **WHEN** se consulta `GET /internal/v1/programas/{programaBecaId}/disponibilidad`
- **THEN** el sistema responde `404 Not Found`.

### Requirement: Autorización PBAC para Contratos Internos de Programas
El sistema `MS-PRG` SHALL resolver dinámicamente en `ProveedorPoliticasPermiso` las políticas PBAC `programas:*` (`programas:leer`, `programas:asignar_cupos`, `programas:crear`, `programas:editar`) validando el claim JWT `permissions` como arreglo de strings, rechazando solicitudes no autenticadas con `401 Unauthorized` y solicitudes sin el permiso exigido con `403 Forbidden` (`codigo = "PERMISO_DENEGADO"`).

#### Scenario: Rechazo 401 y 403 PERMISO_DENEGADO en endpoints internos de programas
- **GIVEN** una solicitud a `GET /internal/v1/programas/{programaBecaId}/condiciones` o `GET /internal/v1/programas/{programaBecaId}/disponibilidad`
- **WHEN** la solicitud carece de token autenticado o presenta un token sin el permiso `programas:leer` en el claim `permissions`
- **THEN** el sistema responde `401 Unauthorized` si no está autenticada, o `403 Forbidden` con `ProblemDetails.Extensions["codigo"] = "PERMISO_DENEGADO"` si carece del permiso requerido.
