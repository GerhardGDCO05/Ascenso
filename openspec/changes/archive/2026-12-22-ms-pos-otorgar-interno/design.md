# Design

## Context

Ver `proposal.md` para la motivación y el problema de negocio. En el estado actual del repositorio:

- `MS-BEC` (`Apps/services/ms-becas/Ascenso.Becas.Infrastructure/Clientes/PostulacionesClient.cs`) ya invoca `POST internal/v1/postulaciones/{postulacionId}/otorgar` sin cuerpo JSON, enviando `Idempotency-Key: otorgar-{ofertaId}` y `X-Correlation-Id`, aceptando cualquier `2xx` (`204 No Content`) y traduciendo respuestas `409` y `422` leyendo `codigo`/`detail` de `ProblemDetails`.
- `MS-POS` ya posee:
  - El agregado `Postulacion` con el estado `EstadoPostulacion.Otorgada`, colección navegable `HistorialEstados` (`HistorialEstadoPostulacion : EntidadInmutable`, con columna `motivo varchar(1000)` y `correlacion_id uuid`), control optimista `Version` (`EntidadAuditable`) y `EventosDominio`.
  - `IPostulacionRepository.ObtenerParaActualizarPorIdAsync` con tracking e `.Include(p => p.HistorialEstados)`.
  - `IResultadoConsolidadoRepository` y `IEntradaListaEsperaRepository` utilizados en `ConsultarAdjudicabilidadPostulacionQueryHandler` y `RankingMapeador.AAdjudicabilidadDto`.
  - `PostulacionesDbContext.GuardarCambiosAsync` traduciendo `DbUpdateConcurrencyException` → `ExcepcionConflictoConcurrencia` (`409`, `CONFLICTO_CONCURRENCIA`).
  - `PostulacionesInternasController`, `PoliticasAutorizacionConsolidacion`, `ManejadorResultadoAutorizacionRubricas` y `ManejadorExcepcionesDominio`.
- `deploy/keycloak/ascenso-realm.json` solo declara `becas.internal.read` y `ascenso-permissions` en `clientScopes`, por lo que `ms-bec-internal` recibe `403` al llamar a `MS-POS`.

## Goals / Non-Goals

**Goals:**

- Implementar la transición terminal `EN_EVALUACION → OTORGADA` en `MS-POS` de forma pura en `Domain`, delgada en `Application`/`Api` (*Humble Object*) y 100 % compatible con `PostulacionesClient` de `MS-BEC`.
- Garantizar idempotencia fuerte sin crear migraciones EF Core, tablas nuevas ni nuevos puertos de repositorio.
- Reutilizar una única regla pura de adjudicabilidad compartida entre `/adjudicable` y `/otorgar`.
- Proteger el endpoint mediante autorización M2M estricta (`postulaciones.internal.write` / `postulaciones:escribir`) y habilitar los `clientScopes` reales en Keycloak sincronizando el fixture local.
- Alcanzar ≥ 90 % de cobertura real sobre los módulos del alcance sin relleno trivial, incluyendo pruebas reales contra PostgreSQL (`Testcontainers.PostgreSql`).

**Non-Goals:**

- Crear migraciones EF Core, tablas de idempotencia dedicadas o nuevos puertos en `Domain/Interfaces/`.
- Publicar `PostulacionOtorgadaEvento` por RabbitMQ/MassTransit o introducir Outbox (`DEC-08` y YAGNI: `PostulacionOtorgadaEvento` es un evento puro de dominio en memoria del agregado).
- Modificar código C# en `Apps/services/ms-becas/`, `Apps/services/ms-plt/` o `frontend/`, ni alterar `packages.lock.json`.
- Modificar `PostulacionesDbContext` o configuraciones Fluent API existentes.

## Decisions

### 1. Idempotencia sin tabla adicional mediante `HistorialEstadoPostulacion.Motivo` determinista

- **Decisión:** Definir en `Postulacion` las constantes `LongitudMaximaClaveIdempotencia = 128` y el formato determinista privado/interno:
  `$"Otorgamiento confirmado por MS-BEC [Idempotency-Key: {claveNormalizada}]"` (longitud máxima 182 caracteres, muy por debajo del límite `varchar(1000)` de `historial_estados_postulacion.motivo`).
