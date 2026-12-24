# Spec Delta

## ADDED Requirements

### Requirement: Contrato Interno de Consulta de Ventana de Renovación
El sistema `MS-PRG` SHALL exponer `GET /internal/v1/programas/{programaBecaId:guid}/periodos/{periodoSolicitadoId:guid}/renovacion` bajo PBAC `programas:leer`, devolviendo `{ programaBecaId, periodoAcademicoId, ventanaRenovacionInicio, ventanaRenovacionFin, activo, permiteRenovacionTardiaExcepcional }` compatible 1:1 con `VentanaRenovacionProgramaClient`. MUST responder `404` si falta programa, está inactivo, faltan condiciones o no tiene ventana configurada, y `400` ante `Guid.Empty`.

#### Scenario: Consulta exitosa de ventana de renovación configurada
- **GIVEN** un `ProgramaBeca` operativo (`CONFIGURADO` o `ACTIVO`) con `CondicionesPermanencia` (`permiteRenovacionTardiaExcepcional = true`) y un `CalendarioAcademicoPrograma` para `periodoSolicitadoId` con `ventanaRenovacionInicio = 2027-06-20`, `ventanaRenovacionFin = 2027-06-30` y `activo = true`
- **WHEN** un cliente con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoSolicitadoId}/renovacion`
- **THEN** el sistema responde `200 OK` con `{ programaBecaId, periodoAcademicoId: periodoSolicitadoId, ventanaRenovacionInicio: "2027-06-20", ventanaRenovacionFin: "2027-06-30", activo: true, permiteRenovacionTardiaExcepcional: true }`.

#### Scenario: Respuesta 404 cuando falta programa, está inactivo o carece de ventana de renovación
- **GIVEN** un `programaBecaId` inexistente, un programa en estado no operativo (`BORRADOR`, `CERRADO`, `ARCHIVADO`), un programa sin `CondicionesPermanencia`, o un período sin calendario o con `ventanaRenovacionInicio`/`ventanaRenovacionFin` nulas
- **WHEN** se consulta `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoSolicitadoId}/renovacion`
- **THEN** el sistema responde `404 Not Found` con `ProblemDetails` y código específico (`PROGRAMA_BECA_NO_ENCONTRADO`, `PROGRAMA_BECA_INACTIVO` o `VENTANA_RENOVACION_NO_ENCONTRADA`).

#### Scenario: Rechazo 400, 401 y 403 en ventana de renovación
- **GIVEN** una solicitud hacia `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoSolicitadoId}/renovacion`
- **WHEN** `programaBecaId` o `periodoSolicitadoId` es `Guid.Empty`, falta autenticación o el token carece de `programas:leer`
- **THEN** el sistema responde respectivamente `400 Bad Request`, `401 Unauthorized` o `403 Forbidden` (`codigo = "PERMISO_DENEGADO"`).

### Requirement: Contrato Interno de Consulta de Período Siguiente de Renovación
El sistema `MS-PRG` SHALL exponer `GET /internal/v1/programas/{programaBecaId:guid}/periodos/{periodoOrigenId:guid}/siguiente` bajo PBAC `programas:leer`, devolviendo `{ programaBecaId, periodoOrigenId, periodoSiguienteId, ventana }` compatible 1:1 con `PeriodoSiguienteRenovacionProgramaClient`. MUST responder `404` si no existe enlace explícito a un período siguiente distinto con ventana configurada, y `400` ante `Guid.Empty`.

#### Scenario: Consulta exitosa de período siguiente y su ventana de renovación
- **GIVEN** un `ProgramaBeca` operativo con `CondicionesPermanencia`, un `CalendarioAcademicoPrograma` para `periodoOrigenId` con `periodoSiguienteId = P2` (`P2 != periodoOrigenId`), y un `CalendarioAcademicoPrograma` para `P2` con ventana de renovación configurada
- **WHEN** un cliente con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoOrigenId}/siguiente`
- **THEN** el sistema responde `200 OK` con `{ programaBecaId, periodoOrigenId, periodoSiguienteId: P2, ventana: { periodoAcademicoId: P2, ventanaRenovacionInicio, ventanaRenovacionFin, activo, permiteRenovacionTardiaExcepcional } }`.

