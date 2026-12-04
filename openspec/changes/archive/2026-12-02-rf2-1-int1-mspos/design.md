# Design

## Context

Ver `proposal.md` para la motivación. El estado actual del repositorio es:

- `MS-PRG` ya implementó el agregado `Convocatoria` (`rf2-1-int1-msprg`) y documentó el contrato interno de solo lectura en `docs/contratos/ms-prg/convocatorias.md`:
  - `GET /internal/v1/convocatorias/{convocatoriaId}` → `ConvocatoriaDetalleDto` (`404 CONVOCATORIA_NO_ENCONTRADA` si no existe).
  - `GET /internal/v1/convocatorias/abiertas` → `IReadOnlyList<ConvocatoriaAbiertaDto>`.
  - Ambas rutas exigen JWT Bearer con el permiso `convocatorias:leer` en el claim `permissions`.
- `MS-POS` ya cuenta con adaptadores HTTP *fail-closed* (`CatalogoAcademicoClient` hacia `MS-PRG` y `PeriodoAcademicoClient` hacia `MS-PLT`) registrados en `Ascenso.Postulaciones.Infrastructure/DependencyInjection.cs` con `ServiciosExternosOptions`.
- `MS-BEC` estableció el patrón del repositorio para *Service Account Tokens* de Keycloak (*Client Credentials Grant*): `ServiceTokenOptions`, `ServiceTokenProvider` y `TokenServicioDelegatingHandler`.
- Según `DEC-08` del DDD V7, `MS-POS` no debe mantener tablas espejo de `Convocatoria`; toda lectura se resuelve mediante REST síncrono *fail-closed*.

## Goals / Non-Goals

**Goals:**

- Definir el puerto de dominio `IConvocatoriasClient` y contratos inmutables en `Ascenso.Postulaciones.Domain` listos para HU 2.1 y futuros casos de uso (`HU 2.2`, `RF-03`, `RF-04`).
- Implementar el adaptador HTTP `ConvocatoriasClient` *fail-closed* hacia `/internal/v1/convocatorias/abiertas` y `/internal/v1/convocatorias/{id}` de `MS-PRG`.
- Integrar autenticación máquina-a-máquina con Keycloak *Service Account Token* (Client Credentials Grant) configurable mediante `ServiciosExternos:Programas:UsaServiceToken` y `Keycloak:ServiceToken`, sin romper desarrollo local ni pruebas sin Keycloak.
- Exponer `GET /api/v1/convocatorias/abiertas` y `GET /api/v1/convocatorias/{convocatoriaId}` en `MS-POS` para usuarios autenticados, ocultando convocatorias en `BORRADOR` y `CANCELADA`.
- Cubrir dominio, aplicación, cliente HTTP, Service Token, controlador, Swagger y arquitectura con pruebas automatizadas.

**Non-Goals:**

- Crear el agregado `Convocatoria` o tablas espejo en `ascenso_postulaciones`.
- Implementar borradores o envíos de postulación (`HU 2.2`), carga de documentos (`RF-03`) o verificación automática de elegibilidad (`RF-04`).
- Modificar `MS-PRG`, `MS-PLT`, `MS-BEC` o los módulos del Integrante 2 en `MS-POS` (Comités, Rúbricas, Asignaciones).
- Modificar el realm de Keycloak ni almacenar secretos reales en `appsettings.json`.

## Decisions

### 1. Puerto y contratos inmutables en `Ascenso.Postulaciones.Domain`

Siguiendo el mismo patrón de `ICatalogoAcademicoClient` (`UniversidadAliadaCatalogo`) y `IPeriodoAcademicoClient` (`PeriodoAcademicoActual`), el puerto `IConvocatoriasClient` vive en `Ascenso.Postulaciones.Domain/Interfaces/` y sus contratos de solo lectura en `Ascenso.Postulaciones.Domain/Interfaces/Contratos/`:

