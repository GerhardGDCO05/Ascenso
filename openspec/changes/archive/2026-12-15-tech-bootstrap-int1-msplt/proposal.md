# Propuesta: Fundación Arquitectónica de `MS-PLT` (`Ascenso.Plataforma` — Paso A)

## Why
El microservicio `MS-PLT` (`Ascenso.Plataforma`) es dueño del contexto transversal de Identidad/RBAC (`RF-37`), Calendario Académico (`RF-38`), Mensajería (`RF-32`), Comunicaciones (`RF-29`, `RF-30`, `RF-31`) y firma transaccional OTP, pero `Apps/services/ms-plt/` aún no existe en el repositorio. Establecer su esqueleto hexagonal en .NET 10, su *Shared Kernel* táctico de dominio, su base de persistencia PostgreSQL (esquema `plataforma`), seguridad JWT con permisos atómicos (`permissions`) + 2FA (`amr`/`acr`), mensajería MassTransit condicional y verificación automática en CI desbloquea la implementación ordenada de `RF-37` (HU 37.1) y las demás historias del microservicio.

## What Changes
- **Estructura y configuración (`Apps/services/ms-plt/`):**
  - Solución `Ascenso.Plataforma.sln` con configuración autocontenida (`Directory.Build.props`, `Directory.Packages.props`, `.editorconfig`, `packages.lock.json`) descubierta automáticamente por `.github/workflows/ci-cd.yml`.
- **Dominio (`Ascenso.Plataforma.Domain`) y pruebas (`Domain.Tests`, `ArchitectureTests`):**
  - *Shared Kernel* DDD en español sin setters públicos: `UuidV7`, `UsuarioSistema`, `DomainEvent`, `EventoDominio`, `EntidadAuditable`, `EntidadInmutable`, `AggregateRoot`, `DomainException`, `ExcepcionReglaNegocio`, `ExcepcionConflictoConcurrencia`, `SegundoFactorRequeridoException`, `PermisoDenegadoException`, `DependenciaNoDisponibleException`, `IUnitOfWork`.
  - Suite `Ascenso.Plataforma.ArchitectureTests` (NetArchTest) que valida dirección de dependencias, independencia de `Domain` y prohibición de setters públicos.
- **Aplicación (`Ascenso.Plataforma.Application`) y pruebas (`Application.Tests`):**
  - Contratos base: `IUsuarioActual`, `ExtensionesUsuarioActual`, `EventoIntegracion<T>` (DDD §6.1 sin PII), `IPublicadorAuditoria`, `IRegistradorFalloAuditoria`, registro FluentValidation y `DependencyInjection.AgregarAplicacionPlataforma`.
- **Infraestructura (`Ascenso.Plataforma.Infrastructure`):**
  - `PlataformaDbContext` (EF Core + Npgsql, esquema `plataforma`, `__ef_migrations_history`, traducción de `DbUpdateConcurrencyException` y `PostgresException 23505` a excepciones de dominio), `TimeProvider.System`, adaptadores de auditoría/mensajería con `MassTransit` condicional (`Mensajeria:Habilitada`) y pruebas reales contra PostgreSQL (`Testcontainers.PostgreSql`).
- **API (`Ascenso.Plataforma.Api`) y pruebas (`IntegrationTests`):**
  - `Program.cs`, middleware global de excepciones (`ProblemDetails` con extensión `codigo` y `ValidationProblemDetails`), autenticación JWT + helpers de autorización por permisos atómicos (`permissions`) y 2FA (`amr`/`acr`), endpoint `/health`, OpenAPI/Swagger en `Development`, `PlataformaWebApplicationFactory` con reloj determinista `FakeTimeProvider`, `EnsambladoApiTests` y `SwaggerApiTests`.

## Alcance
- Exclusivo a `Apps/services/ms-plt/` y `openspec/`. No modifica `ms-postulaciones`, `ms-prg`, `ms-becas`, `deploy/keycloak/ascenso-realm.json` ni `.github/workflows/ci-cd.yml`.