#### Scenario: Respuesta 404 cuando el período origen no tiene siguiente o el siguiente carece de ventana
- **GIVEN** un `ProgramaBeca` inexistente/inactivo, un período origen sin calendario o con `periodoSiguienteId == null`, o un período siguiente sin ventana de renovación configurada
- **WHEN** se consulta `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoOrigenId}/siguiente`
- **THEN** el sistema responde `404 Not Found` con `ProblemDetails` (`PROGRAMA_BECA_NO_ENCONTRADO`, `PROGRAMA_BECA_INACTIVO`, `PERIODO_SIGUIENTE_NO_ENCONTRADO` o `VENTANA_RENOVACION_NO_ENCONTRADA`).

### Requirement: Contrato Interno de Consulta de Plan de Renovación
El sistema `MS-PRG` SHALL exponer `GET /internal/v1/programas/{programaBecaId:guid}/periodos/{periodoSolicitadoId:guid}/plan-renovacion` bajo PBAC `programas:leer`, devolviendo el plan completo compatible 1:1 con `PlanNuevoPeriodoProgramaClient` (programa, arancel vigente, cobertura, permanencia, firma/plantilla y cuotas). MUST responder `404` si falta cualquiera de las piezas vigentes o las cuotas no coinciden con la cobertura calculada.

#### Scenario: Consulta exitosa de plan de renovación completo y consistente
- **GIVEN** un `ProgramaBeca` operativo con `CondicionesPermanencia`, `PlanDesembolsoPrograma` activo para `periodoSolicitadoId`, `CostoMatriculaReferencia` en estado `VIGENTE` para `periodoSolicitadoId` en `USD`, `urlPlantillaCompromiso` presente cuando `requiereCompromisoFirmado == true`, y suma de cuotas igual al monto calculado por `PoliticaCobertura`
- **WHEN** un cliente con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoSolicitadoId}/plan-renovacion`
- **THEN** el sistema responde `200 OK` con todos los campos requeridos por `PlanNuevoPeriodoProgramaClient` (`programaBecaId`, `periodoAcademicoId`, `nombrePrograma`, `permiteAcumulacion`, `costoMatricula`, `politicaCobertura`, `condicionesPermanencia`, `requiereCompromisoFirmado`, `requiereNuevaFirma`, `urlPlantillaCompromiso`, `frecuencia`, `destinatario`, `fechaInicio`, `fechaFin` y `cuotas` ordenadas).

#### Scenario: Respuesta 404 cuando falta arancel vigente, plan activo, plantilla obligatoria o consistencia financiera
- **GIVEN** un `ProgramaBeca` inexistente/inactivo, sin `CondicionesPermanencia`, sin `PlanDesembolsoPrograma` activo para `periodoSolicitadoId`, sin `CostoMatriculaReferencia` vigente para ese período, con `requiereCompromisoFirmado == true` sin `urlPlantillaCompromiso`, o cuya suma de cuotas difiere del monto de cobertura
- **WHEN** se consulta `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoSolicitadoId}/plan-renovacion`
- **THEN** el sistema responde `404 Not Found` con `ProblemDetails` (`PROGRAMA_BECA_NO_ENCONTRADO`, `PROGRAMA_BECA_INACTIVO` o `PLAN_RENOVACION_NO_ENCONTRADO`).

### Requirement: Contrato Interno de Consulta Preliminar de Disponibilidad de Renovación
El sistema `MS-PRG` SHALL exponer `GET /internal/v1/programas/{programaBecaId:guid}/periodos/{periodoSolicitadoId:guid}/disponibilidad-renovacion?montoSolicitado={0.00}` bajo PBAC `programas:leer`, devolviendo `{ programaBecaId, periodoAcademicoId, montoSolicitado, tieneDisponibilidad }` compatible 1:1 con `PresupuestoRenovacionProgramaClient` sin comprometer fondos. MUST responder `400` si `montoSolicitado <= 0` o tiene más de dos decimales y `404` si el programa no existe o está inactivo.

#### Scenario: Consulta preliminar con disponibilidad suficiente e insuficiente sin mutar presupuesto
- **GIVEN** un `ProgramaBeca` operativo con `PresupuestoDisponible = 1000.00`
- **WHEN** un cliente con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoSolicitadoId}/disponibilidad-renovacion?montoSolicitado=800.00` y luego con `montoSolicitado=1200.00`
- **THEN** el sistema responde `200 OK` con `tieneDisponibilidad = true` para `800.00` y `tieneDisponibilidad = false` para `1200.00`, repitiendo `programaBecaId`, `periodoAcademicoId` y `montoSolicitado` sin modificar `PresupuestoReservado` ni `PresupuestoDisponible`.

