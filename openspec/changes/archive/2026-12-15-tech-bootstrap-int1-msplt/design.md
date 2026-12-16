# Diseño Técnico: Fundación Arquitectónica de `MS-PLT` (`Ascenso.Plataforma`)

## 1. Estructura Hexagonal Autocontenida (`Apps/services/ms-plt/`)
```text
Apps/services/ms-plt/
├── Ascenso.Plataforma.sln
├── Directory.Build.props            # net10.0, TreatWarningsAsErrors, EnforceCodeStyleInBuild, RestorePackagesWithLockFile
├── Directory.Packages.props         # Versiones centrales alineadas con ms-postulaciones
├── .editorconfig                    # LF, file-scoped namespaces, System usings first, _camelCase readonly
├── Ascenso.Plataforma.Domain/       # C# puro, sin dependencias NuGet externas
├── Ascenso.Plataforma.Application/  # FluentValidation + DI + contratos de integración/auditoría
├── Ascenso.Plataforma.Infrastructure/ # EF Core Npgsql (esquema "plataforma"), MassTransit condicional
├── Ascenso.Plataforma.Api/          # Minimal Program.cs, JWT/PBAC+2FA, ProblemDetails, Swagger, /health
└── tests/
    ├── Ascenso.Plataforma.ArchitectureTests/
    ├── Ascenso.Plataforma.Domain.Tests/
    ├── Ascenso.Plataforma.Application.Tests/
    └── Ascenso.Plataforma.IntegrationTests/
```

## 2. Shared Kernel Táctico de Dominio
- `UuidV7.Nuevo(DateTimeOffset? marcaTiempoUtc = null)` basado en `Guid.CreateVersion7(...)`.
- `EntidadAuditable`: `Guid Id`, `DateTimeOffset FechaCreacion`, `Guid UsuarioCreacionId`, `DateTimeOffset? FechaModificacion`, `Guid? UsuarioModificacionId`, `int Version` (token de concurrencia optimista). Mutación exclusiva vía `protected void ActualizarAuditoria(Guid usuarioId, DateTimeOffset fechaUtc)` que incrementa `Version`.
- `EntidadInmutable`: entidad *append-only* (`Id`, `FechaCreacion`, `UsuarioAutorId`, `CorrelacionId`), sin `Version` ni `ActualizarAuditoria`.
- `AggregateRoot : EntidadAuditable`: acumula `_eventosDominio` (`IReadOnlyCollection<DomainEvent>`), `RegistrarEventoDominio(...)` y `LimpiarEventosDominio()`.
- Excepciones base: `DomainException` (`Codigo`, `EstadoHttp`), `ExcepcionReglaNegocio`, `ExcepcionConflictoConcurrencia` (`409 CONCURRENCY_CONFLICT`), `PermisoDenegadoException` (`403 PERMISO_DENEGADO`), `SegundoFactorRequeridoException` (`401 SEGUNDO_FACTOR_REQUERIDO`), `DependenciaNoDisponibleException` (`503 DEPENDENCIA_NO_DISPONIBLE`).
- Cero setters públicos en `Ascenso.Plataforma.Domain`, verificado por `ArchitectureTests`.

## 3. Persistencia, Mensajería y Seguridad PBAC + 2FA
- **PostgreSQL (`PlataformaDbContext`):** esquema por defecto `"plataforma"`, historial `__ef_migrations_history` dentro del esquema `"plataforma"`, `IUnitOfWork` con `GuardarCambiosAsync` y `EjecutarEnTransaccionAsync`, traducción de `DbUpdateConcurrencyException` → `ExcepcionConflictoConcurrencia` (`409`) y `PostgresException` (`23505`) → `ExcepcionReglaNegocio` (`409 CONFLICTO_UNICIDAD`).
- **Mensajería (`Mensajeria:Habilitada`):** cuando es `false` (por defecto en pruebas/CI sin broker), registra adaptadores `SinOperacion` con `LoggerMessage.Define`; cuando es `true`, registra MassTransit + RabbitMQ.
- **Seguridad PBAC (`permissions`) + 2FA (`amr`/`acr`):**
  - `JwtBearer` lee `roles` y `permissions` del JWT (conforme a `docs/est_ndar_de_permisos_y_realm.md`).
  - Helper reutilizable `AutorizacionPlataforma` / `PoliticasPermisosPlataforma` valida claims de permiso atómico `permissions` (formato `recurso:accion`, sin quemar nombres de rol) y valida segundo factor activo en claims `amr` (`otp`, `totp`, `mfa`) o `acr` (`2fa`, `aal2`, `urn:ascenso:loa:2fa`) de forma configurable (`Seguridad:Validar2Fa`).
- **Fábrica de pruebas de integración (`PlataformaWebApplicationFactory`):**
  - Reloj determinista `FakeTimeProvider` (nunca `DateTimeOffset.UtcNow`).
  - Esquema `TestJwt` soportando headers `X-Test-Sub`, `X-Test-Rol`, `X-Test-Permission`, `X-Test-Scope`, `X-Test-Claim`.
  - Dobles de infraestructura registrados por defecto cuando no se pasa cadena de conexión PostgreSQL.
