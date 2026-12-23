# Design

## Context

De acuerdo con `docs/Explicacion_del_DDD_V7.md`, `docs/organizacion_repositorio.md` y `docs/convenciones_c_y_ddd.md`, cada microservicio de Ascenso vive en su propia carpeta bajo `Apps/services/<microservicio>/`, mantiene su propia especificación duradera en `openspec/specs/<microservicio>/` y se estructura en cuatro proyectos hexagonales más cuatro proyectos de prueba.

`ms-becas`, `ms-postulaciones` y `ms-prg` ya cuentan con esta estructura. El microservicio `MS-AUD` (`Apps/services/ms-aud/`, solución `Ascenso.Auditoria.sln`, base de datos `ascenso_auditoria`), asignado al Integrante 5, todavía no existe. Según la Sección 2.5 del DDD, `MS-AUD` es un contexto _Supporting_ (crítico para requisitos no funcionales) que recibe eventos de todos los demás microservicios por RabbitMQ y mantiene un registro de auditoría inmutable y proyecciones CQRS de solo lectura para reportería.

## Goals / Non-Goals

**Goals:**

- Crear la especificación duradera `openspec/specs/ms-aud/spec_aud.md` alineada con la Sección 2.5 del DDD y las reglas `RN-AUD-01`, `RN-AUD-02`, `DEC-03` y `C8`.
- Inicializar `Apps/services/ms-aud/Ascenso.Auditoria.sln` replicando la configuración de compilación determinista y gestión centralizada de paquetes de `ms-prg` (`Directory.Build.props`, `Directory.Packages.props`, `.editorconfig`).
- Estructurar los 4 proyectos principales (`Domain`, `Application`, `Infrastructure`, `Api`) y los 4 proyectos de pruebas (`Domain.Tests`, `Application.Tests`, `ArchitectureTests`, `IntegrationTests`) con sus referencias y archivos `packages.lock.json`.
- Implementar el _Shared Kernel_ táctico en `Ascenso.Auditoria.Domain/Comun/` y `Ascenso.Auditoria.Domain/Excepciones/`.
- Implementar en `Ascenso.Auditoria.ArchitectureTests` las pruebas que garanticen: (a) cero dependencias externas en `Domain`, (b) dirección estricta de dependencias entre capas y (c) ausencia de setters públicos en entidades de `Domain`.

**Non-Goals:**

- Implementar `RegistroAuditoria`, `RegistroAccesoConsulta`, `ConsentimientoDatosBecario`, `PlantillaExportacionAuditoria`, `ExportacionAuditoriaExterna` o las proyecciones de reportería (se desarrollarán en los cambios de `RF-35`, `RF-28`, `RF-34`, `RF-33` y `RF-36`).
- Configurar `AuditoriaDbContext`, el esquema `audit` de PostgreSQL, los consumidores de MassTransit/RabbitMQ o la autenticación con Keycloak (se reservan para `rf35-int5-msaud`).

## Decisions

### 1. Diseño de la Especificación Duradera (`openspec/specs/ms-aud/spec_aud.md`)

Siguiendo la convención de `spec_prg.md` y `spec_beca.md`, `spec_aud.md` se organiza en bloques:

1. **Invariantes globales:** identificadores `UUIDv7`, marcas de tiempo `DateTimeOffset` en UTC, montos `Decimal(18,2)`, prohibición de setters públicos y nomenclatura de dominio en español.
2. **Auditoría inmutable (`RegistroAuditoria`, `RegistroAccesoConsulta` — RF-35, `RN-AUD-01`):** _append-only_, cadena SHA-256 (`hashAnterior` → `hashRegistro`) ordenada por `secuencia` y justificación obligatoria.
3. **Historial unificado del becario (`EventoHistorialBecario` — RF-18, RF-28):** línea de tiempo agrupada por `cadenaBecaId` y registro de quién consulta el historial.
4. **Reportería CQRS (`ReporteConsolidadoInstitucional`, `ReporteFinancieroPrograma`, `IndicadorDireccion` — RF-23, RF-34, RF-40):** proyecciones de solo lectura que no afectan a las operaciones transaccionales de los demás microservicios.
5. **Reportes a donantes (`ReporteImpactoDonante`, `BecaResumenAnonimizadoVista`, `ConsentimientoDatosBecario` — RF-33, `RN-AUD-02`):** anonimización estricta salvo consentimiento vigente.
6. **Exportación para auditorías externas (`PlantillaExportacionAuditoria`, `ExportacionAuditoriaExterna` — RF-36):** exige 2FA (`RN-PLT-01`) y hash del paquete exportado.
7. **Integración (`C8`, `DEC-03`, `DEC-08`):** recepción de eventos por RabbitMQ con _Idempotent Inbox_ por `eventId`; los cierres de oferta (`OFERTA_RECHAZADA`, `OFERTA_EXPIRADA`, `OFERTA_ANULADA`) no se cuentan como revocaciones disciplinarias.

