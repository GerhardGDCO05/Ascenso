# Tasks

## 1. Dominio (`Ascenso.Programas.Domain`)

- [x] 1.1 Ampliar `CalendarioAcademicoPrograma` con `PeriodoSiguienteId` (`Guid?`, validando que si se informa sea distinto de `Guid.Empty` y distinto de `PeriodoAcademicoId`) y `PlanDesembolsoPrograma` con `CostoMatriculaReferenciaId` (`Guid?`), `RequiereNuevaFirma` (`bool`) y `UrlPlantillaCompromiso` (`string?`, máximo `2048` caracteres), manteniendo encapsulamiento estricto sin setters públicos mutables; verificar con pruebas unitarias en `CalendarioYPlanDesembolsoDomainTests.cs`.
- [x] 1.2 Crear las excepciones de dominio HTTP `404` (`VentanaRenovacionNoEncontradaException`, `PeriodoSiguienteNoEncontradoException`, `PlanRenovacionNoEncontradoException`, `PoliticaPausaNoEncontradaException`) y actualizar `ProgramaBeca.ConfigurarCalendarioAcademico(...)` y `ProgramaBeca.ConfigurarPlanDesembolsos(...)` (incluyendo validación `requiereNuevaFirma == true` ⇒ `RequiereCompromisoFirmado == true`); verificar ejecutando `dotnet test Apps/services/ms-prg/tests/Ascenso.Programas.Domain.Tests/Ascenso.Programas.Domain.Tests.csproj -c Release --no-restore`.

## 2. Aplicación (`Ascenso.Programas.Application`)

- [x] 2.1 Ampliar `IProgramaInternoReader` con los métodos `AsNoTracking` para ventana de renovación, período siguiente, plan de renovación (resolviendo `CostoMatriculaReferencia` vigente) y lectura de programa para disponibilidad/política de pausa, y agregar los DTOs 1:1 en `ProgramaInternoDtos.cs` (`VentanaRenovacionInternaDto`, `VentanaRenovacionAnidadaDto`, `PeriodoSiguienteRenovacionInternoDto`, `PlanRenovacionInternoDto`, `CostoMatriculaRenovacionInternoDto`, `DisponibilidadRenovacionInternaDto`, `PoliticaPausaInternaDto`), actualizando además los DTOs/comandos/validadores de `ConfigurarCalendarioAcademico` y `ConfigurarPlanDesembolsos` de forma retrocompatible.
- [x] 2.2 Implementar las 5 consultas internas y sus handlers (`ObtenerVentanaRenovacionInterna`, `ObtenerPeriodoSiguienteRenovacionInterno`, `ObtenerPlanRenovacionInterno` replicando exactamente `CalculadoraMontoOferta.CalcularMontoPorPeriodo` de `MS-BEC`, `ObtenerDisponibilidadRenovacionInterna` y `ObtenerPoliticaPausaInterna`), registrarlas en `DependencyInjection.cs` y cubrir casos `200`, `404` y `400` en `ContratosInternosApplicationTests.cs` ejecutando `dotnet test Apps/services/ms-prg/tests/Ascenso.Programas.Application.Tests/Ascenso.Programas.Application.Tests.csproj -c Release --no-restore`.

## 3. Infraestructura y Persistencia (`Ascenso.Programas.Infrastructure`)

- [x] 3.1 Actualizar `CalendarioAcademicoProgramaConfiguracion` (`periodo_siguiente_id` + `CHECK` `ck_calendarios_academicos_periodo_siguiente_distinto`) y `PlanDesembolsoProgramaConfiguracion` (`costo_matricula_referencia_id` + FK opcional `fk_planes_desembolso_programa_costo_matricula`, `requiere_nueva_firma`, `url_plantilla_compromiso`), implementar los nuevos métodos de lectura en `ProgramaInternoReader`, y verificar el modelo en `ModeloPersistenciaProgramasTests.cs`.
- [x] 3.2 Generar la migración EF Core aditiva `AgregarCamposRenovacionCalendarioYPlan` en `Apps/services/ms-prg/Ascenso.Programas.Infrastructure/Persistence/Migrations/` y verificar compilación limpia en `Release`.

## 4. API, Integración y Validación CI (`Ascenso.Programas.Api`)

- [x] 4.1 Exponer las 5 rutas internas `GET` en `ProgramasInternosController` bajo `[Authorize(Policy = PermisosPrograma.Leer)]` (`renovacion`, `siguiente`, `plan-renovacion`, `disponibilidad-renovacion?montoSolicitado=...`, `politica-pausa?periodoId=...`) y agregar los campos opcionales retrocompatibles en los 2 `PUT` administrativos de `ProgramasController`.
- [x] 4.2 Ampliar `ContratosInternosApiIntegrationTests.cs` cubriendo: autorización PBAC (`401`/`403 PERMISO_DENEGADO`) en las 5 rutas nuevas, respuestas `200 OK` 1:1 con los 4 clientes de `MS-BEC` (incluyendo flujo `PUT → GET` para calendario con `periodoSiguienteId` y plan con `costoMatriculaReferenciaId`/`urlPlantillaCompromiso`), `404` por ausencia/inactividad/inconsistencia y `400` por parámetros inválidos; confirmar que las banderas en `MS-BEC` permanecen en `false`.
- [x] 4.3 Normalizar a LF los archivos `.cs` tocados y ejecutar la validación CI completa en `Apps/services/ms-prg/` (`dotnet format --verify-no-changes --no-restore --include <archivos>`, `dotnet build -c Release --no-restore -warnaserror`, `dotnet test -c Release --no-build`) comprobando 0 errores y 0 advertencias.

## Workflow follow-up

- Archivar el cambio con `openspec archive` una vez completada la implementación y auditoría en `apply`.
- En un cambio posterior (fuera de alcance), validar E2E y encender las banderas de contrato en `MS-BEC` contra `MS-PRG` y `MS-PLT` reales.
