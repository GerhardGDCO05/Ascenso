# Proposal

## Why

La auditoría técnica de los contratos internos y del ciclo de reservas de `MS-PRG` identificó tres brechas semánticas y de validación que impiden dar por cerrados formalmente los contratos con `MS-BEC`: (1) `GET /internal/v1/programas/{programaBecaId}/politica-pausa` hace eco de cualquier `periodoId` no vacío sin comprobar si el período existe y está activo en `programas.calendarios_academicos_programa`, y su documentación contractual sigue marcada como no publicada; (2) `ProgramaBeca.ActivarReservaInterna` emite el evento `PresupuestoProgramaConfirmado` pasando `ComprometidoBecasActivas` dentro del campo `PresupuestoEjecutadoResultante`; y (3) `ConfirmarReservaInterna` no verifica `ExpiraEn <= fechaEfectiva` cuando una reserva pendiente ya venció pero el trabajo recurrente de expiración aún no ha corrido, permitiendo confirmar reservas vencidas y dejando cuatro escenarios de prueba sin cobertura en `MS-PRG`. Adicionalmente, para destrabar el análisis del actor `ENLACE_UNIVERSIDAD`, hace falta documentar el contrato propuesto de vínculo programa-universidad sin introducir código nuevo todavía.

## What Changes

- **Política de pausa (`MS-PRG` + doc contractual):**
  - Validar en `ObtenerPoliticaPausaInternaQueryHandler` que `periodoId` exista y esté activo (`Activo == true`) para el `programaBecaId` en `programas.calendarios_academicos_programa` reutilizando `IProgramaInternoReader.ObtenerDatosCalendarioAcademicoAsync`; si no existe o está inactivo, responder `404 Not Found` con `codigo: "POLITICA_PAUSA_NO_ENCONTRADA"`, manteniendo diferenciados `PROGRAMA_BECA_NO_ENCONTRADO` y `PROGRAMA_BECA_INACTIVO` en `ProblemDetails.Extensions["codigo"]`.
  - Actualizar `docs/contratos/ms-bec/politica-pausas.md` con la ruta real publicada por `MS-PRG`, el esquema `200 OK`, la validación de calendario activo, los códigos `404`/`400` y el estado vigente del lado proveedor.
- **Semántica del evento `PresupuestoProgramaConfirmado` (`MS-PRG`):**
  - Corregir `ProgramaBeca.ActivarReservaInterna` para informar el `PresupuestoEjecutado` real en `PresupuestoEjecutadoResultante` en lugar de `ComprometidoBecasActivas`.
  - Agregar de forma aditiva `ComprometidoBecasActivasResultante` en `PresupuestoProgramaConfirmadoDominioEvent` y en el evento de integración `PresupuestoProgramaConfirmado`, preservando compatibilidad con el flujo legacy `ConfirmarReservaPresupuesto`.
  - Especificar la semántica exacta de ambos campos en el delta de `ms-prg/presupuesto` dejando constancia de que actualmente no existen consumidores activos en otros microservicios.
- **Ciclo de reservas vencidas y cobertura de pruebas (`MS-PRG`):**
  - Validar `ExpiraEn <= fechaEfectiva` en `ReservaPresupuestaria.ConfirmarInterna` / `ProgramaBeca.ConfirmarReservaInterna` y rechazar con `409 Conflict` (`codigo: "RESERVA_EXPIRADA"`) sin alterar saldos ni cupos cuando la reserva ya superó su TTL antes de que ejecute el job.
  - Conservar sin cambios el comportamiento seguro de `/activar` (sin expiración TTL una vez `Confirmada`) y `/liberar` (permite liberar una reserva `Reservada` vencida antes del job y evita doble restitución).
  - Incorporar los 4 casos de prueba faltantes en dominio, API de integración y PostgreSQL concurrente (confirmar vencida antes del job, transiciones sobre reserva ya expirada por el job, liberar vencida antes del job + corrida posterior del job, y concurrencia real job vs. `/confirmar` y `/liberar`).
- **Documentación del vínculo programa-universidad (`ENLACE_UNIVERSIDAD`, solo docs):**
  - Documentar en `docs/contratos/ms-prg/vinculo-programa-universidad.md` (y referenciarlo en `docs/contratos/ms-bec/acuerdos-pendientes.md`) el contrato propuesto por `MS-PRG` sin implementar código C# ni endpoints nuevos en este cambio, explicitando qué ya modela `MS-PRG` y qué depende de acuerdos con `MS-PLT` y `MS-BEC`.

## Capabilities

### New Capabilities
<!-- Ninguna capacidad nueva: el cambio ajusta requisitos existentes en ms-prg/programas y ms-prg/presupuesto, y documenta la propuesta futura del vínculo programa-universidad sin código. -->

### Modified Capabilities
- `ms-prg/programas`: Exigir existencia y vigencia (`Activo == true`) del `periodoId` en `programas.calendarios_academicos_programa` al consultar `GET /internal/v1/programas/{programaBecaId}/politica-pausa`.
- `ms-prg/presupuesto`: Corregir la semántica de `PresupuestoProgramaConfirmado` en `ActivarReservaInterna` (con `PresupuestoEjecutadoResultante` real y `ComprometidoBecasActivasResultante` aditivo) y rechazar con `409 RESERVA_EXPIRADA` la confirmación interna de reservas pendientes cuyo TTL (`ExpiraEn`) ya venció antes de la ejecución del job.

## Impact

- **Código afectado (solo `Apps/services/ms-prg/`):**
  - `Ascenso.Programas.Domain`: `ProgramaBeca`, `ReservaPresupuestaria`, `PresupuestoProgramaConfirmadoDominioEvent` y nueva excepción de dominio `ReservaPresupuestariaExpiradaException` (`409 RESERVA_EXPIRADA`).
  - `Ascenso.Programas.Application`: `ObtenerPoliticaPausaInternaQueryHandler`, `ActivarReservaInternaCommandHandler`, `ConfirmarReservaPresupuestoCommandHandler` y `PresupuestoProgramaConfirmado`.
  - `tests/`: `Ascenso.Programas.Domain.Tests`, `Ascenso.Programas.Application.Tests` (`ContratosInternosApplicationTests`, `ProgramasCommandAndQueryHandlerTests`) y `Ascenso.Programas.IntegrationTests` (`ContratosInternosApiIntegrationTests`, `ExpirarReservasPendientesIntegrationTests`).
- **Documentación afectada (`docs/contratos/`):**
  - `docs/contratos/ms-bec/politica-pausas.md` (actualización de estado y validación de período).
  - `docs/contratos/ms-prg/vinculo-programa-universidad.md` (nuevo documento de propuesta contractual).
  - `docs/contratos/ms-bec/acuerdos-pendientes.md` (referencia al documento propuesto).
- **Fuera de alcance explícito:**
  - Cero cambios en `Apps/services/ms-becas/` (incluyendo `appsettings.json`), `ms-pos`, `ms-plt` y `frontend/`.
  - Cero migraciones de EF Core (no se requieren nuevas tablas ni columnas).
  - Cero endpoints o código C# para `ENLACE_UNIVERSIDAD`.
