# Registro de Auditoría — Cambio: rf40-int2-msaud

- **Fecha de ejecución:** 25 de diciembre de 2026 (UTC-4)
- **Cambio:** `rf40-int2-msaud`
- **Historia de usuario:** `HU 40.1` — Panel de indicadores para dirección en tiempo real (`RF-40`, alcance Backend)
- **Integrante:** 2 (`int2`)
- **Microservicio:** `ms-aud` (`MS-AUD` · `Ascenso.Auditoria`)

## Resumen de Actividades

1. **Dominio puro (`Ascenso.Auditoria.Domain`):** `IndicadorDireccion`, `IndicadorDireccionPresupuesto`, `EstadoBecaIndicador`, `EstadoPostulacionIndicador`, `EventoProcesadoIndicador`, `IndicadorDireccionInvalidoException` y `IIndicadoresDireccionRepository`, sin `public set`/`public init`, cumpliendo `DomainIndependenceTests`, `DEC-03` y `RN-AUD-02`.
2. **Aplicación CQRS-Lite (`Ascenso.Auditoria.Application`):** `ProyectarEventoIndicadorDireccionCommandHandler` (inbox idempotente `C8`, respaldo `IContextoBecaHistorial` + relectura tras lock + `ContextoBecaNoDisponibleException`, difusión post-commit best-effort), `ObtenerIndicadoresDireccionQueryHandler` (validación ISO 4217 -> `400` RFC 7807) y contrato `PanelIndicadoresDireccionDto`.
3. **Infraestructura (`Ascenso.Auditoria.Infrastructure`):** 5 configuraciones Fluent API, 1 migración EF Core nueva (`20261225190555_IndicadoresDireccion`), `IndicadoresDireccionRepository` (`ON CONFLICT DO NOTHING` + `pg_advisory_xact_lock`), `IndicadoresDireccionLectura` (exclusivamente vía `FabricaContextoReportes`), `NotificadorIndicadoresDireccionNoOp` (`TryAddSingleton`), `IndicadoresDireccionConsumidor` y cola dedicada `ms-aud.indicadores-direccion` con 5 bindings.
4. **API y Tiempo Real (`Ascenso.Auditoria.Api`):** política `PoliticaIndicadoresDireccion` (`reportes:leer_institucional` + `Requiere2FARequirement`, `RN-PLT-01`), `OnMessageReceived` solo bajo `/hubs/`, `IndicadoresDireccionController` (`GET /api/v1/indicadores/direccion`), `IndicadoresDireccionHub` (`/hubs/indicadores-direccion`), `NotificadorIndicadoresDireccionSignalR` (`IndicadoresDireccionActualizados`) y política CORS `"Frontend"` pre-auth.
5. **Auditoría `ascenso-code-review` y ajustes quirúrgicos:** descarte temprano de `ReporteAcademico(EntregaTardia: false)`, relectura post-lock en `ResolverEstadoBecaConRespaldoAsync`, incorporación de `OFERTA_RECHAZADA`/`OFERTA_EXPIRADA`/`OFERTA_ANULADA` en `EsEstadoTerminal` y separación limpia de pruebas + orden inverso `ACTIVA -> BECA_ACTIVADA`.

## Validación Ejecutada (Salidas Reales)

```text
dotnet restore Apps/services/ms-aud/Ascenso.Auditoria.sln --locked-mode                    -> exit 0
dotnet build Apps/services/ms-aud/Ascenso.Auditoria.sln -c Release --no-restore --warnaserror -> 0 Advertencia(s), 0 Errores
dotnet test Apps/services/ms-aud/Ascenso.Auditoria.sln -c Release --no-build
  Ascenso.Auditoria.ArchitectureTests     9/9
  Ascenso.Auditoria.Domain.Tests        185/185
  Ascenso.Auditoria.Application.Tests    86/86
  Ascenso.Auditoria.IntegrationTests    140/140 (Testcontainers PostgreSQL real)
  Total: 420 superadas, 0 fallidas, 0 omitidas
coverlet.collector (módulos RF-40, excl. Migrations/ y Program.cs)                         -> 96,36% (1244/1291 líneas)
dotnet format Apps/services/ms-aud/Ascenso.Auditoria.sln --verify-no-changes --no-restore --include <rutas> -> exit 0
dotnet ef migrations has-pending-model-changes                                             -> No changes have been made to the model since the last migration.
```
