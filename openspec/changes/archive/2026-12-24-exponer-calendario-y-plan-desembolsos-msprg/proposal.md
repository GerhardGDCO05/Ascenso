# Proposal

## Why

La Etapa 2 de alineación de contratos internos entre `MS-PRG` y `MS-BEC` requiere que `MS-PRG` exponga como fuente oficial las dos rutas internas de consulta que `MS-BEC` ya consume mediante `CalendarioAcademicoProgramaClient` (`RF-24`) y `PlanDesembolsoProgramaClient` (`RF-19`): la fecha límite de reporte académico por programa/período y el plan oficial de cuotas de desembolso. Actualmente `ProgramaBeca` en `MS-PRG` no modela ni persiste `CalendarioAcademicoPrograma` ni `PlanDesembolsoPrograma`, por lo que `MS-BEC` mantiene ambos contratos bloqueados en modo fallo cerrado.

## What Changes

- Modelar y persistir en el agregado `ProgramaBeca` de `MS-PRG` (con migración EF Core en esquema `programas`):
  - La entidad hija `CalendarioAcademicoPrograma` (definida en `docs/Explicacion_del_DDD_V7.md`) por `(programaBecaId, periodoAcademicoId)`, con `fechaLimiteReporteAcademico`, `ventanaRenovacionInicio` opcional, `ventanaRenovacionFin` opcional y `activo`.
  - La entidad hija `PlanDesembolsoPrograma` y su colección ordenada de cuotas `CuotaPlanDesembolso` por `(programaBecaId, periodoAcademicoId)`, con `frecuencia` (`MENSUAL` | `SEMESTRAL`), `destinatario` (`BECARIO` | `INSTITUCION`), `fechaInicio`, `fechaFin`, `activo` y `cuotas[]` (`numeroCuota`, `fechaProgramada`, `monto`).
- Exponer en `ProgramasInternosController` (`MS-PRG`) las dos rutas internas de consulta protegidas por PBAC `programas:leer` con respuesta 1:1 respecto a los clientes HTTP de `MS-BEC`:
  - `GET /internal/v1/programas/{programaBecaId:guid}/periodos/{periodoAcademicoId:guid}/calendario-academico`
  - `GET /internal/v1/programas/{programaBecaId:guid}/periodos/{periodoAcademicoId:guid}/plan-desembolsos`
- Exponer en `ProgramasController` (`MS-PRG`) los endpoints administrativos mínimos (upsert por programa y período, protegidos por `programas:editar`) para configurar `CalendarioAcademicoPrograma` y `PlanDesembolsoPrograma`:
  - `PUT /api/v1/programas/{programaId:guid}/periodos/{periodoAcademicoId:guid}/calendario-academico`
  - `PUT /api/v1/programas/{programaId:guid}/periodos/{periodoAcademicoId:guid}/plan-desembolsos`
- Estandarizar el manejo de errores para los contratos internos según lo que interpretan `CalendarioAcademicoProgramaClient` y `PlanDesembolsoProgramaClient`: `404 Not Found` (`ProblemDetails` con código específico) para programa inexistente, programa inactivo o período sin configuración activa, y `400 Bad Request` para identificadores vacíos/inválidos.
- **Límites explícitos de alcance:**
  - No se modifican las banderas `CalendarioAcademicoContratoConfirmado` ni `PlanDesembolsosContratoConfirmado` en `MS-BEC`; permanecen en `false` durante esta implementación hasta completar la validación E2E contra `MS-PRG` real (y `MS-PLT` para `PeriodoPorIdContratoConfirmado`).
  - Quedan fuera de este cambio las 5 rutas internas de la **Etapa 3** (`siguiente`, `renovacion`, `disponibilidad-renovacion`, `plan-renovacion` y política de pausa).

## Capabilities

### New Capabilities

_(Ninguna nueva capacidad de primer nivel; las nuevas operaciones amplían la capacidad existente de programas y contratos internos en `MS-PRG`.)_

### Modified Capabilities

- `ms-prg/programas`: Se agregan requisitos para la configuración administrativa y consulta interna de `CalendarioAcademicoPrograma` (`RF-24`) y `PlanDesembolsoPrograma` (`RF-19`) por programa y período académico, manteniendo la autorización PBAC `programas:leer` y `programas:editar`.

## Impact

- **Código afectado en `Apps/services/ms-prg/`:**
  - `Ascenso.Programas.Domain`: nuevas entidades `CalendarioAcademicoPrograma`, `PlanDesembolsoPrograma`, `CuotaPlanDesembolso`, enumeraciones `FrecuenciaDesembolso` y `DestinatarioPago`, excepciones de dominio (`CalendarioAcademicoNoEncontradoException`, `PlanDesembolsosNoEncontradoException`, `ProgramaBecaInactivoException`, validaciones de calendario y plan) y métodos encapsulados en `ProgramaBeca`.
  - `Ascenso.Programas.Application`: comandos/handlers/validadores de configuración administrativa, consultas/handlers internos (`ObtenerCalendarioAcademicoInterno`, `ObtenerPlanDesembolsosInterno`), ampliación de `IProgramaInternoReader` y DTOs en `ProgramaInternoDtos.cs`.
  - `Ascenso.Programas.Infrastructure`: configuraciones EF Core (`CalendarioAcademicoProgramaConfiguracion`, `PlanDesembolsoProgramaConfiguracion`, `CuotaPlanDesembolsoConfiguracion`), `DbSet`s en `ProgramasDbContext`, nueva migración EF Core, ampliación de `ProgramaInternoReader` y `ProgramaBecaRepository`.
  - `Ascenso.Programas.Api`: nuevos endpoints en `ProgramasInternosController` y `ProgramasController`.
  - `tests/`: pruebas unitarias de dominio y aplicación, pruebas de modelo de persistencia y pruebas de integración HTTP en `ContratosInternosApiIntegrationTests`.
- **Sin cambios en `Apps/services/ms-becas/`:** los clientes `CalendarioAcademicoProgramaClient.cs` y `PlanDesembolsoProgramaClient.cs` y sus banderas de configuración en `appsettings.json` no se modifican en este cambio.
- **Integración con `MS-PLT`:** `MS-PRG` no llama a `MS-PLT` para estos GET; la autoridad de fechas institucionales del período académico sigue perteneciendo a `MS-PLT` y el contraste lo realiza `MS-BEC` (`PlanDesembolsoProgramaClient.ValidarPeriodoInstitucionalAsync`).
