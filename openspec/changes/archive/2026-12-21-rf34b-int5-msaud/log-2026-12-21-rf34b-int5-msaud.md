# Registro de Auditoría — Cambio: rf34b-int5-msaud

- **Fecha de ejecución:** 21 de diciembre de 2026 (UTC-4)
- **Cambio:** `rf34b-int5-msaud`
- **Historia de usuario:** `HU-34B` — Procesamiento de reportes en segundo plano (`RF-34`)
- **Integrante:** 5 (`int5`)
- **Microservicio:** `ms-aud` (`MS-AUD` · `Ascenso.Auditoria`)

## Resumen de Actividades

1. **Cortes precalculados:** `CorteReporteInstitucional` con vigencia, límite de cortes y semáforo de concurrencia.
2. **Segundo plano:** `ActualizadorCorteInstitucional` (`BackgroundService`).
3. **Conexión aislada:** `FabricaContextoReportes` (solo lectura, `statement_timeout`, pool propio).
4. **Configuración:** sección `Reporteria` y `ConnectionStrings:AuditoriaReportes` opcional.

## Validación Ejecutada (Salidas Reales)

```text
dotnet build Ascenso.Auditoria.sln -c Release --warnaserror  -> Build succeeded
dotnet format Ascenso.Auditoria.sln --verify-no-changes      -> exit 0
dotnet test Ascenso.Auditoria.sln
  Ascenso.Auditoria.Domain.Tests        90 correctas
  Ascenso.Auditoria.Application.Tests   33 correctas
  Ascenso.Auditoria.ArchitectureTests    9 correctas
  Ascenso.Auditoria.IntegrationTests    63 correctas
  Total: 195, fallidas: 0
openspec validate rf34b-int5-msaud --strict -> Change 'rf34b-int5-msaud' is valid
```
