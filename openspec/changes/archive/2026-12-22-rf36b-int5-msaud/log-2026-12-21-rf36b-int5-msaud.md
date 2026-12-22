# Registro de Auditoría — Cambio: rf36b-int5-msaud

- **Fecha de ejecución:** 21 de diciembre de 2026 (UTC-4)
- **Cambio:** `rf36b-int5-msaud`
- **Historia de usuario:** `HU-36B` — Paquete descargable para auditorías externas (`RF-36`)
- **Integrante:** 5 (`int5`)
- **Microservicio:** `ms-aud` (`MS-AUD` · `Ascenso.Auditoria`)

## Resumen de Actividades

1. **Dominio:** objetos de valor del paquete, `ConsolidadorPaqueteAuditoria` y `ExportacionAuditoriaExterna`.
2. **Aplicación:** `GenerarPaqueteAuditoriaCommand` y `ObtenerPaqueteAuditoriaQuery`.
3. **Infraestructura:** `PaqueteAuditoriaLectura`, `GeneradorPaqueteAuditoria`, `LienzoPdf` y migración `PaquetesAuditoriaExterna` con triggers.
4. **API:** `PaquetesAuditoriaController`.
5. **Hallazgo corregido:** al repetir las pruebas, dos fallaron de forma intermitente porque la fuente del PDF solo se registraba en el generador de `HU-33B`. El registro se movió a `LienzoPdf` y la suite se ejecutó dos veces en verde.
6. **Revisión visual:** se generó un paquete de muestra y se revisó el resumen PDF como imagen.

## Validación Ejecutada (Salidas Reales)

```text
dotnet build Ascenso.Auditoria.sln -c Release --warnaserror  -> Build succeeded
dotnet format Ascenso.Auditoria.sln --verify-no-changes      -> exit 0
dotnet test Ascenso.Auditoria.sln (dos ejecuciones)
  Ascenso.Auditoria.Domain.Tests        139 correctas
  Ascenso.Auditoria.Application.Tests    54 correctas
  Ascenso.Auditoria.ArchitectureTests     9 correctas
  Ascenso.Auditoria.IntegrationTests    108 correctas
  Total: 310, fallidas: 0
openspec validate rf36b-int5-msaud --strict -> Change 'rf36b-int5-msaud' is valid
```
