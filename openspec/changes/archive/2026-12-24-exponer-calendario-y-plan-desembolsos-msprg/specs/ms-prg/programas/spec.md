# Spec Delta

## ADDED Requirements

### Requirement: Contrato Interno de Consulta de Calendario Académico del Programa
El sistema `MS-PRG` SHALL exponer `GET /internal/v1/programas/{programaBecaId:guid}/periodos/{periodoAcademicoId:guid}/calendario-academico` bajo PBAC `programas:leer`, devolviendo `{ programaBecaId, periodoAcademicoId, fechaLimiteReporteAcademico, activo: true }` compatible 1:1 con `CalendarioAcademicoProgramaClient`. MUST responder `404` ante ausencia/inactividad y `400` ante parámetros vacíos.

#### Scenario: Consulta exitosa de calendario académico activo para programa y período
- **GIVEN** un `ProgramaBeca` en estado operativo (`CONFIGURADO` o `ACTIVO`) con un `CalendarioAcademicoPrograma` activo registrado para `(programaBecaId, periodoAcademicoId)` con `fechaLimiteReporteAcademico = 2027-06-15`
- **WHEN** un cliente de servicio con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoAcademicoId}/calendario-academico`
- **THEN** el sistema responde `200 OK` con `{ programaBecaId, periodoAcademicoId, fechaLimiteReporteAcademico: "2027-06-15", activo: true }`.

#### Scenario: Respuesta 404 cuando el programa no existe o está inactivo
- **GIVEN** un `programaBecaId` inexistente o un `ProgramaBeca` en estado no operativo (`BORRADOR`, `CERRADO` o `ARCHIVADO`)
- **WHEN** un cliente con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoAcademicoId}/calendario-academico`
- **THEN** el sistema responde `404 Not Found` con `ProblemDetails` y `codigo = "PROGRAMA_BECA_NO_ENCONTRADO"` o `codigo = "PROGRAMA_BECA_INACTIVO"` respectivamente.

#### Scenario: Respuesta 404 cuando el período carece de calendario o el calendario está inactivo
- **GIVEN** un `ProgramaBeca` operativo sin `CalendarioAcademicoPrograma` para `periodoAcademicoId` o con un calendario marcado con `activo = false`
- **WHEN** se consulta `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoAcademicoId}/calendario-academico`
- **THEN** el sistema responde `404 Not Found` con `ProblemDetails` y `codigo = "CALENDARIO_ACADEMICO_NO_ENCONTRADO"`, sin devolver `200 OK` con `activo: false`.

#### Scenario: Rechazo 400, 401 y 403 por parámetros inválidos o autorización insuficiente en calendario académico
- **GIVEN** una solicitud hacia `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoAcademicoId}/calendario-academico`
- **WHEN** `programaBecaId` o `periodoAcademicoId` es `Guid.Empty`, falta autenticación o el token carece del permiso `programas:leer`
- **THEN** el sistema responde respectivamente `400 Bad Request`, `401 Unauthorized` o `403 Forbidden` (`codigo = "PERMISO_DENEGADO"`).

### Requirement: Contrato Interno de Consulta de Plan de Desembolsos del Programa
El sistema `MS-PRG` SHALL exponer `GET /internal/v1/programas/{programaBecaId:guid}/periodos/{periodoAcademicoId:guid}/plan-desembolsos` bajo PBAC `programas:leer`, devolviendo `{ programaBecaId, periodoAcademicoId, frecuencia, destinatario, fechaInicio, fechaFin, cuotas }` compatible 1:1 con `PlanDesembolsoProgramaClient`. MUST responder `404` ante ausencia/inactividad y `400` ante parámetros vacíos.

#### Scenario: Consulta exitosa de plan de desembolsos activo con cuotas ordenadas y válidas
- **GIVEN** un `ProgramaBeca` en estado operativo (`CONFIGURADO` o `ACTIVO`) con un `PlanDesembolsoPrograma` activo para `(programaBecaId, periodoAcademicoId)`, `frecuencia = "MENSUAL"`, `destinatario = "BECARIO"`, `fechaInicio = 2027-01-01`, `fechaFin = 2027-06-30` y cuotas consecutivas desde `1` en orden cronológico con montos positivos de hasta dos decimales
- **WHEN** un cliente de servicio con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoAcademicoId}/plan-desembolsos`
- **THEN** el sistema responde `200 OK` con el payload completo exacto y `cuotas` ordenadas ascendentemente por `numeroCuota`.

#### Scenario: Respuesta 404 cuando el programa no existe, está inactivo o el período no tiene plan activo
- **GIVEN** un `programaBecaId` inexistente, un `ProgramaBeca` en estado no operativo (`BORRADOR`, `CERRADO` o `ARCHIVADO`), o un período sin `PlanDesembolsoPrograma` activo (`activo = false` o inexistente)
- **WHEN** un cliente con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoAcademicoId}/plan-desembolsos`
- **THEN** el sistema responde `404 Not Found` con `ProblemDetails` y código específico (`PROGRAMA_BECA_NO_ENCONTRADO`, `PROGRAMA_BECA_INACTIVO` o `PLAN_DESEMBOLSOS_NO_ENCONTRADO`).

