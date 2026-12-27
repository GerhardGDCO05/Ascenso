## ADDED Requirements

### Requirement: Verificación Persistente en PostgreSQL del Contrato Interno de Plan de Desembolsos
El sistema `MS-PRG` SHALL demostrar en PostgreSQL real que `ConfigurarPlanDesembolsos` y `GET /internal/v1/programas/{programaBecaId:guid}/periodos/{periodoAcademicoId:guid}/plan-desembolsos` persisten, reconcilian in-place y consultan planes `MENSUAL`/`SEMESTRAL` y `BECARIO`/`INSTITUCION` con cuotas ordenadas consecutivamente, devolviendo `404 PLAN_DESEMBOLSOS_NO_ENCONTRADO` ante planes inactivos o inexistentes.

#### Scenario: Persistencia, actualización in-place sin colisión de índice único y lectura ordenada en PostgreSQL
- **GIVEN** un `ProgramaBeca` activo en PostgreSQL y una configuración inicial `MENSUAL`/`BECARIO` con 3 cuotas para `periodoAcademicoId`
- **WHEN** se consulta el plan por `ObtenerPlanDesembolsosInternoQueryHandler`, luego se actualiza in-place a `SEMESTRAL`/`INSTITUCION` con 2 cuotas vía `ConfigurarPlanDesembolsosCommandHandler` y se vuelve a consultar
- **THEN** la primera consulta devuelve `MENSUAL`/`BECARIO` con 3 cuotas ordenadas `1..3`, la actualización no colisiona con el índice único `(plan_desembolso_programa_id, numero_cuota)` y la segunda consulta devuelve `SEMESTRAL`/`INSTITUCION` con exactamente 2 cuotas ordenadas `1..2`

#### Scenario: Respuesta 404 en PostgreSQL para plan inactivo, período sin plan o programa inexistente
- **GIVEN** un programa existente con un plan marcado `activo = false` para `periodoAcademicoId`, otro período sin plan configurado y un `programaBecaId` inexistente
- **WHEN** se consulta `ObtenerPlanDesembolsosInternoQueryHandler` para cada uno de los tres casos
- **THEN** el sistema lanza respectivamente `404 PLAN_DESEMBOLSOS_NO_ENCONTRADO` (plan inactivo), `404 PLAN_DESEMBOLSOS_NO_ENCONTRADO` (período sin plan) y `404 PROGRAMA_BECA_NO_ENCONTRADO` (programa inexistente)
