# Registro de Auditoría — Cambio: rf28b-int5-msaud

- **Fecha de ejecución:** 21 de diciembre de 2026 (UTC-4)
- **Cambio:** `rf28b-int5-msaud`
- **Historia de usuario:** `HU-28B` — Auditoría del historial integral por la Fundación (`RF-28`)
- **Integrante:** 5 (`int5`)
- **Microservicio:** `ms-aud` (`MS-AUD` · `Ascenso.Auditoria`)

## Resumen de Actividades

1. **Dominio:** `DetectorDobleBeneficio`, `EstadoBecaVigente`, `AlertaDobleBeneficio`, `RegistroAccesoConsulta`.
2. **Aplicación:** `ObtenerHistorialIntegralQuery`, `BuscarBecariosQuery`, `IRegistroAccesoConsultaRepository`.
3. **Infraestructura:** último estado por beca y migración `RegistroAccesoConsulta` con triggers.
4. **API:** `GET /api/v1/historial/becarios/{postulanteId}` y `GET /api/v1/historial/becarios` con el permiso `historial:leer`.
5. **Ajuste previo:** `HU-28A` pasó de validar el rol `BECARIO` a validar el permiso `historial:leer_propio`, según el estándar PBAC del equipo.

## Validación Ejecutada (Salidas Reales)

```text
dotnet build Ascenso.Auditoria.sln -c Release --warnaserror  -> Build succeeded
dotnet format Ascenso.Auditoria.sln --verify-no-changes      -> exit 0
dotnet test Ascenso.Auditoria.sln
  Ascenso.Auditoria.Domain.Tests        71 correctas
  Ascenso.Auditoria.Application.Tests   26 correctas
  Ascenso.Auditoria.ArchitectureTests    9 correctas
  Ascenso.Auditoria.IntegrationTests    45 correctas
  Total: 151, fallidas: 0
openspec validate rf28b-int5-msaud --strict -> Change 'rf28b-int5-msaud' is valid
```
