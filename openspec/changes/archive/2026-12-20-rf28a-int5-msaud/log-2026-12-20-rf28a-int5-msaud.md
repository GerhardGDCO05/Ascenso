# Registro de Auditoría — Cambio: rf28a-int5-msaud

- **Fecha de ejecución:** 20 de diciembre de 2026 (UTC-4)
- **Cambio:** `rf28a-int5-msaud`
- **Historia de usuario:** `HU-28A` — Consulta personal del historial de beca (`RF-28`)
- **Integrante:** 5 (`int5`)
- **Microservicio:** `ms-aud` (`MS-AUD` · `Ascenso.Auditoria`)

## Resumen de Actividades

1. **Dominio:** `EventoHistorialBecario`, `HechoHistorialInvalidoException`, `IEventoHistorialBecarioRepository`.
2. **Aplicación:** `RegistrarHechoHistorialCommand`, `ObtenerMiHistorialQuery`, `IHistorialBecarioLectura`, `ValidacionPaginacion`.
3. **Infraestructura:** migración `HistorialBecario` con triggers, repositorio, lectura y `HechoHistorialBecarioConsumidor` enlazado a `Ascenso.Becas:HechoHistorialBecario`.
4. **API:** `GET /api/v1/historial/mi-historial` con el permiso PBAC `historial:leer_propio`.
5. **Documentación:** contrato consumido en `docs/contratos/ms-aud/eventos.md`.

## Validación Ejecutada (Salidas Reales)

```text
dotnet build Ascenso.Auditoria.sln -c Release --warnaserror  -> Build succeeded
dotnet format Ascenso.Auditoria.sln --verify-no-changes      -> exit 0
dotnet test Ascenso.Auditoria.sln
  Ascenso.Auditoria.Domain.Tests        65 correctas
  Ascenso.Auditoria.Application.Tests   20 correctas
  Ascenso.Auditoria.ArchitectureTests    9 correctas
  Ascenso.Auditoria.IntegrationTests    37 correctas
  Total: 131, fallidas: 0
openspec validate rf28a-int5-msaud --strict -> Change 'rf28a-int5-msaud' is valid
```
