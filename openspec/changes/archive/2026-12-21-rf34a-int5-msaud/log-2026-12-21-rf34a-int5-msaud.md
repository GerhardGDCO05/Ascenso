# Registro de Auditoría — Cambio: rf34a-int5-msaud

- **Fecha de ejecución:** 21 de diciembre de 2026 (UTC-4)
- **Cambio:** `rf34a-int5-msaud`
- **Historia de usuario:** `HU-34A` — Visualización del cuadro de mando consolidado institucional (`RF-34`)
- **Integrante:** 5 (`int5`)
- **Microservicio:** `ms-aud` (`MS-AUD` · `Ascenso.Auditoria`)

## Resumen de Actividades

1. **Contrato:** `HechoReportable` documentado en `docs/contratos/ms-aud/eventos.md`.
2. **Dominio:** `HechoReporteInstitucional`, `TipoHechoReporte`, `HechoReporteInvalidoException`.
3. **Aplicación:** `RegistrarHechoReporteCommand`, `ObtenerPanelInstitucionalQuery`, `IReporteInstitucionalLectura`.
4. **Infraestructura:** migración `ReporteInstitucional` con triggers, lectura del panel y `HechoReportableConsumidor`.
5. **API:** `GET /api/v1/reportes/institucional` con `reportes:leer_institucional`.

## Validación Ejecutada (Salidas Reales)

```text
dotnet build Ascenso.Auditoria.sln -c Release --warnaserror  -> Build succeeded
dotnet format Ascenso.Auditoria.sln --verify-no-changes      -> exit 0
dotnet test Ascenso.Auditoria.sln
  Ascenso.Auditoria.Domain.Tests        90 correctas
  Ascenso.Auditoria.Application.Tests   33 correctas
  Ascenso.Auditoria.ArchitectureTests    9 correctas
  Ascenso.Auditoria.IntegrationTests    52 correctas
  Total: 184, fallidas: 0
openspec validate rf34a-int5-msaud --strict -> Change 'rf34a-int5-msaud' is valid
```
