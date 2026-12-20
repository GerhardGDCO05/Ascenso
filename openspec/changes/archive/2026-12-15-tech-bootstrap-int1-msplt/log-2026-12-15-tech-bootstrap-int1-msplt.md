# Bitácora: `tech-bootstrap-int1-msplt` (Fundación Arquitectónica de `MS-PLT` — `Ascenso.Plataforma`)

- **Fecha:** 2026-12-15
- **Rama:** `feature/tech-bootstrap-msplt` (base: `origin/develop` `2b153ea`)
- **Microservicio:** `ms-plt` (`Ascenso.Plataforma`)
- **Alcance:** Paso A previo a `RF-37` (HU 37.1), `RF-38` y `RF-32`

## Resumen de implementación
1. **Solución y Dominio base (`Shared Kernel`):**
   - Creados `Apps/services/ms-plt/Ascenso.Plataforma.sln`, `Directory.Build.props`, `Directory.Packages.props`, `.editorconfig` y `packages.lock.json` para los 8 proyectos.
   - Implementado `Ascenso.Plataforma.Domain` en C# puro sin setters públicos: `UuidV7`, `UsuarioSistema`, `IDomainEvent`, `DomainEvent`, `EventoDominio`, `ValueObject`, `EntidadAuditable`, `EntidadInmutable`, `AggregateRoot`, `IUnitOfWork` y excepciones base (`DomainException`, `ExcepcionReglaNegocio`, `ExcepcionConflictoConcurrencia`, `PermisoDenegadoException`, `SegundoFactorRequeridoException`, `NoAutenticadoException`, `DependenciaNoDisponibleException`).
2. **Aplicación base:**
   - Implementado `Ascenso.Plataforma.Application` con `IUsuarioActual`, `ExtensionesUsuarioActual`, `EventoIntegracion<T>` (DDD §6.1), `EventoAuditoriaPlataforma`, `IPublicadorAuditoria`, `IRegistradorFalloAuditoria` y `AgregarAplicacionPlataforma`.
3. **Infraestructura base:**
   - Implementado `Ascenso.Plataforma.Infrastructure` con `PlataformaDbContext` (esquema `"plataforma"`, historial `__ef_migrations_history`, `IUnitOfWork`), `TraductorExcepcionesPersistencia` (`409` concurrencia/unicidad), `OpcionesMensajeria` (MassTransit condicional) y adaptadores de auditoría.
4. **API, Seguridad PBAC+2FA y Verificación CI:**
   - Implementado `Ascenso.Plataforma.Api` (`Program.cs`, `ManejadorExcepcionesDominio`, `UsuarioActualJwt`, `OpcionesSeguridadPlataforma`, `VerificadorSegundoFactorJwt` para `amr`/`acr`, `PoliticasPermisosPlataforma` para claims `permissions`, Swagger en `Development` y `/health`).
   - Verificado con los 5 pasos exactos de `.github/workflows/ci-cd.yml`: `dotnet restore --locked-mode`, `dotnet build --no-restore --configuration Release --warnaserror` (0 advertencias, 0 errores), `dotnet format --verify-no-changes --no-restore`, `39/39` pruebas superadas (`5` Domain, `5` Application, `11` Architecture, `18` Integration con PostgreSQL 17 real) y `openspec validate tech-bootstrap-int1-msplt --strict` válido.
