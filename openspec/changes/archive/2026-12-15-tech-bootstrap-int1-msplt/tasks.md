# Tareas de Implementación: Fundación Arquitectónica de `MS-PLT` (`tech-bootstrap-int1-msplt`)

> **Regla operativa:** ejecutar estrictamente grupo por grupo. No tocar `ms-postulaciones`, `ms-prg`, `ms-becas`, `deploy/keycloak/ascenso-realm.json` ni `.github/workflows/ci-cd.yml`. Seguir `docs/est_ndar_de_testing_net_ddd_hexagonal .md` y `docs/organizacion_repositorio.md`.

---

## 1. Solución, configuración, Dominio base (`Shared Kernel`) y pruebas de Dominio/Arquitectura

- [x] 1.1 **Crear archivos de solución y configuración en `Apps/services/ms-plt/`:**
  - `Directory.Build.props` (`net10.0`, `TreatWarningsAsErrors=true`, `EnforceCodeStyleInBuild=true`, `RestorePackagesWithLockFile=true`, `GenerateDocumentationFile=true`, `NoWarn` `CS1591;NU1902;NU1903`).
  - `Directory.Packages.props` con versiones centrales alineadas a `ms-postulaciones` (EF Core 10.0.15, Npgsql 10.0.3, FluentValidation 12.2.0, MassTransit 8.5.12, Swashbuckle 10.3.1, xUnit 2.9.3, FluentAssertions 7.2.2, NSubstitute 6.2.0, NetArchTest.Rules 1.3.2, Testcontainers.PostgreSql 4.16.0, WireMock.Net 2.30.0).
  - `.editorconfig` (LF, UTF-8, file-scoped namespaces, `System` usings primero, campos privados `_camelCase`).
  - `Ascenso.Plataforma.sln` referenciando los 4 proyectos de `Ascenso.Plataforma.*` y los 4 proyectos de prueba en `tests/`.

