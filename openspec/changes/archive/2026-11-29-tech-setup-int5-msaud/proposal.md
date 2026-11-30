# Proposal

## Why

El microservicio `MS-AUD` (`Ascenso.Auditoria`), responsable del Contexto Delimitado **BC-08 parcial** (_Reportería Institucional, Impacto a Donantes y Auditoría Transversal_) asignado al **Integrante 5 (`int5`)** (`RF-28`, `RF-33`, `RF-34`, `RF-35`, `RF-36`, además de alojar `RF-18`, `RF-23` y `RF-40` de otros integrantes), aún no cuenta con su especificación duradera (`openspec/specs/ms-aud/spec_aud.md`) ni con su solución .NET 10 bajo `Apps/services/ms-aud/`. Inicializar esta base arquitectónica hexagonal junto con su _Shared Kernel_ y pruebas de arquitectura es indispensable para habilitar el desarrollo aislado de `RegistroAuditoria` (cadena de hash inmutable), las proyecciones CQRS de reportería (`EventoHistorialBecario`, `ReporteConsolidadoInstitucional`, `BecaResumenAnonimizadoVista`, `IndicadorDireccion`) y los agregados `ConsentimientoDatosBecario`, `PlantillaExportacionAuditoria` y `ExportacionAuditoriaExterna`, así como para recibir los eventos de integración publicados por `MS-PLT`, `MS-PRG`, `MS-POS` y `MS-BEC`.

## What Changes

- **Especificación duradera del microservicio (`openspec/specs/ms-aud/spec_aud.md`):** Documentar el contexto, las invariantes y las reglas de negocio `RN-AUD-01` (inmutabilidad, justificación obligatoria y cadena SHA-256) y `RN-AUD-02` (anonimización de reportes a donantes), la estrategia de integración `C8` (eventos _fire-and-forget_ con _Idempotent Inbox_) y la clasificación de cierres de oferta de `DEC-03`.
- **Estructura Hexagonal en `Apps/services/ms-aud/`:** Crear la solución `Ascenso.Auditoria.sln` copiando y adaptando `.editorconfig`, `Directory.Build.props` y `Directory.Packages.props` desde `Apps/services/ms-prg/`, e incorporando:
  - 4 proyectos principales: `Ascenso.Auditoria.Domain`, `Ascenso.Auditoria.Application`, `Ascenso.Auditoria.Infrastructure` y `Ascenso.Auditoria.Api`.
  - 4 proyectos de pruebas en `tests/`: `Ascenso.Auditoria.Domain.Tests`, `Ascenso.Auditoria.Application.Tests`, `Ascenso.Auditoria.ArchitectureTests` y `Ascenso.Auditoria.IntegrationTests`.
- **Shared Kernel en `Ascenso.Auditoria.Domain/Comun/` y `Excepciones/`:** Implementar las abstracciones base en C# puro (`EntidadAuditable`, `EntidadInmutable`, `AggregateRoot`, `ValueObject`, `IDomainEvent`, `DomainEvent` / `EventoDominio`, `UuidV7`, `Result` y `DomainException`) respetando el encapsulamiento estricto y la nomenclatura DDD en español.
- **Pruebas de Arquitectura y del Shared Kernel:** Validar con `NetArchTest.Rules` y reflexión que `Ascenso.Auditoria.Domain` sea independiente de frameworks externos (EF Core, ASP.NET Core, MassTransit, Npgsql, Firebase, Keycloak), que las dependencias entre capas respeten la dirección hexagonal (`Api` → `Infrastructure`/`Application` → `Domain`) y que ninguna entidad mutable de `Domain` exponga setters públicos.
- **Bloqueo de paquetes y verificación de CI:** Generar los `packages.lock.json`, compilar sin advertencias (`TreatWarningsAsErrors=true`) y ejecutar `dotnet test` en verde.

**Fuera de alcance de este cambio:** Implementación de `RegistroAuditoria`, proyecciones de reportería, consumidores de RabbitMQ, `AuditoriaDbContext`, migraciones de EF Core y controladores REST, que se abordarán en los cambios de cada requerimiento funcional (comenzando por `rf35-int5-msaud`).

## Capabilities

### New Capabilities

- `ms-aud/fundacion-servicio`: Fundación arquitectónica hexagonal del microservicio `MS-AUD` (`Ascenso.Auditoria`), especificación duradera de dominio (`spec_aud.md`), _Shared Kernel_ táctico y suite de pruebas de arquitectura e independencia de dominio.

### Modified Capabilities

- Ninguna.

## Impact

- **Especificaciones OpenSpec:** Creación de `openspec/specs/ms-aud/spec_aud.md` y del delta `openspec/changes/tech-setup-int5-msaud/specs/ms-aud/fundacion-servicio/spec.md`.
- **Código nuevo:** Nueva carpeta `Apps/services/ms-aud/` con `Ascenso.Auditoria.sln`, 4 proyectos de código fuente y 4 proyectos de pruebas. No modifica ningún archivo de `ms-becas`, `ms-postulaciones` ni `ms-prg`.
- **CI/CD:** El pipeline `.github/workflows/ci-cd.yml` descubrirá automáticamente `Apps/services/ms-aud/Ascenso.Auditoria.sln` y ejecutará restore, build y test.
