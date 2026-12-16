# ms-plt/fundacion-servicio Specification

## Purpose
TBD - created by archiving change tech-bootstrap-int1-msplt. Update Purpose after archive.

## Requirements

### Requirement: Aislamiento de la arquitectura hexagonal en MS-PLT

La solución `Ascenso.Plataforma.sln` SHALL estructurarse en cuatro capas con dependencias hacia adentro: `Domain` no SHALL referenciar frameworks externos, `Application` SHALL depender únicamente de `Domain`, `Infrastructure` SHALL implementar puertos de `Domain` y `Application`, y `Api` SHALL componer el servicio.

#### Scenario: Verificación automática de dirección de dependencias en MS-PLT

- **GIVEN** los ensamblados compilados de `Ascenso.Plataforma.Domain`, `Application`, `Infrastructure` y `Api`
- **WHEN** se ejecuta la suite `Ascenso.Plataforma.ArchitectureTests`
- **THEN** `Domain` no referencia paquetes de infraestructura ni capas externas
- **AND** `Application` no referencia `Infrastructure` ni `Api`, e `Infrastructure` no referencia `Api`.

### Requirement: Encapsulamiento estricto y Shared Kernel táctico en MS-PLT

Toda entidad mutable de `MS-PLT` SHALL heredar de `EntidadAuditable` con identificador `UUIDv7` generado en dominio y token de concurrencia optimista (`Version`), todo registro histórico SHALL heredar de `EntidadInmutable`, y ninguna propiedad en `Ascenso.Plataforma.Domain` SHALL exponer `set` público.

#### Scenario: Auditoría, UUIDv7 y ausencia de setters públicos en el dominio

- **GIVEN** las abstracciones base del dominio de `MS-PLT`
- **WHEN** se instancia una entidad auditable y se invoca `ActualizarAuditoria` y se ejecutan las pruebas de arquitectura
- **THEN** el identificador es un `UUIDv7`, `Version` se incrementa en UTC y ninguna propiedad pública del dominio expone setter público.

### Requirement: Contrato estandarizado de errores y seguridad PBAC con 2FA en la API

La API de `MS-PLT` SHALL responder errores como `ProblemDetails` JSON con extensión `codigo` (`400` para validación, código HTTP de negocio para `DomainException`, `500` seguro para fallos no controlados) y SHALL soportar autorización basada en permisos atómicos (`permissions`) y verificación 2FA (`amr`/`acr`).

#### Scenario: Respuesta ProblemDetails y endpoint de salud operativo

- **GIVEN** la aplicación `Ascenso.Plataforma.Api` iniciada en entorno de prueba
- **WHEN** se consulta `/health` o se produce una excepción de dominio o validación
- **THEN** `/health` responde `200 OK` y las excepciones de dominio se mapean al código HTTP declarado con extensión `codigo`.

### Requirement: Persistencia aislada en esquema plataforma y compatibilidad con CI

`PlataformaDbContext` SHALL persistir en el esquema PostgreSQL `plataforma` con su historial `__ef_migrations_history`, SHALL traducir conflictos de concurrencia (`409 CONCURRENCY_CONFLICT`) y unicidad (`409`) a excepciones de dominio, y la solución SHALL compilar y pasar formato y pruebas con `--locked-mode` en CI.

#### Scenario: Aislamiento de esquema en PostgreSQL y verificación de solución

- **GIVEN** una instancia de PostgreSQL de prueba y la solución `Ascenso.Plataforma.sln`
- **WHEN** se ejecuta `PlataformaDbContext` contra PostgreSQL y se corre el pipeline local de restauración, formato, compilación `Release` y pruebas
- **THEN** el modelo apunta al esquema `plataforma` y toda la suite (`ArchitectureTests`, `Domain.Tests`, `Application.Tests`, `IntegrationTests`) pasa sin errores ni advertencias.
