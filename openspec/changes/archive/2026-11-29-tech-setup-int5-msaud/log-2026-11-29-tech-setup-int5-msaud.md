# Registro de Auditoría — Cambio: tech-setup-int5-msaud

- **Fecha de ejecución:** 29 de noviembre de 2026 (UTC-4)
- **Cambio:** `tech-setup-int5-msaud`
- **Tipo:** `tech` (inicialización de microservicio, especificación duradera, Shared Kernel y pruebas de arquitectura)
- **Integrante:** 5 (`int5`)
- **Microservicio:** `ms-aud` (`MS-AUD` · `Ascenso.Auditoria`)
- **SDK .NET:** `10.0.404` (`global.json`: `10.0.403`, `rollForward: latestPatch`)

## Resumen de Actividades

1. **Propuesta OpenSpec:** Se crearon `proposal.md`, `design.md`, `tasks.md` y el delta `specs/ms-aud/fundacion-servicio/spec.md`, validados con `openspec validate tech-setup-int5-msaud --strict`.

2. **Especificación duradera y documentación:**
   - Se creó `openspec/specs/ms-aud/spec_aud.md` con el contexto de `BC-08` (parcial), las invariantes globales y las reglas `RN-AUD-01`, `RN-AUD-02`, `C8`, `DEC-03` y `DEC-08`, cubriendo `RegistroAuditoria`, `RegistroAccesoConsulta`, `EventoHistorialBecario`, `ReporteConsolidadoInstitucional`, `ReporteFinancieroPrograma`, `IndicadorDireccion`, `ReporteImpactoDonante`, `BecaResumenAnonimizadoVista`, `ConsentimientoDatosBecario`, `PlantillaExportacionAuditoria` y `ExportacionAuditoriaExterna`.
   - Se actualizó `docs/organizacion_repositorio.md` (sección 2) reflejando el estado activo de `ms-aud`.

3. **Estructura Hexagonal en `Apps/services/ms-aud/`:**
   - Se copiaron `.editorconfig`, `Directory.Build.props` y `Directory.Packages.props` desde `ms-prg`.
   - Se creó `Ascenso.Auditoria.sln` con los 4 proyectos principales (`Domain`, `Application`, `Infrastructure`, `Api`) y los 4 proyectos de prueba en `tests/` (`Domain.Tests`, `Application.Tests`, `ArchitectureTests`, `IntegrationTests`).
   - `Ascenso.Auditoria.Api` expone `GET /health` y OpenAPI en desarrollo.

4. **Shared Kernel y Pruebas:**
   - Se reutilizó el _Shared Kernel_ de `ms-prg` adaptando el espacio de nombres a `Ascenso.Auditoria.Domain` (`Comun/` y `Excepciones/DomainException.cs`), según la decisión 4 de `design.md`.
   - Pruebas: 20 del _Shared Kernel_ (`Domain.Tests`), 9 de arquitectura con `NetArchTest.Rules` y reflexión (`ArchitectureTests`) y 2 pruebas humo de ensamblado (`Application.Tests` e `IntegrationTests`).

## Decisiones Aplicadas

- Paquetes de infraestructura (EF Core, Npgsql, MassTransit, Testcontainers) diferidos al cambio `rf35-int5-msaud`, para mantener este cambio pequeño y verificable.
- El CI detectó un incumplimiento de formato (`FINALNEWLINE` en `Program.cs`); se corrigió con `dotnet format` y se incorporó `dotnet format --verify-no-changes` a la verificación local previa a cada push.
- Se revirtió un `packages.lock.json` de `ms-becas` modificado accidentalmente por la restauración automática del IDE, para no alterar el código de otro microservicio.

## Validación Ejecutada (Salidas Reales)

### 1. Listado de proyectos (`dotnet sln list`)

```text
Ascenso.Auditoria.Api\Ascenso.Auditoria.Api.csproj
Ascenso.Auditoria.Application\Ascenso.Auditoria.Application.csproj
Ascenso.Auditoria.Domain\Ascenso.Auditoria.Domain.csproj
Ascenso.Auditoria.Infrastructure\Ascenso.Auditoria.Infrastructure.csproj
tests\Ascenso.Auditoria.Application.Tests\Ascenso.Auditoria.Application.Tests.csproj
tests\Ascenso.Auditoria.ArchitectureTests\Ascenso.Auditoria.ArchitectureTests.csproj
tests\Ascenso.Auditoria.Domain.Tests\Ascenso.Auditoria.Domain.Tests.csproj
tests\Ascenso.Auditoria.IntegrationTests\Ascenso.Auditoria.IntegrationTests.csproj
```

### 2. Restauración bloqueada (`dotnet restore --locked-mode`)

```text
Exit code 0. Los 8 proyectos restaurados en modo bloqueado.
```

### 3. Formato (`dotnet format --verify-no-changes`)

```text
Sin cambios pendientes (exit code 0).
```

### 4. Compilación en Release (`dotnet build --configuration Release --no-restore`)

```text
Build succeeded in 8.3s
```

### 5. Pruebas en Release (`dotnet test --configuration Release --no-build`)

```text
Ascenso.Auditoria.Application.Tests test net10.0 succeeded
Ascenso.Auditoria.Domain.Tests test net10.0 succeeded
Ascenso.Auditoria.IntegrationTests test net10.0 succeeded
Ascenso.Auditoria.ArchitectureTests test net10.0 succeeded

Test summary: total: 31, failed: 0, succeeded: 31, skipped: 0, duration: 5.1s
```

### 6. Validación OpenSpec

```text
openspec validate tech-setup-int5-msaud --strict
Change 'tech-setup-int5-msaud' is valid
```

### 7. Integración continua

```text
GitHub Actions (CI - Microservicios Ascenso) en feature/tech-setup-ms-aud: todos los checks en verde.
```