- `EstadoConvocatoria` (enum en `Domain/Enums/`): `Borrador`, `Publicada`, `Cerrada`, `Cancelada`, traducible mediante `CodigoEnum.DesdeCodigo<EstadoConvocatoria>` / `ACodigo()`.
- `CriteriosElegibilidadConvocatoria`: `sealed record class` con `PromedioMinimo`, `EdadMinima`, `EdadMaxima`, `TopeIngresoFamiliar`, `IReadOnlyList<Guid> UniversidadesPermitidasIds`, `IReadOnlyList<Guid> CarrerasPermitidasIds`.
- `DocumentoRequeridoConvocatoria`: `sealed record class` con `Id`, `TipoDocumento`, `Nombre`, `Descripcion`, `Obligatorio`, `IReadOnlyList<string> TiposMimePermitidos`, `TamanioMaximoMb`.
- `ConvocatoriaInformacion`: `sealed record class` para el detalle interno devuelto por `GET /internal/v1/convocatorias/{id}` (incluye `Estado`, `FechaPublicacion`, `FechaCreacion`, `FechaUltimaModificacion` y método de consulta `EstaAbiertaEn(DateTimeOffset instante)` / `EsVisibleParaPostulantes()`).
- `ConvocatoriaAbiertaInformacion`: `sealed record class` para cada elemento de `GET /internal/v1/convocatorias/abiertas`.
- `ConvocatoriaNoEncontradaException`: hereda de `ExcepcionEntidadNoEncontrada` con `CodigoError = "CONVOCATORIA_NO_ENCONTRADA"` (`404`).

`IConvocatoriasClient` expone:
- `Task<IReadOnlyList<ConvocatoriaAbiertaInformacion>> ConsultarAbiertasAsync(CancellationToken cancellationToken = default)`
- `Task<ConvocatoriaInformacion?> ObtenerPorIdAsync(Guid convocatoriaId, CancellationToken cancellationToken = default)` (retorna `null` ante `404` para que cada caso de uso decida si lanzar `ConvocatoriaNoEncontradaException` u otra excepción de dominio).

**Alternativas descartadas:** devolver DTOs de aplicación desde el puerto (violaría la dirección de dependencias hexagonal) o lanzar siempre `404` desde el cliente HTTP (dificultaría reutilizar el puerto en reglas futuras de `RF-02`/`RF-04` que requieran distinguir ausencia vs. estado inválido).

### 2. Autenticación interna con Service Account Token (patrón `ms-becas`)

El DDD V7 (Sección 1.3 y Sección 6.2) establece explícitamente que las rutas `/internal/v1/...` se autentican con **Service Account Tokens** de Keycloak (*Client Credentials Grant*). Reenviar el JWT del usuario postulante sería incorrecto porque el postulante no debe poseer el permiso interno `convocatorias:leer` en `MS-PRG` ni poder acceder a borradores.

Se implementa en `Ascenso.Postulaciones.Infrastructure/Adapters/Seguridad/`:
- `ServiceTokenOptions` en sección `Keycloak:ServiceToken` (`TokenEndpoint`, `Authority`, `ClientId`, `ClientSecret`, `MargenRenovacionSegundos`, `TimeoutSegundos`). Si `TokenEndpoint` está vacío, se deriva de `Keycloak:ServiceToken:Authority` o `Keycloak:Authority` + `/protocol/openid-connect/token`.
- `ServiceTokenProvider` con caché *thread-safe* (`SemaphoreSlim`), renovación anticipada según `MargenRenovacionSegundos` (30s por defecto), método `Invalidar()` y sin escribir secretos en logs.
- `TokenServicioDelegatingHandler` que consulta `ServiceTokenProvider` solo cuando `ServiciosExternos:Programas:UsaServiceToken == true`, adjunta `Authorization: Bearer <token>` y llama a `Invalidar()` si `MS-PRG` responde `401`.

`CatalogoAcademicoClient` y `PeriodoAcademicoClient` conservan su comportamiento actual sin cambios para no alterar pruebas o contratos de RF-01.

**Alternativas descartadas:** reenviar el Bearer del postulante (rompe aislamiento de permisos PBAC y no sirve para procesos sin usuario) o exigir siempre Service Token incluso en pruebas unitarias/desarrollo sin Keycloak (se evita con `UsaServiceToken = false` por defecto).

### 3. Adaptador HTTP *fail-closed* `ConvocatoriasClient`

