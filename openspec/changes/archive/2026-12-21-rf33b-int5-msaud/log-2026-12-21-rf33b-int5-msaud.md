# Registro de Auditoría — Cambio: rf33b-int5-msaud

- **Fecha de ejecución:** 21 de diciembre de 2026 (UTC-4)
- **Cambio:** `rf33b-int5-msaud`
- **Historia de usuario:** `HU-33B` — Exportación del reporte de impacto con sello institucional (`RF-33`)
- **Integrante:** 5 (`int5`)
- **Microservicio:** `ms-aud` (`MS-AUD` · `Ascenso.Auditoria`)

## Resumen de Actividades

1. **Dominio:** `FormatoExportacion`, `ExportacionReporteImpacto` y `ExportacionNoEncontradaException`.
2. **Aplicación:** `ExportarReporteImpactoCommand` y `ObtenerExportacionQuery`.
3. **Infraestructura:** `GeneradorDocumentoImpacto` (PDFsharp 6 y ClosedXML), fuente embebida, migración `ExportacionImpacto` con triggers.
4. **API:** exportación con cabeceras de verificación y consulta de constancia.
5. **Revisión visual:** se generó un PDF de muestra, se convirtió a imagen y se corrigió el título del pie de página.

## Validación Ejecutada (Salidas Reales)

```text
dotnet build Ascenso.Auditoria.sln -c Release --warnaserror  -> Build succeeded
dotnet format Ascenso.Auditoria.sln --verify-no-changes      -> exit 0
dotnet test Ascenso.Auditoria.sln
  Ascenso.Auditoria.Domain.Tests        122 correctas
  Ascenso.Auditoria.Application.Tests    44 correctas
  Ascenso.Auditoria.ArchitectureTests     9 correctas
  Ascenso.Auditoria.IntegrationTests     83 correctas
  Total: 258, fallidas: 0
openspec validate rf33b-int5-msaud --strict -> Change 'rf33b-int5-msaud' is valid
```
