# Tasks

## 1. Especificación Duradera del Microservicio MS-AUD

- [x] 1.1 Crear `openspec/specs/ms-aud/spec_aud.md` con el contexto, las invariantes globales y las reglas de `RegistroAuditoria` y `RegistroAccesoConsulta` (`RN-AUD-01`), `EventoHistorialBecario`, las proyecciones de reportería (`ReporteConsolidadoInstitucional`, `ReporteFinancieroPrograma`, `IndicadorDireccion`), `ReporteImpactoDonante` y `ConsentimientoDatosBecario` (`RN-AUD-02`), `PlantillaExportacionAuditoria` y `ExportacionAuditoriaExterna`, y la integración por eventos (`C8`, `DEC-03`), verificando que respete la terminología del glosario DDD en español.
- [x] 1.2 Actualizar `docs/organizacion_repositorio.md` (sección 2) para reflejar que `openspec/specs/ms-aud/spec_aud.md` y `Apps/services/ms-aud/` están activos, verificando la consistencia de las rutas documentadas.

## 2. Estructura Hexagonal y Configuración de Solución en `Apps/services/ms-aud/`

- [x] 2.1 Crear el directorio `Apps/services/ms-aud/` y copiar `.editorconfig`, `Directory.Build.props` (`net10.0`, `TreatWarningsAsErrors=true`, `RestorePackagesWithLockFile=true`) y `Directory.Packages.props` desde `Apps/services/ms-prg/`, verificando que los tres archivos existan en la raíz del microservicio.
- [x] 2.2 Crear la solución `Apps/services/ms-aud/Ascenso.Auditoria.sln` y los 4 proyectos de las capas hexagonales (`Ascenso.Auditoria.Domain`, `Ascenso.Auditoria.Application`, `Ascenso.Auditoria.Infrastructure`, `Ascenso.Auditoria.Api`) con sus referencias estrictas hacia adentro (`Api` → `Infrastructure`/`Application` → `Domain`), verificando que la solución compile.
- [x] 2.3 Crear en `Apps/services/ms-aud/tests/` los 4 proyectos de pruebas (`Ascenso.Auditoria.Domain.Tests`, `Ascenso.Auditoria.Application.Tests`, `Ascenso.Auditoria.ArchitectureTests`, `Ascenso.Auditoria.IntegrationTests`), registrarlos en `Ascenso.Auditoria.sln` y verificar con `dotnet sln Apps/services/ms-aud/Ascenso.Auditoria.sln list` que los 8 proyectos estén registrados.

## 3. Shared Kernel en `Domain/Comun/` y Pruebas de Arquitectura

- [x] 3.1 Implementar el _Shared Kernel_ en `Ascenso.Auditoria.Domain/Comun/` y `Ascenso.Auditoria.Domain/Excepciones/` (`EntidadAuditable`, `EntidadInmutable`, `AggregateRoot`, `ValueObject`, `IDomainEvent`, `DomainEvent`, `EventoDominio`, `UuidV7`, `Result` y `DomainException`) y verificar su comportamiento con pruebas unitarias en `Ascenso.Auditoria.Domain.Tests`.
- [x] 3.2 Implementar en `Ascenso.Auditoria.ArchitectureTests/Arquitectura/` las pruebas `DependenciasEntreCapasTests.cs` y `DomainIndependenceTests.cs` que validen: (a) que `Ascenso.Auditoria.Domain` no tenga dependencias externas (`EntityFrameworkCore`, `AspNetCore`, `MassTransit`, `Npgsql`, `Firebase`, `Keycloak`), (b) la dirección de dependencias entre `Domain`, `Application`, `Infrastructure` y `Api`, y (c) que ninguna entidad de `Domain` tenga setters públicos; verificar que pasen en verde.
- [x] 3.3 Agregar las pruebas humo de ensamblado en `Ascenso.Auditoria.Application.Tests` (`EnsambladoAplicacionTests.cs`) y `Ascenso.Auditoria.IntegrationTests` (`EnsambladoApiTests.cs`) y verificar que ambos proyectos ejecuten sus pruebas en verde.

## 4. Bloqueo de Paquetes, Verificación Integral y Bitácora OpenSpec

- [ ] 4.1 Ejecutar `dotnet restore Apps/services/ms-aud/Ascenso.Auditoria.sln` para generar los `packages.lock.json` de los 8 proyectos y verificar que `dotnet restore Apps/services/ms-aud/Ascenso.Auditoria.sln --locked-mode` finalice con código `0`.
- [ ] 4.2 Ejecutar `dotnet build Apps/services/ms-aud/Ascenso.Auditoria.sln --configuration Release --no-restore` y `dotnet test Apps/services/ms-aud/Ascenso.Auditoria.sln --configuration Release --no-build`, verificando `0` advertencias, `0` errores y el 100 % de las pruebas en verde.
- [ ] 4.3 Crear la bitácora `openspec/changes/tech-setup-int5-msaud/log-2026-11-30-tech-setup-int5-msaud.md` documentando el resumen de actividades, las decisiones aplicadas y las salidas de validación (`dotnet restore`, `dotnet build`, `dotnet test` y `openspec validate tech-setup-int5-msaud --strict`).

## Workflow follow-up

- Archivar el cambio con `openspec archive tech-setup-int5-msaud` una vez completadas todas las tareas `[x]` y verificada la bitácora.