- [x] 1.2 **Crear `Ascenso.Plataforma.Domain` (C# puro sin dependencias externas):**
  - `Comun/UuidV7.cs`, `Comun/UsuarioSistema.cs`, `Comun/DomainEvent.cs`, `Comun/EventoDominio.cs`, `Comun/EntidadAuditable.cs`, `Comun/EntidadInmutable.cs`, `Comun/AggregateRoot.cs`.
  - `Excepciones/DomainException.cs`, `Excepciones/ExcepcionReglaNegocio.cs`, `Excepciones/ExcepcionConflictoConcurrencia.cs`, `Excepciones/PermisoDenegadoException.cs`, `Excepciones/SegundoFactorRequeridoException.cs`, `Excepciones/DependenciaNoDisponibleException.cs`.
  - `Interfaces/IUnitOfWork.cs` (`GuardarCambiosAsync`, `EjecutarEnTransaccionAsync`).

- [x] 1.3 **Crear `tests/Ascenso.Plataforma.Domain.Tests/` y `tests/Ascenso.Plataforma.ArchitectureTests/`:**
  - `Domain.Tests/Comun/SharedKernelDominioTests.cs`: pruebas puras de `UuidV7`, `EntidadAuditable` (versión inicial 1, incremento en UTC), `EntidadInmutable`, `AggregateRoot` (registro y limpieza de eventos) y contratos HTTP/código de las excepciones base.
  - `ArchitectureTests/ReglasArquitecturaTests.cs`: verificar con `NetArchTest.Rules` independencia de `Domain` (sin EF Core, AspNetCore, MassTransit, Npgsql), dirección de dependencias (`Domain` → nada, `Application` → no `Infrastructure`/`Api`, `Infrastructure` → no `Api`) y cero setters públicos en `Domain`.

---

## 2. Capa de Aplicación base y pruebas unitarias

- [x] 2.1 **Crear `Ascenso.Plataforma.Application`:**
  - `Interfaces/IUsuarioActual.cs` y `Common/ExtensionesUsuarioActual.cs` (`ObtenerUsuarioIdRequerido()`).
  - `IntegracionEventos/EventoIntegracion.cs` (sobre común DDD §6.1 con `eventId`, `occurredAt`, `correlationId`, `producer`, `aggregateId`, `aggregateVersion`, `accionEsperada`, `payload`).
  - `Auditoria/Interfaces/IPublicadorAuditoria.cs` y `Auditoria/Interfaces/IRegistradorFalloAuditoria.cs`.
  - `DependencyInjection.cs` (`AgregarAplicacionPlataforma` registrando validadores de FluentValidation del ensamblado).

- [x] 2.2 **Crear `tests/Ascenso.Plataforma.Application.Tests/`:**
  - `Configuracion/InyeccionDependenciasTests.cs`: valida registro limpio de `AgregarAplicacionPlataforma`.
  - `Common/ExtensionesUsuarioActualTests.cs`: valida obtención de `UsuarioId` y rechazo cuando no está autenticado.
  - `IntegracionEventos/EventoIntegracionTests.cs`: valida serialización camelCase de `EventoIntegracion<T>` y omisión de `accionEsperada` nula.

---

## 3. Capa de Infraestructura base y pruebas reales contra PostgreSQL

- [x] 3.1 **Crear `Ascenso.Plataforma.Infrastructure`:**
  - `Persistence/PlataformaDbContext.cs` (esquema `"plataforma"`, `IUnitOfWork`, traducción de `DbUpdateConcurrencyException` → `ExcepcionConflictoConcurrencia` y `PostgresException 23505` → `ExcepcionReglaNegocio` `409 CONFLICTO_UNICIDAD`, aplica configuraciones del ensamblado).
  - `Adapters/Auditoria/PublicadorAuditoriaSinOperacion.cs` y `RegistradorFalloAuditoriaLogger.cs` (`LoggerMessage.Define`).
  - `DependencyInjection.cs` (`AgregarInfraestructuraPlataforma`: `TimeProvider.System`, registro opcional de `PlataformaDbContext` + `IUnitOfWork` si existe `ConnectionStrings:Plataforma`, `MassTransit` condicional cuando `Mensajeria:Habilitada == true`, y adaptadores de auditoría).

- [x] 3.2 **Crear base de `tests/Ascenso.Plataforma.IntegrationTests/` con fixture PostgreSQL:**
  - `Persistencia/PostgreSqlFixture.cs` (`Testcontainers.PostgreSql` con `postgres:17-alpine`, `ColeccionPostgreSql`) y `Persistencia/PlataformaDbContextPostgreSqlTests.cs` verificando conexión real, esquema por defecto `"plataforma"` y `GuardarCambiosAsync`/`EjecutarEnTransaccionAsync`.

---

## 4. Capa API, seguridad JWT/PBAC+2FA, Swagger, lock files y verificación CI integral

- [x] 4.1 **Crear `Ascenso.Plataforma.Api`:**
  - `appsettings.json`, `appsettings.Development.json`, `Properties/launchSettings.json`.
  - `Middlewares/ManejadorExcepcionesDominio.cs` (`ProblemDetails` con extensión `codigo` para `DomainException`, `ValidationProblemDetails` `400` para FluentValidation, `401` para `UnauthorizedAccessException`, `500` seguro para no controladas).
  - `Seguridad/OpcionesSeguridadPlataforma.cs` (`Validar2Fa`), `Seguridad/UsuarioActualJwt.cs` (`IUsuarioActual`), `Seguridad/VerificadorSegundoFactorJwt.cs` (`amr`/`acr`) y `Seguridad/PoliticasPermisosPlataforma.cs` (constantes de permisos en formato `recurso:accion` y helper `RequerirPermiso(...)` validando el claim `permissions`).
  - `Program.cs` (JWT Bearer condicional, autorización PBAC, Controllers, `SwaggerGen` en `Development`, `/health`, `AddExceptionHandler`, `public partial class Program;`).

- [x] 4.2 **Crear fábrica y pruebas HTTP/Swagger en `IntegrationTests`:**
  - `Compartido/PlataformaWebApplicationFactory.cs` (`FakeTimeProvider`, esquema `TestJwt` con headers `X-Test-Sub`, `X-Test-Rol`, `X-Test-Permission`, `X-Test-Scope`, `X-Test-Claim`, y dobles de infraestructura por defecto cuando no hay cadena PostgreSQL).
  - `EnsambladoApiTests.cs` (arranque sin cadena de conexión y `/health` → `200 OK`).
  - `Controllers/SwaggerApiTests.cs` (`/swagger/v1/swagger.json` → `200 OK` en `Development`).
  - `Middlewares/ManejadorExcepcionesDominioTests.cs` y `Seguridad/SeguridadPlataformaTests.cs`.

- [x] 4.3 **Generar `packages.lock.json` y ejecutar verificación CI completa:**
  - Ejecutar `dotnet restore Apps\services\ms-plt\Ascenso.Plataforma.sln --force-evaluate` para crear `packages.lock.json` en los 8 proyectos.
  - Ejecutar `dotnet restore Apps\services\ms-plt\Ascenso.Plataforma.sln --locked-mode`.
  - Ejecutar `dotnet format Apps\services\ms-plt\Ascenso.Plataforma.sln --no-restore` y verificar `dotnet format Apps\services\ms-plt\Ascenso.Plataforma.sln --verify-no-changes --no-restore`.
  - Ejecutar `dotnet build Apps\services\ms-plt\Ascenso.Plataforma.sln --no-restore --configuration Release --warnaserror`.
  - Ejecutar toda la suite en `Release --no-build` con `Mensajeria__Habilitada="false"` y Docker activo (`ArchitectureTests`, `Domain.Tests`, `Application.Tests`, `IntegrationTests`).
  - Validar `openspec validate tech-bootstrap-int1-msplt --strict` y `git diff --check`.
