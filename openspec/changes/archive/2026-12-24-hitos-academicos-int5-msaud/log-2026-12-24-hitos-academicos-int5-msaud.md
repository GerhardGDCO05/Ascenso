# Registro de Auditoría — Cambio: hitos-academicos-int5-msaud

- **Fecha de ejecución:** 24 de diciembre de 2026 (UTC-4)
- **Cambio:** `hitos-academicos-int5-msaud`
- **Requisito:** `RF-28` — Historial completo y consolidado del becario (seguimiento académico)
- **Integrante:** 5 (`int5`)
- **Microservicio:** `ms-aud` (`MS-AUD` · `Ascenso.Auditoria`)

## Resumen de Actividades

1. **Análisis:** la revisión de integración del equipo detectó que `MS-BEC` publica los eventos académicos sin consumidor. Para `RF-28`, `MS-AUD` los proyecta como hitos informativos.
2. **Estructura:** adaptadores de `MS-AUD` movidos a `Infrastructure/Adapters`, igual que los demás microservicios.
3. **Dominio y aplicación:** `HitosSeguimientoAcademico` y `RegistrarHitoAcademicoCommand`.
4. **Infraestructura:** contratos locales de los tres hitos y `SeguimientoAcademicoConsumidor` en `ms-aud.seguimiento-academico`.
5. **Documentación:** `docs/contratos/ms-aud/eventos.md`.

## Validación Ejecutada (Salidas Reales)

```text
dotnet build Ascenso.Auditoria.sln -c Release --warnaserror  -> Build succeeded
dotnet format --verify-no-changes                           -> exit 0
Ascenso.Auditoria.Domain.Tests                              -> Passed: 139
Ascenso.Auditoria.Application.Tests                         -> Passed: 66
Ascenso.Auditoria.ArchitectureTests                         -> Passed: 9
Ascenso.Auditoria.IntegrationTests (PostgreSQL 17)          -> Passed: 122
openspec validate hitos-academicos-int5-msaud --strict      -> valid
```
