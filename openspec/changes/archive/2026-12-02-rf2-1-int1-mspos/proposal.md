# Proposal

## Why

`MS-PRG` ya implementó el agregado `Convocatoria` y expuso el contrato interno de solo lectura (`GET /internal/v1/convocatorias/abiertas` y `GET /internal/v1/convocatorias/{convocatoriaId}`) para la HU 2.1 (`RF-02`), pero `MS-POS` todavía no cuenta con un consumidor de ese contrato ni con endpoints públicos de consulta para los postulantes. Sin esta integración en `MS-POS`, los postulantes autenticados no pueden consultar los ciclos abiertos ni el detalle de una convocatoria publicada (fechas, cupos, criterios de elegibilidad y documentos requeridos), y los próximos flujos de postulación y elegibilidad (`RF-02` / `RF-03` / `RF-04`) carecen del puerto de dominio para leer convocatorias sin acoplarse a la base de datos de `MS-PRG` (`DEC-08`).

## What Changes

- Nuevo puerto de dominio `IConvocatoriasClient` y contratos de solo lectura en `Ascenso.Postulaciones.Domain` (`ConvocatoriaInformacion`, `ConvocatoriaAbiertaInformacion`, `CriteriosElegibilidadConvocatoria`, `DocumentoRequeridoConvocatoria` y enum `EstadoConvocatoria`), junto con la excepción de dominio `ConvocatoriaNoEncontradaException` (`404 CONVOCATORIA_NO_ENCONTRADA`). No se crea ni duplica el agregado `Convocatoria` ni tablas espejo en PostgreSQL (`DEC-08`).
- Nuevo adaptador HTTP *fail-closed* `ConvocatoriasClient` en `Ascenso.Postulaciones.Infrastructure` que consume `GET /internal/v1/convocatorias/abiertas` y `GET /internal/v1/convocatorias/{convocatoriaId}` en `MS-PRG`, con timeout configurable y traducción de errores de red, timeout, `5xx`, `401`/`403` o JSON inválido a `503 DEPENDENCIA_NO_DISPONIBLE`.
- Soporte de autenticación interna mediante **Service Account Token** de Keycloak (*Client Credentials Grant*) siguiendo el patrón de `ms-becas` (`ServiceTokenOptions`, `ServiceTokenProvider` y `TokenServicioDelegatingHandler`), habilitable por configuración (`ServiciosExternos:Programas:UsaServiceToken`) con caché en memoria, renovación anticipada e invalidación ante `401`.
- Nuevas consultas CQRS-Lite en `Ascenso.Postulaciones.Application` (`ConsultarConvocatoriasAbiertasQuery` y `ObtenerConvocatoriaPublicaQuery`) con sus manejadores, DTOs y mapeadores.
- Regla de visibilidad pública en `MS-POS`: `GET /api/v1/convocatorias/{convocatoriaId}` solo expone convocatorias que ya fueron publicadas (`PUBLICADA` o `CERRADA`); nunca expone convocatorias en `BORRADOR` ni `CANCELADA` (responde `404 CONVOCATORIA_NO_ENCONTRADA`), preservando la confidencialidad del flujo `Borrador → Publicada` de la HU 2.1.
- Nuevo controlador público `ConvocatoriasController` en `Ascenso.Postulaciones.Api` con `GET /api/v1/convocatorias/abiertas` y `GET /api/v1/convocatorias/{convocatoriaId:guid}`, protegidos con `[Authorize]` y documentados en OpenAPI/Swagger.

**Fuera de alcance:** creación o edición de borradores de postulación (`HU 2.2`), carga de documentos de soporte (`RF-03`), motor de elegibilidad (`RF-04`), replicación de tablas en PostgreSQL y modificaciones a módulos asignados al Integrante 2 (Comités, Rúbricas y Asignaciones).

## Capabilities

### New Capabilities

- `ms-pos/convocatorias`: consumo del contrato interno de convocatorias de `MS-PRG` mediante Service Account Token (*fail-closed*) y consultas públicas de solo lectura de convocatorias abiertas y detalle de convocatorias publicadas para usuarios autenticados en `MS-POS`.

### Modified Capabilities

Ninguna. Los requisitos de `ms-pos/postulantes`, `ms-pos/comites`, `ms-pos/rubricas` y `ms-prg/convocatorias` no se modifican.

## Impact

- **Dominio (`Ascenso.Postulaciones.Domain`):** nuevo enum `EstadoConvocatoria`, nueva excepción `ConvocatoriaNoEncontradaException`, nuevo puerto `IConvocatoriasClient` y contratos de solo lectura en `Interfaces/Contratos/`. Sin dependencias externas ni setters públicos.
- **Aplicación (`Ascenso.Postulaciones.Application`):** nuevo módulo `Convocatorias` con `ConsultarConvocatoriasAbiertasQuery`, `ObtenerConvocatoriaPublicaQuery`, validadores, DTOs y registro en `DependencyInjection.cs`.
- **Infraestructura (`Ascenso.Postulaciones.Infrastructure`):** `ConvocatoriasClient`, `ServiceTokenOptions`, `ServiceTokenProvider`, `TokenServicioDelegatingHandler`, extensión de `ServiciosExternosOptions` (`UsaServiceToken`) y registro de `HttpClient` en `DependencyInjection.cs`. Sin cambios de base de datos ni migraciones EF Core (`DEC-08`).
- **API (`Ascenso.Postulaciones.Api`):** nuevo `ConvocatoriasController` en `Controllers/v1/`, configuración `Keycloak:ServiceToken` y `ServiciosExternos:Programas:UsaServiceToken` en `appsettings.json` (sin secretos), y documentación Swagger.
- **Pruebas:** pruebas unitarias de dominio y aplicación, pruebas de integración de `ConvocatoriasClient` y `ServiceTokenProvider`/`TokenServicioDelegatingHandler`, pruebas de endpoints de `ConvocatoriasController`, pruebas de Swagger y pruebas de arquitectura.