#### Scenario: Rechazo 400 por monto inválido y 404 por programa inexistente o inactivo
- **GIVEN** una solicitud a `disponibilidad-renovacion`
- **WHEN** `montoSolicitado <= 0`, tiene más de dos decimales o algún GUID es vacío, o bien el programa no existe o no está operativo
- **THEN** el sistema responde `400 Bad Request` para parámetros inválidos o `404 Not Found` (`PROGRAMA_BECA_NO_ENCONTRADO` / `PROGRAMA_BECA_INACTIVO`) para programa ausente o inactivo.

### Requirement: Contrato Interno de Consulta de Política de Pausa
El sistema `MS-PRG` SHALL exponer `GET /internal/v1/programas/{programaBecaId:guid}/politica-pausa?periodoId={periodoAcademicoId}` bajo PBAC `programas:leer`, devolviendo `{ programaBecaId, periodoAcademicoId, duracionMaximaPausaPeriodos, estado: "ACTIVO" }` compatible 1:1 con `PoliticaPausaProgramaClient`. MUST responder `404` si el programa no existe, su estado es distinto de `ACTIVO` o carece de `CondicionesPermanencia`, y `400` ante `Guid.Empty`.

#### Scenario: Consulta exitosa de política de pausa en programa activo
- **GIVEN** un `ProgramaBeca` en estado `ACTIVO` con `CondicionesPermanencia.DuracionMaximaPausaPeriodos = 2` (o `0` cuando no habilita pausas)
- **WHEN** un cliente con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/politica-pausa?periodoId={periodoAcademicoId}`
- **THEN** el sistema responde `200 OK` con `{ programaBecaId, periodoAcademicoId, duracionMaximaPausaPeriodos: 2, estado: "ACTIVO" }`.

#### Scenario: Respuesta 404 cuando el programa no existe, no está en estado ACTIVO o carece de condiciones
- **GIVEN** un `programaBecaId` inexistente, un `ProgramaBeca` en estado `BORRADOR`, `CONFIGURADO`, `CERRADO` o `ARCHIVADO`, o un programa sin `CondicionesPermanencia`
- **WHEN** se consulta `GET /internal/v1/programas/{programaBecaId}/politica-pausa?periodoId={periodoAcademicoId}`
- **THEN** el sistema responde `404 Not Found` con `ProblemDetails` (`PROGRAMA_BECA_NO_ENCONTRADO`, `PROGRAMA_BECA_INACTIVO` o `POLITICA_PAUSA_NO_ENCONTRADA`).

## MODIFIED Requirements

### Requirement: Configuración Administrativa de Calendario Académico por Período
El sistema `MS-PRG` SHALL exponer `PUT /api/v1/programas/{programaId:guid}/periodos/{periodoAcademicoId:guid}/calendario-academico` protegido por PBAC `programas:editar` para registrar o actualizar el `CalendarioAcademicoPrograma` de un período, validando `fechaLimiteReporteAcademico`, ventana de renovación opcional, `periodoSiguienteId` opcional distinto del período actual y estado editable del programa.

#### Scenario: Registro o actualización exitosa de calendario académico para un programa y período
- **GIVEN** un `ProgramaBeca` en estado `BORRADOR`, `CONFIGURADO` o `ACTIVO` y un operador con permiso `programas:editar`
- **WHEN** envía `PUT /api/v1/programas/{programaId}/periodos/{periodoAcademicoId}/calendario-academico` con `fechaLimiteReporteAcademico` válida, `activo = true`, opcionalmente `ventanaRenovacionInicio <= ventanaRenovacionFin` y opcionalmente `periodoSiguienteId` distinto de `periodoAcademicoId`
- **THEN** el sistema persiste o actualiza el `CalendarioAcademicoPrograma` único para `(programaId, periodoAcademicoId)` y responde `200 OK` con el detalle configurado incluyendo `periodoSiguienteId`.

#### Scenario: Rechazo por fechas de calendario inválidas o programa cerrado/archivado
- **GIVEN** una solicitud `PUT /api/v1/programas/{programaId}/periodos/{periodoAcademicoId}/calendario-academico`
- **WHEN** `fechaLimiteReporteAcademico` está vacía, se informa solo un extremo de la ventana de renovación o `ventanaRenovacionFin < ventanaRenovacionInicio`, `periodoSiguienteId == periodoAcademicoId` o `Guid.Empty`, o el programa está en estado `CERRADO` o `ARCHIVADO`
- **THEN** el sistema rechaza la operación con `400 Bad Request` para errores de validación o `409 Conflict` (`ESTADO_PROGRAMA_INVALIDO`) si el programa no admite configuración.

### Requirement: Configuración Administrativa de Plan de Desembolsos por Período
El sistema `MS-PRG` SHALL exponer `PUT /api/v1/programas/{programaId:guid}/periodos/{periodoAcademicoId:guid}/plan-desembolsos` protegido por PBAC `programas:editar` para registrar o actualizar el `PlanDesembolsoPrograma` y sus `CuotaPlanDesembolso` por `(programaId, periodoAcademicoId)`, admitiendo además `costoMatriculaReferenciaId`, `requiereNuevaFirma` y `urlPlantillaCompromiso` opcionales para sustentar el plan de renovación.

#### Scenario: Registro o actualización exitosa de plan de desembolsos con cuotas válidas
- **GIVEN** un `ProgramaBeca` en estado `BORRADOR`, `CONFIGURADO` o `ACTIVO` y un operador con permiso `programas:editar`
- **WHEN** envía `PUT /api/v1/programas/{programaId}/periodos/{periodoAcademicoId}/plan-desembolsos` con `frecuencia` (`MENSUAL` o `SEMESTRAL`), `destinatario` (`BECARIO` o `INSTITUCION`), `fechaInicio <= fechaFin`, cuotas válidas y opcionalmente `costoMatriculaReferenciaId`, `requiereNuevaFirma` (coherente con `ProgramaBeca.RequiereCompromisoFirmado`) y `urlPlantillaCompromiso` (`<= 2048` caracteres)
- **THEN** el sistema persiste o reconcilia atómicamente el `PlanDesembolsoPrograma` y sus cuotas para `(programaId, periodoAcademicoId)` y responde `200 OK` con el plan configurado.

#### Scenario: Rechazo por invariantes inválidas de cuotas, fechas o códigos de enumeración
- **GIVEN** una solicitud `PUT /api/v1/programas/{programaId}/periodos/{periodoAcademicoId}/plan-desembolsos`
- **WHEN** `frecuencia`, `destinatario`, `fechaInicio`/`fechaFin` o `cuotas` violan las invariantes, `requiereNuevaFirma == true` en un programa con `requiereCompromisoFirmado == false`, o `urlPlantillaCompromiso` excede `2048` caracteres
- **THEN** el sistema rechaza la operación con `400 Bad Request` (`PLAN_DESEMBOLSOS_INVALIDO` o `VALIDACION_INVALIDA`) sin modificar el estado persistido.
