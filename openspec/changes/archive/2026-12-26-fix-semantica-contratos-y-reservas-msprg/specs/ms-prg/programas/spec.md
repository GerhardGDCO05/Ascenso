# Spec Delta: ms-prg/programas

## MODIFIED Requirements

### Requirement: Contrato Interno de Consulta de Política de Pausa
El sistema `MS-PRG` SHALL exponer `GET /internal/v1/programas/{programaBecaId:guid}/politica-pausa?periodoId={periodoAcademicoId}` bajo PBAC `programas:leer`, devolviendo `{ programaBecaId, periodoAcademicoId, duracionMaximaPausaPeriodos, estado: "ACTIVO" }`. MUST validar que el programa exista, esté `ACTIVO`, tenga `CondicionesPermanencia` y posea un calendario académico activo (`Activo == true`) para `periodoId`; responderá `404` en caso contrario y `400` ante `Guid.Empty`.

#### Scenario: Consulta exitosa de política de pausa en programa activo
- **GIVEN** un `ProgramaBeca` en estado `ACTIVO` con `CondicionesPermanencia.DuracionMaximaPausaPeriodos = 2` (o `0` cuando no habilita pausas) y un `CalendarioAcademicoPrograma` activo (`Activo = true`) para `periodoAcademicoId`
- **WHEN** un cliente con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/politica-pausa?periodoId={periodoAcademicoId}`
- **THEN** el sistema responde `200 OK` con `{ programaBecaId, periodoAcademicoId, duracionMaximaPausaPeriodos: 2, estado: "ACTIVO" }`.

#### Scenario: Respuesta 404 cuando el programa no existe, no está en estado ACTIVO o carece de condiciones
- **GIVEN** un `programaBecaId` inexistente, un `ProgramaBeca` en estado `BORRADOR`, `CONFIGURADO`, `CERRADO` o `ARCHIVADO`, o un programa sin `CondicionesPermanencia`
- **WHEN** se consulta `GET /internal/v1/programas/{programaBecaId}/politica-pausa?periodoId={periodoAcademicoId}`
- **THEN** el sistema responde `404 Not Found` con `ProblemDetails` (`PROGRAMA_BECA_NO_ENCONTRADO`, `PROGRAMA_BECA_INACTIVO` o `POLITICA_PAUSA_NO_ENCONTRADA`).

#### Scenario: Respuesta 404 cuando el período no existe o está inactivo en calendarios_academicos_programa
- **GIVEN** un `ProgramaBeca` en estado `ACTIVO` con `CondicionesPermanencia` válidas y un `periodoId` que no tiene registro en `programas.calendarios_academicos_programa` o cuyo registro tiene `Activo = false`
- **WHEN** se consulta `GET /internal/v1/programas/{programaBecaId}/politica-pausa?periodoId={periodoAcademicoId}`
- **THEN** el sistema responde `404 Not Found` con `ProblemDetails.Extensions["codigo"] = "POLITICA_PAUSA_NO_ENCONTRADA"`.

#### Scenario: Rechazo 400 cuando periodoId es ausente o Guid.Empty
- **GIVEN** una solicitud a `GET /internal/v1/programas/{programaBecaId}/politica-pausa` sin parámetro `periodoId` o con `periodoId = 00000000-0000-0000-0000-000000000000`
- **WHEN** el sistema valida la solicitud
- **THEN** responde `400 Bad Request` con `codigo = "SOLICITUD_INVALIDA"`.
