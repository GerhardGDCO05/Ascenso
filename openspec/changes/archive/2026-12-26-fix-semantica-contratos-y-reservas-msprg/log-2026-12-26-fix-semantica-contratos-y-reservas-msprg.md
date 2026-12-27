# Bitácora de Cierre — `fix-semantica-contratos-y-reservas-msprg`

- **Fecha:** 2026-12-26
- **Rama:** `fix/ms-prg-semantica-contratos-y-reservas` (base: `develop`)
- **Microservicio afectado:** `MS-PRG` (`Apps/services/ms-prg/`) + documentación contractual (`docs/contratos/`)

## Resumen de cambios implementados

1. **Punto 1 — Política de pausa (`GET /internal/v1/programas/{programaBecaId}/politica-pausa?periodoId=...`):**
   - `ObtenerPoliticaPausaInternaQueryHandler` ahora consulta `IProgramaInternoReader.ObtenerDatosCalendarioAcademicoAsync` y exige calendario existente y activo (`Activo == true`) en `programas.calendarios_academicos_programa`, respondiendo `404 POLITICA_PAUSA_NO_ENCONTRADA` en caso contrario y manteniendo `PROGRAMA_BECA_NO_ENCONTRADO` y `PROGRAMA_BECA_INACTIVO` diferenciados.
   - Se actualizaron las pruebas de aplicación/integración y `docs/contratos/ms-bec/politica-pausas.md`.
2. **Punto 2 — Semántica de `PresupuestoProgramaConfirmado`:**
   - Se corrigió `ProgramaBeca.ActivarReservaInterna` para emitir `PresupuestoEjecutado` real en `PresupuestoEjecutadoResultante` y se agregó el campo aditivo `ComprometidoBecasActivasResultante` en `PresupuestoProgramaConfirmadoDominioEvent` y `PresupuestoProgramaConfirmado`, preservando compatibilidad con `ConfirmarReservaPresupuesto`.
3. **Punto 3 — Reservas vencidas y pruebas de concurrencia:**
   - Se creó `ReservaPresupuestariaExpiradaException` (`409 RESERVA_EXPIRADA`) y se validó `ExpiraEn <= fechaUtc` en `ReservaPresupuestaria.ConfirmarInterna`.
   - Se corrigió el orden de validación en `ProgramaBeca.ActivarReservaInterna` para validar primero `Estado == Confirmada` (`409 TRANSICION_ESTADO_RESERVA_INVALIDA`) antes del chequeo de acumuladores reservados (`InvalidOperationException` → `500`).
   - Se añadieron los 4 escenarios faltantes en dominio, aplicación, API HTTP y concurrencia real PostgreSQL (`Testcontainers`) verificando cero doble restitución y ausencia de persistencia en `idempotencia_operaciones` tras `409`.
4. **Punto 4 — Documentación `ENLACE_UNIVERSIDAD` (sin código):**
   - Se documentó la propuesta contractual en `docs/contratos/ms-prg/vinculo-programa-universidad.md` y se referenció en `docs/contratos/ms-bec/acuerdos-pendientes.md`.

## Evidencia de verificación

- `dotnet format Ascenso.Programas.sln --verify-no-changes --no-restore --include <13 archivos .cs>` → `0` cambios pendientes (LF normalizado).
- `dotnet build Ascenso.Programas.sln -c Release --no-restore -warnaserror` → `0` errores, `0` advertencias.
- `dotnet test Ascenso.Programas.sln -c Release --no-build` → **316/316 pruebas superadas** (`Domain: 125/125`, `Architecture: 10/10`, `Application: 83/83`, `Integration: 98/98`).