### 2. Estructura de Carpetas y Proyectos en `Apps/services/ms-aud/`

```text
Apps/services/ms-aud/
├── .editorconfig
├── Directory.Build.props
├── Directory.Packages.props
├── Ascenso.Auditoria.sln
├── Ascenso.Auditoria.Domain/          # C# puro: Comun/, Excepciones/
├── Ascenso.Auditoria.Application/     # Casos de uso, DTOs y puertos
├── Ascenso.Auditoria.Infrastructure/  # Adaptadores (EF Core, MassTransit) en cambios futuros
├── Ascenso.Auditoria.Api/             # Program.cs, Controllers/, appsettings.json
└── tests/
    ├── Ascenso.Auditoria.Domain.Tests/
    ├── Ascenso.Auditoria.Application.Tests/
    ├── Ascenso.Auditoria.ArchitectureTests/
    └── Ascenso.Auditoria.IntegrationTests/
```

### 3. Matriz de Referencias y Paquetes por Proyecto

| Proyecto                        | Referencias de proyecto                   | Paquetes NuGet (versiones centralizadas en `Directory.Packages.props`)                                   |
| :------------------------------ | :---------------------------------------- | :------------------------------------------------------------------------------------------------------- |
| `Domain`                        | Ninguna                                   | Ninguno (C# puro)                                                                                        |
| `Application`                   | `Domain`                                  | Ninguno en este cambio                                                                                   |
| `Infrastructure`                | `Application`, `Domain`                   | Ninguno en este cambio                                                                                   |
| `Api` (`Microsoft.NET.Sdk.Web`) | `Application`, `Infrastructure`, `Domain` | `Microsoft.AspNetCore.OpenApi`                                                                           |
| `Domain.Tests`                  | `Domain`                                  | `xunit`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk`, `FluentAssertions`, `coverlet.collector` |
| `Application.Tests`             | `Application`                             | Igual que `Domain.Tests` más `NSubstitute`                                                               |
| `ArchitectureTests`             | Las 4 capas                               | Igual que `Domain.Tests` más `NetArchTest.Rules`                                                         |
| `IntegrationTests`              | `Api`, `Infrastructure`                   | Igual que `Domain.Tests` más `Microsoft.AspNetCore.Mvc.Testing`                                          |

Los paquetes de infraestructura (`Npgsql.EntityFrameworkCore.PostgreSQL`, `MassTransit.RabbitMQ`, `Testcontainers.PostgreSql`, etc.) se agregarán de forma incremental en el cambio que los necesite, para mantener este cambio pequeño y verificable.

### 4. Shared Kernel y Reglas de Arquitectura

- Se reutiliza el diseño del _Shared Kernel_ de `ms-prg` (`EntidadAuditable`, `EntidadInmutable`, `AggregateRoot`, `ValueObject`, `IDomainEvent`, `DomainEvent` / `EventoDominio`, `UuidV7`, `Result`, `DomainException`) adaptando el espacio de nombres a `Ascenso.Auditoria.Domain`. No se comparte un paquete común entre microservicios para respetar el aislamiento acordado en `docs/organizacion_repositorio.md`.
- `EntidadInmutable` es la base de `RegistroAuditoria` y `RegistroAccesoConsulta`: no expone métodos de modificación.
- Las pruebas de arquitectura usan `NetArchTest.Rules` para verificar dependencias prohibidas y reflexión para detectar setters públicos.

## Risks / Trade-offs

- **[Riesgo] Duplicación del Shared Kernel entre microservicios** → Mitigación: es una decisión consciente de aislamiento (cada equipo evoluciona su kernel sin romper a los demás); el código es pequeño y está cubierto por pruebas.
- **[Riesgo] Divergencia de versiones de paquetes con otros microservicios** → Mitigación: `Directory.Packages.props` se copia desde `ms-prg` y las versiones quedan bloqueadas con `packages.lock.json`.
- **[Trade-off] Infraestructura diferida** → La solución aún no se conecta a PostgreSQL ni a RabbitMQ; a cambio, el cambio es pequeño, revisable y deja una base verificada para `rf35-int5-msaud`.
