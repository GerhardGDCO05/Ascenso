# Registro de Auditoría — Cambio: rf35b-int5-msaud

- **Fecha de ejecución:** 20 de diciembre de 2026 (UTC-4)
- **Cambio:** `rf35b-int5-msaud`
- **Historia de usuario:** `HU-35B` — Búsqueda y auditoría de la bitácora por la Dirección (`RF-35`, *Debe tener*)
- **Integrante:** 5 (`int5`)
- **Microservicio:** `ms-aud` (`MS-AUD` · `Ascenso.Auditoria`)

## Resumen de Actividades

1. **Dominio:** `VerificadorCadenaAuditoria` y `CodigoTipoAccionAuditoria`.
2. **Aplicación:** `ObtenerRegistrosAuditoriaQuery`, `VerificarIntegridadCadenaQuery`, puerto `IRegistroAuditoriaLectura`, `PaginaResultado<T>` y `ConsultaInvalidaException`.
3. **Infraestructura:** `RegistroAuditoriaLectura` (consultas sin seguimiento ordenadas por `secuencia`).
4. **API:** `AuditoriaController` con `GET /api/v1/auditoria/registros` y `GET /api/v1/auditoria/integridad`, JWT de Keycloak, política PBAC `auditoria:leer` y `ProblemDetails`.
5. **Ramas:** se mezcló `origin/develop` en `feature/tech-setup-ms-aud` y `feature/hu-35a-registro-inmutable` (conflicto en `docs/organizacion_repositorio.md` resuelto conservando el formato de `develop`) y las pruebas de integración pasaron a PostgreSQL 17 según el estándar del equipo.

## Decisiones Aplicadas

- Autorización PBAC con `auditoria:leer` (catálogo oficial) en lugar de nombres de rol fijos.
- Puerto de lectura separado del de escritura (CQRS-Lite).
- La verificación recorre la cadena en tramos de 500 registros.

## Validación Ejecutada (Salidas Reales)

```text
dotnet build Ascenso.Auditoria.sln -c Release --warnaserror  -> Build succeeded
dotnet format Ascenso.Auditoria.sln --verify-no-changes      -> exit 0
dotnet test Ascenso.Auditoria.sln
  Ascenso.Auditoria.Domain.Tests        51 correctas
  Ascenso.Auditoria.Application.Tests   12 correctas
  Ascenso.Auditoria.ArchitectureTests    9 correctas
  Ascenso.Auditoria.IntegrationTests    25 correctas
  Total: 97, fallidas: 0
openspec validate rf35b-int5-msaud --strict -> Change 'rf35b-int5-msaud' is valid
```