- **Firma de dominio:** `public bool Otorgar(Guid usuarioActorId, Guid correlacionId, string claveIdempotencia, DateTimeOffset fechaActual)` retorna:
  - `true` cuando ejecuta la transición `EN_EVALUACION → OTORGADA` (muta `Estado`, añade `HistorialEstadoPostulacion`, invoca `ActualizarAuditoria` incrementando `Version`, y registra `PostulacionOtorgadaEvento`).
  - `false` cuando `Estado == EstadoPostulacion.Otorgada` y existe en `_historialEstados` un registro con `EstadoNuevo == EstadoPostulacion.Otorgada` cuyo `Motivo` coincide exactamente (`StringComparison.Ordinal`) con el formato determinista de `claveNormalizada`. En este caso **no** muta el agregado, **no** llama a `ActualizarAuditoria` (conservando `Version`), **no** añade historial ni evento, y el handler omite `GuardarCambiosAsync`.
  - Lanza `PostulacionYaOtorgadaException` (`409`, `POSTULACION_YA_OTORGADA`) cuando `Estado == EstadoPostulacion.Otorgada` y ningún registro del historial hacia `OTORGADA` coincide con la clave recibida.
  - Lanza `TransicionPostulacionInvalidaException` (`409`, `TRANSICION_INVALIDA`) cuando `Estado` no es `EnEvaluacion` ni `Otorgada`.
- **Por qué coincidencia exacta (`StringComparison.Ordinal`) y no `Contains`:** Evita falsos positivos por prefijos/subcadenas (por ejemplo, `otorgar-1` coincidiendo con `otorgar-10`).
- **Alternativas descartadas:**
  - Tabla dedicada `idempotency_keys`: rechazada explícitamente por la restricción de cero migraciones y YAGNI; `Postulacion` solo puede otorgarse una vez en su ciclo de vida (`OTORGADA` es terminal), por lo que su registro único en `HistorialEstados` es suficiente y atómico dentro de la misma transacción.

### 2. Extensión aditiva de `HistorialEstadoPostulacion.Crear` para `CorrelacionId`

- **Decisión:** Agregar el parámetro opcional `Guid? correlacionId = null` al final de `HistorialEstadoPostulacion.Crear(...)`, resolviendo `var correlacionEfectiva = correlacionId is { } id && id != Guid.Empty ? id : postulacionId;` y pasándolo al constructor base `EntidadInmutable(id, fechaCambioUtc, usuarioActorId, correlacionEfectiva)`.
- **Justificación:** La tabla `historial_estados_postulacion` ya posee la columna `correlacion_id uuid NOT NULL` mapeada a `EntidadInmutable.CorrelacionId`, pero hasta hoy el constructor privado fijaba `postulacionId`. Este cambio es 100 % aditivo (OCP), no afecta llamadores previos (`AnularElegibilidad`, `RetirarVoluntariamente`) y requiere cero migraciones.

### 3. Regla pura compartida de adjudicabilidad (`EvaluadorAdjudicabilidad`)

- **Decisión:** Crear una clase estática pura en `Domain/Consolidacion/Servicios/EvaluadorAdjudicabilidad.cs` con:
  - `public static bool EsAdjudicable(ResultadoConsolidadoRanking? resultado, EntradaListaEspera? entradaListaEspera = null)`:
    retorna `true` únicamente si `resultado is not null` y (`resultado.EsAdjudicable` [`Confirmado && DentroDeCupo`] o (`resultado.EstadoConfirmacionRanking == EstadoRanking.Confirmado && resultado.Clasificacion == ClasificacionRanking.ListaDeEspera && entradaListaEspera?.EstaPromovida == true`)).
  - `public static bool RequiereConsultarListaEspera(ResultadoConsolidadoRanking? resultado)`:
    retorna `resultado is not null && resultado.EstadoConfirmacionRanking == EstadoRanking.Confirmado && resultado.Clasificacion == ClasificacionRanking.ListaDeEspera`.
