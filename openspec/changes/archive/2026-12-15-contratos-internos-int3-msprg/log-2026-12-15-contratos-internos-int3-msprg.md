# Bitácora de Cierre — `contratos-internos-int3-msprg`

- **Fecha:** 2026-12-15
- **Rama:** `feature/ms-prg-contratos-internos`
- **Responsable:** Integrante 3 (`int3`) — `MS-PRG`

## Resumen de implementación y verificación
- **Contratos internos implementados:**
  - `ProgramasInternosController` (`internal/v1/programas`): `condiciones`, `disponibilidad`, `reservas` (atómica `C2` vía `ExecuteUpdateAsync`), `confirmar`, `activar` (`CONFIRMADA -> ACTIVADA` sin doble descuento) y `liberar` con idempotencia real persistida por `Idempotency-Key` (`programas.idempotencia_operaciones`).
  - `UniversidadesInternasController` (`internal/v1/universidades`): `activas` y `validar` (DTO 1:1 con `CatalogoAcademicoClient.cs`).
- **Seguridad PBAC y Keycloak:** Extensión de `ProveedorPoliticasPermiso` y `ManejadorResultadoAutorizacionConvocatorias` para `programas:*` y `universidades:*`; incorporación de `universidades:leer` en `deploy/keycloak/ascenso-realm.json`.
- **Persistencia EF Core:** Migración `20261215190219_ContratosInternosIdempotenciaYActivacionReservas` aplicada y verificada contra PostgreSQL 16 real.
- **Verificación en `Release`:**
  - `dotnet restore --locked-mode`: OK (`0` errores).
  - `dotnet build -c Release --no-restore --warnaserror`: OK (`0` advertencias, `0` errores).
  - `dotnet format --verify-no-changes --no-restore`: OK (`0` cambios).
  - `Domain.Tests`: `102/102` | `Application.Tests`: `67/67` | `ArchitectureTests`: `9/9` | `IntegrationTests` (con Testcontainers PostgreSQL): `79/79`.
