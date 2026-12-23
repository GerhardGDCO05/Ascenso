# Registro de Auditoría — Cambio: rf36a-int5-msaud

- **Fecha de ejecución:** 21 de diciembre de 2026 (UTC-4)
- **Cambio:** `rf36a-int5-msaud`
- **Historia de usuario:** `HU-36A` — Parámetros de exportación para auditorías externas (`RF-36`)
- **Integrante:** 5 (`int5`)
- **Microservicio:** `ms-aud` (`MS-AUD` · `Ascenso.Auditoria`)

## Resumen de Actividades

1. **Dominio:** `PlantillaExportacionAuditoria`, `ParametrosExportacion` y sus excepciones.
2. **Aplicación:** comandos para crear, actualizar y desactivar; consultas para listar y obtener.
3. **Infraestructura:** migración `PlantillasExportacionAuditoria` con índice único parcial y triggers contra el borrado.
4. **API:** `AuditoriaExternaController`, `Requiere2FARequirement` y respuesta `401 SEGUNDO_FACTOR_REQUERIDO`.

## Validación Ejecutada (Salidas Reales)

```text
dotnet build Ascenso.Auditoria.sln -c Release --warnaserror  -> Build succeeded
dotnet format Ascenso.Auditoria.sln --verify-no-changes      -> exit 0
dotnet test Ascenso.Auditoria.sln
  Ascenso.Auditoria.Domain.Tests        131 correctas
  Ascenso.Auditoria.Application.Tests    50 correctas
  Ascenso.Auditoria.ArchitectureTests     9 correctas
  Ascenso.Auditoria.IntegrationTests    100 correctas
  Total: 290, fallidas: 0
openspec validate rf36a-int5-msaud --strict -> Change 'rf36a-int5-msaud' is valid
```
