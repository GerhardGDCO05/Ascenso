# Registro de Auditoría — Cambio: rf27-int5-msaud

- **Fecha de ejecución:** 22 de diciembre de 2026 (UTC-4)
- **Cambio:** `rf27-int5-msaud`
- **Requisito:** `RF-27` — Solicitud de pausa o aplazamiento (aporte de `MS-AUD`)
- **Integrante:** 5 (`int5`)
- **Microservicio:** `ms-aud` (`MS-AUD` · `Ascenso.Auditoria`)

## Resumen de Actividades

1. **Análisis:** el DDD ubica la lógica de `RF-27` en `MS-BEC` (ya implementada allí). El aporte de `MS-AUD` es asociar los hitos de pausa al historial del becario (`docs/contratos/ms-bec/eventos.md`).
2. **Dominio:** `HitosPausaBeca` y `ContextoBecaNoDisponibleException`.
3. **Aplicación:** `IContextoBecaHistorial` y `RegistrarHitoPausaCommand`.
4. **Infraestructura:** `ContextoBecaHistorialLectura`, contratos locales de los tres hitos y `PausaBecaConsumidor` en `ms-aud.pausas-beca`.
5. **Documentación:** `docs/contratos/ms-aud/eventos.md`.

## Validación Ejecutada (Salidas Reales)

```text
dotnet build Ascenso.Auditoria.sln -c Release --warnaserror  -> Build succeeded
dotnet format --verify-no-changes                           -> exit 0
Ascenso.Auditoria.Domain.Tests                              -> Passed: 139
Ascenso.Auditoria.Application.Tests                         -> Passed: 58
Ascenso.Auditoria.ArchitectureTests                         -> Passed: 9
Ascenso.Auditoria.IntegrationTests (PostgreSQL 17)          -> Passed: 116
openspec validate rf27-int5-msaud --strict                  -> valid
```