- **Reutilización:**
  - `RankingMapeador.AAdjudicabilidadDto` (invocado por `ConsultarAdjudicabilidadPostulacionQueryHandler`) delegará la decisión booleana a `EvaluadorAdjudicabilidad.EsAdjudicable(resultado, entradaListaEspera)`.
  - `OtorgarPostulacionCommandHandler` invocará exactamente los mismos métodos puros tras consultar `IResultadoConsolidadoRepository` y, solo si `RequiereConsultarListaEspera(resultado)`, `IEntradaListaEsperaRepository`.
- **Justificación:** Evita duplicación de reglas de negocio entre lectura (`/adjudicable`) y escritura (`/otorgar`), respeta la regla de dependencia hexagonal (regla multi-agregado en `Domain`, sin acoplar `Postulacion` a `ResultadoConsolidadoRanking` ni `EntradaListaEspera`) y mantiene a `OtorgarPostulacionCommandHandler` como *Humble Object*.

### 4. Precedencia estricta de validaciones y guardas en `OtorgarPostulacionCommandHandler`

Flujo exacto en `OtorgarPostulacionCommandHandler.HandleAsync`:

1. **Validación de entrada (`FluentValidation` → `400 Bad Request`):**
   - `PostulacionId != Guid.Empty` (`WithErrorCode("POSTULACION_ID_REQUERIDO")`).
   - `ClaveIdempotencia` no nula ni vacía tras `Trim()` (`WithErrorCode("IDEMPOTENCY_KEY_REQUERIDA")`) y longitud tras `Trim()` `<= 128` (`WithErrorCode("IDEMPOTENCY_KEY_INVALIDA")`).
   - `ManejadorExcepcionesDominio` ya transforma `ValidationException` en `400 ValidationProblemDetails` asignando `extensions["codigo"]` al primer `ErrorCode`.
2. **Carga con tracking (`404 Not Found`):**
   - `IPostulacionRepository.ObtenerParaActualizarPorIdAsync(command.PostulacionId, cancellationToken)` → si `null`, lanza `PostulacionNoEncontradaException` (`404`, `POSTULACION_NO_ENCONTRADA`).
3. **Resolución de actor y correlación:**
   - `actorId = _usuarioActual.EstaAutenticado && _usuarioActual.UsuarioId != Guid.Empty ? _usuarioActual.UsuarioId : UsuarioSistema.Id`.
   - `correlacionId = command.CorrelacionId is { } corr && corr != Guid.Empty ? corr : postulacion.Id`.
   - `claveNormalizada = command.ClaveIdempotencia.Trim()`.
   - `ahora = _timeProvider.GetUtcNow()`.
4. **Cortocircuito de estado previo a adjudicabilidad (`204` idempotente / `409`):**
   - Si `postulacion.Estado == EstadoPostulacion.Otorgada`: delega directamente a `postulacion.Otorgar(actorId, correlacionId, claveNormalizada, ahora)`. Si retorna `false` → idempotente `204` sin tocar `IResultadoConsolidadoRepository` ni `IUnitOfWork`. Si clave distinta → `PostulacionYaOtorgadaException` (`409`, `POSTULACION_YA_OTORGADA`).
   - Si `postulacion.Estado != EstadoPostulacion.EnEvaluacion`: invoca `postulacion.Otorgar(...)` o permite que el dominio lance `TransicionPostulacionInvalidaException` (`409`, `TRANSICION_INVALIDA`) sin consultas innecesarias ni error `422` engañoso.
5. **Verificación de adjudicabilidad (`422 Unprocessable Entity`):**
   - Solo cuando `postulacion.Estado == EstadoPostulacion.EnEvaluacion`: consulta `IResultadoConsolidadoRepository.ObtenerPorPostulacionAsync` y, si `EvaluadorAdjudicabilidad.RequiereConsultarListaEspera(resultado)`, consulta `IEntradaListaEsperaRepository.ObtenerPorPostulacionAsync`.
   - Si `!EvaluadorAdjudicabilidad.EsAdjudicable(resultado, entradaListaEspera)` → lanza `PostulacionNoOtorgableException` (`422`, `POSTULACION_NO_OTORGABLE`).