Consume `ServiciosExternos:Programas:UrlBase` y `ServiciosExternos:TimeoutSegundos` (por defecto 3s):
- `GET internal/v1/convocatorias/abiertas`
- `GET internal/v1/convocatorias/{convocatoriaId:D}`

Reglas de resiliencia y validación del contrato:
- `404 Not Found` en `ObtenerPorIdAsync` → retorna `null`.
- `401`, `403`, `5xx`, cualquier otro estado no exitoso, timeout (`OperationCanceledException` no solicitada por el `cancellationToken` externo), error de red (`HttpRequestException`), error de deserialización (`JsonException`), URL base no configurada o payload inválido (`id == Guid.Empty`, `programaBecaId == Guid.Empty`, `codigo`/`nombre`/`estado` vacíos, `periodoAcademicoId` no UUID, `criteriosElegibilidad == null`, estado desconocido) → lanza `DependenciaNoDisponibleException` (`503 DEPENDENCIA_NO_DISPONIBLE`).
- No usa `FallbackId` ni degradación silenciosa.

### 4. Regla de visibilidad pública en `MS-POS`

En `Ascenso.Postulaciones.Application/Convocatorias/`:
- `ConsultarConvocatoriasAbiertasQuery` / `ConsultarConvocatoriasAbiertasQueryHandler`: retorna `IReadOnlyList<ConvocatoriaAbiertaDto>` directamente desde `IConvocatoriasClient.ConsultarAbiertasAsync(...)` (que ya garantiza convocatorias `PUBLICADA` y dentro de su ventana vigente en `MS-PRG`).
- `ObtenerConvocatoriaPublicaQuery` / `ObtenerConvocatoriaPublicaQueryHandler`: valida `ConvocatoriaId != Guid.Empty` mediante `FluentValidation`, consulta `IConvocatoriasClient.ObtenerPorIdAsync(...)` y verifica que el resultado no sea `null` y que `Estado` sea `Publicada` o `Cerrada`. Si es `null`, `Borrador` o `Cancelada`, lanza `ConvocatoriaNoEncontradaException` (`404 CONVOCATORIA_NO_ENCONTRADA`). Calcula `AbiertaParaPostulacion` comparando `Estado == Publicada` y `FechaApertura <= ahora && ahora <= FechaCierre` usando `TimeProvider`.

### 5. Controlador público y seguridad en `Ascenso.Postulaciones.Api`

`ConvocatoriasController` en `Controllers/v1/` con `[ApiController]`, `[Authorize]`, `[Route("api/v1/convocatorias")]`:
- `GET /api/v1/convocatorias/abiertas` → `200 OK` (`IReadOnlyList<ConvocatoriaAbiertaDto>`), `401`, `503`.
- `GET /api/v1/convocatorias/{convocatoriaId:guid}` → `200 OK` (`ConvocatoriaPublicaDto`), `400`, `401`, `404`, `503`.

No requiere rol administrativo específico porque su objetivo es permitir que postulantes autenticados (y otros usuarios autenticados) consulten la oferta abierta y publicada, igual que `PostulantesController` usa `[Authorize]`.

## Risks / Trade-offs

- **Dependencia síncrona de `MS-PRG`:** si `MS-PRG` cae, las consultas de convocatorias en `MS-POS` devuelven `503`. Mitigación: es el comportamiento explícito de `DEC-08` y `C8` (*fail-closed* con timeout de 3 segundos).
- **Configuración de Service Account en Keycloak:** en entornos integrados, el cliente de servicio de `MS-POS` en Keycloak debe tener el permiso `convocatorias:leer` en el claim `permissions`. Mitigación: el uso del handler es configurable (`UsaServiceToken`, `false` por defecto) y se prueba con dobles HTTP sin depender de un servidor Keycloak real.
- **Desfase horario entre `MS-POS` y `MS-PRG`:** `AbiertaParaPostulacion` en `ObtenerConvocatoriaPublicaQueryHandler` evalúa los instantes UTC devueltos por `MS-PRG` contra `TimeProvider.GetUtcNow()`. Mitigación: ambos servicios trabajan con `DateTimeOffset` en UTC normalizados en `America/Caracas`.
