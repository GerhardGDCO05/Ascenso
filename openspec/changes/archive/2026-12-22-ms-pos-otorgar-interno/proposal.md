# Proposal

## Why

El microservicio `MS-BEC` (`RF-15`, `Apps/services/ms-becas/Ascenso.Becas.Infrastructure/Clientes/PostulacionesClient.cs`) requiere invocar de forma síncrona el endpoint interno `POST /internal/v1/postulaciones/{postulacionId:guid}/otorgar` para cerrar la transición `EN_EVALUACION → OTORGADA` al emitir una `OfertaBeca` (`docs/Explicacion_del_DDD_V7.md`, Tabla 3.1 y §6.2 B ítem 8). Actualmente `MS-POS` solo expone las consultas internas `/adjudicable` y `/titularidad`, y el cliente de servicio `ms-bec-internal` en Keycloak carece de los `clientScopes` `postulaciones.internal.read` y `postulaciones.internal.write`, bloqueando la integración E2E real con respuestas `404`/`403`.

## What Changes

- **Dominio (`Ascenso.Postulaciones.Domain`):**
  - Incorporar el método de dominio `Postulacion.Otorgar(Guid usuarioActorId, Guid correlacionId, string claveIdempotencia, DateTimeOffset fechaActual)` que ejecuta la transición terminal `EN_EVALUACION → OTORGADA`, registra `HistorialEstadoPostulacion` con formato determinista que incluye `Idempotency-Key` y `correlacionId`, maneja reintentos idempotentes sin mutar el agregado ni incrementar `Version`, y rechaza claves distintas sobre una postulación ya otorgada con `409 Conflict` (`POSTULACION_YA_OTORGADA`) y estados inválidos con `409 Conflict` (`TRANSICION_INVALIDA`).
  - Extender de forma aditiva `HistorialEstadoPostulacion.Crear(...)` con parámetro opcional `Guid? correlacionId = null` (valor por defecto `postulacionId`) para persistir `X-Correlation-Id` en `correlacion_id` sin alterar llamadores existentes ni el esquema de base de datos.
  - Agregar el evento puro de dominio `PostulacionOtorgadaEvento` (sin publicación RabbitMQ/Outbox por `DEC-08` y YAGNI).
  - Agregar las excepciones de dominio `PostulacionYaOtorgadaException` (`409 Conflict`, `POSTULACION_YA_OTORGADA`) y `PostulacionNoOtorgableException` (`422 Unprocessable Entity`, `POSTULACION_NO_OTORGABLE`), heredando de `DomainException`.
  - Extraer la regla pura compartida de adjudicabilidad (`EvaluadorAdjudicabilidad.EsAdjudicable(ResultadoConsolidadoRanking?, EntradaListaEspera?)`) para reutilizarla de forma idéntica en `ConsultarAdjudicabilidadPostulacionQueryHandler` (vía `RankingMapeador`) y en el nuevo comando de otorgamiento.
- **Aplicación (`Ascenso.Postulaciones.Application`):**
  - Implementar el caso de uso CQRS-Lite `OtorgarPostulacionCommand`, `OtorgarPostulacionCommandValidator` y `OtorgarPostulacionCommandHandler`, reutilizando exclusivamente puertos existentes (`IPostulacionRepository`, `IResultadoConsolidadoRepository`, `IEntradaListaEsperaRepository`, `IUnitOfWork`, `IUsuarioActual`, `TimeProvider`), sin nuevos puertos ni migraciones EF Core.
  - Registrar el handler en `DependencyInjection.AgregarAplicacionPostulaciones`.
- **API y Seguridad (`Ascenso.Postulaciones.Api`):**
  - Exponer `POST /internal/v1/postulaciones/{postulacionId:guid}/otorgar` en `PostulacionesInternasController` (sin body JSON, header obligatorio `Idempotency-Key`, header opcional `X-Correlation-Id`, respuesta exitosa `204 No Content`).
  - Definir la política M2M `PoliticasAutorizacionConsolidacion.OtorgamientoPostulacionInterna` aceptando `scope`/`scp` `"postulaciones.internal.write"` o claim `permissions` `"postulaciones:escribir"`, registrándola en `Program.cs` y en `ManejadorResultadoAutorizacionRubricas._recursosPorPolitica` (`403 ProblemDetails` con `codigo = "PERMISO_DENEGADO"`).
- **Keycloak (`deploy/keycloak/ascenso-realm.json` y fixture derivado):**
  - Declarar los `clientScopes` `postulaciones.internal.read` y `postulaciones.internal.write` (`include.in.token.scope = "true"`) y agregarlos a `defaultClientScopes` del cliente `ms-bec-internal`.
  - Regenerar `Apps/services/ms-becas/deploy/keycloak/ascenso-realm.json` mediante `python scripts/generar-realm-local.py` y validar sincronización con `--check`.
- **Pruebas (`Domain.Tests`, `Application.Tests`, `IntegrationTests`):**
  - Cubrir la transición de dominio, evento puro, idempotencia, validaciones, handler, contrato HTTP/Swagger/DI y persistencia real en PostgreSQL (`Testcontainers.PostgreSql`) incluyendo concurrencia optimista (`409 CONFLICTO_CONCURRENCIA`).

## Capabilities

### New Capabilities

- (Ninguna; se amplía la capacidad existente del ciclo de vida de `Postulacion` en `MS-POS`.)

### Modified Capabilities

- `ms-pos/postulaciones`: Incorporar la transición terminal interna `EN_EVALUACION → OTORGADA` vía `POST /internal/v1/postulaciones/{postulacionId:guid}/otorgar` con autorización M2M, idempotencia sin tabla adicional basada en `HistorialEstadoPostulacion`, verificación compartida de adjudicabilidad, trazabilidad de `X-Correlation-Id` y control de concurrencia optimista.

## Impact

- **Código afectado en `MS-POS`:** `Ascenso.Postulaciones.Domain`, `Ascenso.Postulaciones.Application`, `Ascenso.Postulaciones.Api` y proyectos de pruebas (`Domain.Tests`, `Application.Tests`, `IntegrationTests`).
- **Configuración compartida afectada:** `deploy/keycloak/ascenso-realm.json` y su artefacto generado `Apps/services/ms-becas/deploy/keycloak/ascenso-realm.json` (generado vía `scripts/generar-realm-local.py`).
- **Límites explícitos (fuera de alcance):**
  - **Cero migraciones EF Core**, cero tablas nuevas, cero cambios en `PostulacionesDbContext` o configuraciones de entidades.
  - **Cero nuevos puertos de repositorio** y cero cambios en `packages.lock.json` o paquetes NuGet.
  - **Cero modificaciones** de código C# en `Apps/services/ms-becas/`, `Apps/services/ms-plt/` o `frontend/`.
  - **Sin publicación RabbitMQ/Outbox** para `PostulacionOtorgadaEvento` (`DEC-08` / YAGNI).
- **Alineación con roadmaps:** Verificado contra `openspec/roadmaps/por_integrante.md` y `openspec/roadmaps/por_microservicio.md`: desbloquea la integración pendiente de `RF-15` (`MS-BEC → MS-POS`) respetando estrictamente la propiedad de `Postulacion` en `MS-POS`.