6. **Transición y persistencia (`204` / `409 CONFLICTO_CONCURRENCIA`):**
   - Ejecuta `var transiciono = postulacion.Otorgar(actorId, correlacionId, claveNormalizada, ahora)`.
   - Si `transiciono`, ejecuta `await _unitOfWork.GuardarCambiosAsync(cancellationToken)`.
   - Cualquier colisión de `Version` es traducida automáticamente por `PostulacionesDbContext` a `ExcepcionConflictoConcurrencia` (`409`, `CONFLICTO_CONCURRENCIA`).

### 5. Evento puro de dominio `PostulacionOtorgadaEvento`

- **Decisión:** Crear `Ascenso.Postulaciones.Domain/Postulaciones/Eventos/PostulacionOtorgadaEvento.cs` heredando de `EventoDominio`, siguiendo la misma estructura inmutable de `PostulacionRetiradaVoluntariamenteEvento` (`PostulacionId`, `CodigoPostulacion`, `PostulanteId`, `ConvocatoriaId`, `ProgramaBecaId`, `PeriodoAcademicoId`, `UsuarioActorId`, `CorrelacionId`, `ClaveIdempotencia`, `VersionAgregado`, `FechaOtorgamiento`, sin PII socioeconómica).
- **Sin transporte externo:** No se agrega método en `IPublicadorEventosPostulacion` ni adaptador MassTransit/Outbox (`DEC-08` / YAGNI).

### 6. Contrato HTTP, política de seguridad M2M y Keycloak

- **Controlador (`PostulacionesInternasController.cs`):**
  - Inyectar `OtorgarPostulacionCommandHandler` junto a los dos handlers existentes.
  - Acción:
    ```csharp
    [HttpPost("{postulacionId:guid}/otorgar")]
    [Authorize(Policy = PoliticasAutorizacionConsolidacion.OtorgamientoPostulacionInterna)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Otorgar(
        [FromRoute] Guid postulacionId,
        [FromHeader(Name = "Idempotency-Key")] string? claveIdempotencia,
        [FromHeader(Name = "X-Correlation-Id")] string? correlationIdHeader = null,
        CancellationToken cancellationToken = default)
    ```
  - Parseo seguro de `X-Correlation-Id`: `Guid? correlacionId = Guid.TryParse(correlationIdHeader, out var parsed) && parsed != Guid.Empty ? parsed : null;`.
  - Respuesta exitosa: `return NoContent();`.
- **Política M2M (`PoliticasAutorizacionConsolidacion.cs`, `Program.cs`, `ManejadorResultadoAutorizacionRubricas.cs`):**
  - Constantes en `PoliticasAutorizacionConsolidacion`:
    - `OtorgamientoPostulacionInterna = "OtorgamientoPostulacionInterna"`
    - `ScopeEscrituraInterna = "postulaciones.internal.write"`
    - `PermisoEscrituraInterna = "postulaciones:escribir"`
  - En `Program.cs`: `RequireAssertion` aceptando únicamente claim `scope`/`scp` que contenga el token separado por espacios `"postulaciones.internal.write"`, O claim `permissions` igual a `"postulaciones:escribir"`. No autoriza roles humanos (`COORDINADOR_PROGRAMA`, `DIRECCION`, `POSTULANTE`) sin dicho scope/permiso.
  - En `ManejadorResultadoAutorizacionRubricas._recursosPorPolitica`: agregar `[PoliticasAutorizacionConsolidacion.OtorgamientoPostulacionInterna] = "el otorgamiento interno de postulaciones"` para devolver `403 ProblemDetails` con `codigo = "PERMISO_DENEGADO"`.
- **Keycloak (`deploy/keycloak/ascenso-realm.json`):**
  - Añadir a `clientScopes` (con el mismo formato exacto de `becas.internal.read`):
    - `postulaciones.internal.read` (`protocol: "openid-connect"`, `display.on.consent.screen: "false"`, `include.in.token.scope: "true"`)
    - `postulaciones.internal.write` (`protocol: "openid-connect"`, `display.on.consent.screen: "false"`, `include.in.token.scope: "true"`)
  - Añadir ambos a `defaultClientScopes` del cliente `ms-bec-internal`.
  - Ejecutar `python scripts/generar-realm-local.py` para regenerar `Apps/services/ms-becas/deploy/keycloak/ascenso-realm.json` y validar con `python scripts/generar-realm-local.py --check`.