#### Scenario: Rechazo 400, 401 y 403 por parámetros inválidos o autorización insuficiente en plan de desembolsos
- **GIVEN** una solicitud hacia `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoAcademicoId}/plan-desembolsos`
- **WHEN** `programaBecaId` o `periodoAcademicoId` es `Guid.Empty`, falta autenticación o el token carece del permiso `programas:leer`
- **THEN** el sistema responde respectivamente `400 Bad Request`, `401 Unauthorized` o `403 Forbidden` (`codigo = "PERMISO_DENEGADO"`).

### Requirement: Configuración Administrativa de Calendario Académico por Período
El sistema `MS-PRG` SHALL exponer `PUT /api/v1/programas/{programaId:guid}/periodos/{periodoAcademicoId:guid}/calendario-academico` protegido por PBAC `programas:editar` para registrar o actualizar el `CalendarioAcademicoPrograma` de un período específico, validando `fechaLimiteReporteAcademico` obligatoria, coherencia de ventana de renovación opcional (`ventanaRenovacionInicio <= ventanaRenovacionFin`) y estado editable del programa.

#### Scenario: Registro o actualización exitosa de calendario académico para un programa y período
- **GIVEN** un `ProgramaBeca` en estado `BORRADOR`, `CONFIGURADO` o `ACTIVO` y un operador con permiso `programas:editar`
- **WHEN** envía `PUT /api/v1/programas/{programaId}/periodos/{periodoAcademicoId}/calendario-academico` con `fechaLimiteReporteAcademico` válida, `activo = true` y opcionalmente `ventanaRenovacionInicio <= ventanaRenovacionFin`
- **THEN** el sistema persiste o actualiza el `CalendarioAcademicoPrograma` único para `(programaId, periodoAcademicoId)` y responde `200 OK` con el detalle configurado.

#### Scenario: Rechazo por fechas de calendario inválidas o programa cerrado/archivado
- **GIVEN** una solicitud `PUT /api/v1/programas/{programaId}/periodos/{periodoAcademicoId}/calendario-academico`
- **WHEN** `fechaLimiteReporteAcademico` está vacía, se informa solo un extremo de la ventana de renovación o `ventanaRenovacionFin < ventanaRenovacionInicio`, o el programa está en estado `CERRADO` o `ARCHIVADO`
- **THEN** el sistema rechaza la operación con `400 Bad Request` para errores de validación de fechas o `409 Conflict` (`ESTADO_PROGRAMA_INVALIDO`) si el programa no admite configuración.

### Requirement: Configuración Administrativa de Plan de Desembolsos por Período
El sistema `MS-PRG` SHALL exponer `PUT /api/v1/programas/{programaId:guid}/periodos/{periodoAcademicoId:guid}/plan-desembolsos` protegido por PBAC `programas:editar` para registrar o actualizar el `PlanDesembolsoPrograma` y sus `CuotaPlanDesembolso` por `(programaId, periodoAcademicoId)`, haciendo cumplir en dominio todas las invariantes exigidas por `PlanDesembolsoProgramaClient`.

#### Scenario: Registro o actualización exitosa de plan de desembolsos con cuotas válidas
- **GIVEN** un `ProgramaBeca` en estado `BORRADOR`, `CONFIGURADO` o `ACTIVO` y un operador con permiso `programas:editar`
- **WHEN** envía `PUT /api/v1/programas/{programaId}/periodos/{periodoAcademicoId}/plan-desembolsos` con `frecuencia` (`MENSUAL` o `SEMESTRAL`), `destinatario` (`BECARIO` o `INSTITUCION`), `fechaInicio <= fechaFin`, `activo = true` y al menos una cuota con `numeroCuota` consecutivo desde `1`, `fechaProgramada` dentro de `[fechaInicio, fechaFin]` en orden no decreciente y `monto > 0` con hasta dos decimales
- **THEN** el sistema persiste o reemplaza atómicamente el `PlanDesembolsoPrograma` y sus cuotas para `(programaId, periodoAcademicoId)` y responde `200 OK` con el plan configurado.

#### Scenario: Rechazo por invariantes inválidas de cuotas, fechas o códigos de enumeración
- **GIVEN** una solicitud `PUT /api/v1/programas/{programaId}/periodos/{periodoAcademicoId}/plan-desembolsos`
- **WHEN** `frecuencia` no es `MENSUAL|SEMESTRAL`, `destinatario` no es `BECARIO|INSTITUCION`, `fechaFin < fechaInicio`, `cuotas` está vacía, `numeroCuota` no es consecutivo desde `1`, alguna `fechaProgramada` queda fuera de `[fechaInicio, fechaFin]` o desordenada, o algún `monto <= 0` o posee más de dos decimales
- **THEN** el sistema rechaza la operación con `400 Bad Request` (`PLAN_DESEMBOLSOS_INVALIDO` o `VALIDACION_INVALIDA`) sin modificar el estado persistido.