### 7. Estrategia de Testing y verificación de fábricas DI

- Seguir `ascenso-testing-ddd` (2 capas: AAA explícito + `*Mother.cs` + `CrearSut` local; cero NSubstitute en `Domain.Tests`; FluentAssertions consistente; `FakeTimeProvider` y fechas literales fijas).
- Como el nuevo handler reutiliza solo puertos ya registrados en infraestructura, no introduce dependencias nuevas no registradas; no obstante, se auditarán explícitamente todas las fábricas de `IntegrationTests` (`PostulacionesWebApplicationFactory`, `PostulacionesInternasControllerTests`, `SwaggerApiTests`, `EnsambladoApiTests` y resto de tests con `WebApplicationFactory<Program>`) y se actualizará `ManejadorAutenticacionPrueba` en `PostulacionesInternasControllerTests` (o se apoyará en `PostulacionesWebApplicationFactory`) para soportar tokens M2M sin header `X-Test-Sub`, verificando el fallback real a `UsuarioSistema.Id`.
- Incluir prueba real de persistencia y concurrencia en PostgreSQL (`Testcontainers.PostgreSql`) en `OtorgamientoPostulacionPostgreSqlTests.cs` verificando transición `EN_EVALUACION → OTORGADA`, persistencia de `HistorialEstadoPostulacion` (incluyendo `correlacion_id` y `motivo`), reintento idempotente con misma clave (`204` sin incremento de `Version`), conflicto con clave distinta (`409 POSTULACION_YA_OTORGADA`) y colisión concurrente de `Version` (`409 CONFLICTO_CONCURRENCIA`).

## Risks / Trade-offs

- **[Colisión de dos llamadas simultáneas con la misma `Idempotency-Key` en el primer otorgamiento]** → La primera transacción confirma `EN_EVALUACION → OTORGADA` incrementando `Version` y la segunda recibe `409 CONFLICTO_CONCURRENCIA` por bloqueo optimista. Mitigación: el reintento posterior con la misma `Idempotency-Key` encuentra el registro en `HistorialEstados` y devuelve `204 No Content` de forma idempotente sin corrupción de estado.
- **[Dependencia del formato determinista de `HistorialEstadoPostulacion.Motivo`]** → Si en el futuro alguien alterara el prefijo/sufijo del texto en `Postulacion`, los reintentos sobre registros antiguos no coincidirían. Mitigación: encapsular la plantilla en constantes privadas/internas del agregado `Postulacion` y fijar su contrato en pruebas unitarias y de PostgreSQL.
- **[Desincronización entre `deploy/keycloak/ascenso-realm.json` y `Apps/services/ms-becas/deploy/keycloak/ascenso-realm.json`]** → Puede romper el CI de validación de Keycloak. Mitigación: ejecutar obligatoriamente `python scripts/generar-realm-local.py` y `python scripts/generar-realm-local.py --check` como parte de la compuerta final.
- **[Reescritura CRLF/LF en Windows al ejecutar `dotnet format`]** → Puede contaminar archivos no tocados. Mitigación: ejecutar siempre `dotnet format --verify-no-changes --no-restore --include <rutas>` acotado estrictamente a los archivos nuevos y modificados del cambio.

## Migration Plan

- **Base de datos:** No se requieren migraciones EF Core ni scripts DDL (`historial_estados_postulacion` ya posee `motivo varchar(1000)`, `correlacion_id uuid` y `CHECK` que incluye `OTORGADA`).
- **Keycloak:** Reimportar el realm `ascenso` actualizado (o reiniciar el contenedor local de Keycloak con el fixture regenerado) para que `ms-bec-internal` emita tokens con `postulaciones.internal.read` y `postulaciones.internal.write`.
- **Rollback:** Revertir el PR elimina el endpoint `/otorgar` y los `clientScopes` sin dejar cambios destructivos en base de datos.
