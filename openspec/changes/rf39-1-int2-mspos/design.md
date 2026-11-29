# Design

## Context

Estado observado (lectura previa, solo lectura) en `Apps/services/ms-postulaciones/`:

- **No existe** el agregado `ConflictoInteres`. Existe el puerto `IVerificadorConflictoInteresDecisor` (`Domain/Interfaces`) con su adaptador `VerificadorConflictoInteresDecisorSinOperacion` (siempre `false`), consumido solo por `ResolverCasoLimiteRankingCommandHandler` (L152-160, `403 CONFLICTO_INTERES_DECISOR` vía `ConflictoInteresDecisorCasoLimiteException`).
- `EstadoAsignacionEvaluacion` ya incluye `ReasignadaPorConflicto`, pero `AsignacionEvaluacion` solo transiciona `Pendiente → EnProgreso → Completada`. `EstadoEvaluacion` ya incluye `InvalidadaPorConflicto` y la tabla `evaluaciones` ya tiene el `CHECK` y la columna `motivo_invalidacion`, pero no hay método de dominio que invalide.
- `ServicioAsignacionEvaluadores.Asignar` ya balancea por carga y excluye evaluadores vigentes; el índice único parcial de `asignaciones_evaluacion` ya ignora `REASIGNADA_POR_CONFLICTO`.
- `AutorizarExcepcionEvaluadorUnicoCommandHandler` no consulta conflictos. Su alcance es una sola `postulacionId`.
- RF-09: `ResultadoConsolidadoRanking.EstadoConfirmacionRanking` (`PROVISIONAL`/`CONFIRMADO`) bloquea mutaciones con `RankingYaConfirmadoException`; `IConsolidadorPostulacionEvaluacion.IntentarConsolidarAutomaticamenteAsync` existe.
- **RF-04 (`AnularElegibilidad`) no existe** en `MS-POS` (no hay agregado `Postulacion`; el `postulacionId` es un UUID opaco).
- **Auditoría RF-35:** no hay MassTransit ni publicación hacia `MS-AUD`; solo columnas de auditoría de `EntidadAuditable`.
- Seguridad: roles por JWT (`IRolesUsuarioActual`, `IUsuarioActual`), políticas por rol (`PoliticasAutorizacionAsignaciones`, `...Consolidacion` con `RolDireccion = "DIRECCION"`), `403 PERMISO_DENEGADO` por `ManejadorResultadoAutorizacionRubricas`. PBAC aún no adoptado en este módulo.

Motivación y alcance: ver `proposal.md`. Fuentes normativas: `RN-POS-04`, `RN-POS-06`, `RN-PLT-05`, `RN-AUD-01`, `DEC-08`, `C1`/`C5`, DDD V7 §2.3 (`ConflictoInteres`, L954).

## Goals / Non-Goals

**Goals:**

- Implementar `RN-POS-06` completa para Evaluador y Coordinador bajo un único comando `RegistrarConflictoInteres`.
- Hacer efectivo el puerto `IVerificadorConflictoInteresDecisor` sin cambiar su firma.
- Mantener los cambios aditivos sobre los puertos y contratos existentes (OCP/ISP).

**Non-Goals:**

- Implementar RF-04 `AnularElegibilidad` ni el agregado `Postulacion` (solo se documenta cómo reutilizará el puerto).
- Instalar MassTransit/RabbitMQ, Outbox, Hangfire o MediatR; tocar `packages.lock.json`.
- Migrar a PBAC/Keycloak ni validar contra Keycloak que el delegado posea cierto rol.
- Permitir retirar, editar o "levantar" un conflicto (irreversible por regla).
- Editar archivos fuera de `openspec/changes/rf39-1-int2-mspos/` durante esta fase (DDD V7, roadmaps y `docs/contratos/` quedan como seguimiento).

## Decisiones

### Tabla de trazabilidad de decisiones aprobadas

| # | Decisión aprobada | Estado | Resolución en este diseño |
|---|---|---|---|
| D1 | Ambos roles en la misma HU, `rolDeclarante` derivado de claims reales del JWT | **TOMADA** | D-1 |
| D2 | Bloqueo real en RF-10 y en `AutorizarExcepcionEvaluadorUnico`; RF-04 reutilizará el mismo puerto | **TOMADA** | D-2 |
| D3 | Índice único `(usuario_declarante_id, postulacion_id)`; duplicado → `409` | **TOMADA** | D-3 |
| D4 | Invalidar `BORRADOR` y `ENVIADA_DEFINITIVA`; habilitar `COMPLETADA → REASIGNADA_POR_CONFLICTO`; `409` si consolidación cerrada | **TOMADA** | D-4 |
| D5 | Reasignación automática en la misma transacción + `REEMPLAZO_PENDIENTE` sin abortar | **TOMADA** | D-5 |
| D6 | Delegación del coordinador en una segunda operación; `null` al registrar | **TOMADA** | D-6 |
| D7 | Puerto `IPublicadorAuditoria` con adaptador *no-op* (sin MassTransit) | **TOMADA** | D-7 |
| D8 | Contrato HTTP: `POST`/`GET`/delegación; `ipOrigen` desde `RemoteIpAddress` | **TOMADA** | D-8 |
| D9 | Adaptador real reemplaza al *no-op*, puerto intacto | **TOMADA** | D-9 |

### Supuestos adicionales introducidos por el diseño (requieren confirmación en la revisión)

| # | Supuesto | Justificación | Alternativa descartada |
|---|---|---|---|
| S-1 | El `convocatoriaId` se deriva en servidor de las asignaciones o de los resultados consolidados de la postulación mediante el nuevo puerto `IConsultaContextoConflictoInteresRepository`; sin rastro local → `404 POSTULACION_SIN_CONTEXTO_EVALUACION`. | `Postulacion` no existe en `MS-POS` (UUID opaco); el body no es de confianza. | Recibir `convocatoriaId` en el body (no confiable). |
| S-2 | El evaluador solo declara si tiene asignación vigente (`PENDIENTE`/`EN_PROGRESO`/`COMPLETADA`) sobre la postulación (`422 EVALUADOR_SIN_ASIGNACION_VIGENTE`). | Evita conflictos "preventivos" sin efecto y garantiza que hay asignación que invalidar. | Permitir declaración preventiva (sin rastro de efecto, fuera de lo aprobado). |
| S-3 | Con ranking `CONFIRMADO` o con decisión de caso límite (`TieneDecisionCasoLimite == true`) se rechaza (`409 CONSOLIDACION_CERRADA`). Con `PROVISIONAL` sin decisión de caso límite, se elimina el resultado provisional dentro de la misma transacción (`IResultadoConsolidadoRepository.Eliminar`) y tras el commit se invoca `IntentarConsolidarAutomaticamenteAsync` (si quedan ≥2 definitivas y ninguna asignación pendiente, recrea el provisional limpio; si no, queda sin resultado para que `ConfirmarRanking` bloquee). | Verificado en tarea 6.1 que el consolidador real deja un provisional obsoleto cuando quedan <2 definitivas o hay asignación pendiente, lo que permitiría confirmar ranking con puntaje invalidado. | Dejar el provisional obsoleto en BD o rechazar cualquier `PROVISIONAL`. |
| S-4 | El `409 CONSOLIDACION_CERRADA` solo aplica a declaraciones de evaluador; la del coordinador no altera rankings. | La decisión 4 se refiere a invalidar evaluaciones y asignaciones. | Bloquear también al coordinador. |
| S-5 | `RF-06` (`AsignarEvaluadoresPostulacion`) rechaza evaluadores con conflicto (`EVALUADOR_CON_CONFLICTO_INTERES`) y cierra `REEMPLAZO_PENDIENTE` al asignar. | `RN-POS-04` exige evaluadores "sin `ConflictoInteres`"; sin cierre, la alerta quedaría eterna. Cambio aditivo en el handler. | Dejar RF-06 intacto (permitiría reasignar al conflictuado y la alerta nunca se cierra). |
| S-6 | `motivoJustificado`: 10 a 1000 caracteres tras `trim` (reutiliza el tope de `motivo_invalidacion`). `ipOrigen` es `varchar(45)` nulable (IPv6 máx. 45); se normaliza `MapToIPv4()` cuando aplica. | DDD solo exige "motivo"; la longitud mínima evita motivos vacíos de facto. | Sin límite mínimo. |
| S-7 | La nueva asignación de reemplazo hereda `fechaLimiteEvaluacion`; si ya venció, no se intenta reemplazo (`REEMPLAZO_PENDIENTE`). | `AsignacionEvaluacion.Crear` exige límite posterior a la asignación. | Fijar un nuevo plazo (decisión de negocio no aprobada). |
| S-8 | La delegación no valida contra Keycloak el rol del delegado; solo que no sea el declarante ni tenga conflicto sobre la postulación. | No hay cliente de identidad en `MS-POS`; `DEC-08` prohíbe acoplamientos nuevos sin necesidad. | Consultar a `MS-PLT`/Keycloak (fuera de alcance). |
| S-9 | Un fallo del publicador de auditoría se registra con `ILogger` y no revierte la declaración (fire-and-forget, `DEC-08`, sin Outbox). | Evento posterior al commit, sin outbox por decisión de arquitectura. | Publicar antes del commit (puede emitir eventos de operaciones revertidas). |

### D-1 Alcance y rol declarante (D1)

- Comando único `RegistrarConflictoInteresCommand(PostulacionId, MotivoJustificado, RolDeclaranteSolicitado?, IpOrigen?)`. El *request body* HTTP es un DTO distinto que **solo** expone `motivoJustificado` y `rolDeclarante?`; `IpOrigen` lo agrega el controlador.
- La resolución del rol es una regla de dominio pura (`ServicioRegistroConflictoInteres.ResolverRolDeclarante(bool esMiembroComite, bool esCoordinador, RolConflicto? solicitado)`), alimentada por `IRolesUsuarioActual.TieneRol` (JWT):

| Roles del JWT | `rolDeclarante` solicitado | Resultado |
|---|---|---|
| solo `MIEMBRO_COMITE` | ausente o `EVALUADOR` | `EVALUADOR` |
| solo `COORDINADOR_PROGRAMA` | ausente o `COORDINADOR` | `COORDINADOR` |
| ambos | ausente | `422 ROL_DECLARANTE_REQUERIDO` |
| ambos | `EVALUADOR`/`COORDINADOR` | el solicitado |
| cualquiera | rol no poseído | `403 ROL_DECLARANTE_NO_AUTORIZADO` |
| ninguno | — | `403 PERMISO_DENEGADO` (política) |

- Alternativa descartada: confiar en el body (violaría la restricción de seguridad aprobada).

### D-2 Bloqueos de coordinador y reutilización por RF-04 (D2)

- El puerto `IVerificadorConflictoInteresDecisor` **no cambia**. Tras `RegistrarConflictoInteres` de un coordinador, el adaptador real responde `true` cuando existe fila con `usuario_declarante_id = decisor AND convocatoria_id = @c AND postulacion_id IN (@ids)`.
- `ResolverCasoLimiteRankingCommandHandler` ya consulta el puerto: no cambia, solo cambia el adaptador registrado en DI.
- `AutorizarExcepcionEvaluadorUnicoCommandHandler` agrega **una** consulta al puerto con `postulacionIds = [PostulacionId]` y `convocatoriaId` derivado de `vigentes[0].ConvocatoriaId` o, si `vigentes.Count == 0` (por ejemplo, tras `REASIGNADA_POR_CONFLICTO`), desde `IConsultaContextoConflictoInteresRepository`, **después** de cargar las vigentes y **antes** de `ServicioExcepcionEvaluadorUnico.Autorizar`. Si no existe ningún contexto local ni asignaciones previas se conserva el comportamiento de dominio existente (`ServicioExcepcionEvaluadorUnico.Autorizar` permite `< 2` vigentes; el alcance exacto es la postulación de la excepción y no se bloquea por conflictos en otras postulaciones). Se lanza una nueva excepción `ConflictoInteresDecisorExcepcionEvaluadorUnicoException : ExcepcionReglaNegocio` (`403`, mismo código `CONFLICTO_INTERES_DECISOR`), sin reutilizar el tipo `...CasoLimite...` que nombra otro caso de uso. Se verifica antes de persistir y antes de la consolidación automática.
- **RF-04 `AnularElegibilidad` (futuro):** su handler inyectará `IVerificadorConflictoInteresDecisor` y consultará `TieneConflictoEnPostulacionesAsync(convocatoriaId, usuarioId, [postulacionId])` antes de transicionar `NO_ELEGIBLE → EN_VERIFICACION`, con la misma excepción `403 CONFLICTO_INTERES_DECISOR`. Este cambio **no** crea código de RF-04.

### D-3 Clave única de irreversibilidad (D3)

- Índice único `ux_conflictos_interes_declarante_postulacion (usuario_declarante_id, postulacion_id)`. `convocatoria_id` es contexto (coherente con DDD V7 L954, que no incluye `PostulanteId`). Se descarta `(UsuarioId, PostulanteId, ConvocatoriaId)`: ese conflicto cubriría todas las postulaciones de un mismo postulante en la convocatoria y contradice el alcance por expediente de `RN-POS-06`.
- Pre-chequeo en aplicación (`ExisteAsync`) para respuesta temprana; el índice es la garantía bajo concurrencia. `TraductorExcepcionesPersistencia` traduce la violación única de este índice a `ConflictoInteresYaDeclaradoException` (`409 CONFLICTO_INTERES_YA_DECLARADO`).

### D-4 Invalidación, transición `COMPLETADA` y consolidación cerrada (D4)

- `Evaluacion.InvalidarPorConflicto(motivo, ahora, usuarioId)`: válido desde `BORRADOR` o `ENVIADA_DEFINITIVA`; desde `INVALIDADA_POR_CONFLICTO` lanza `EvaluacionInvalidadaException` (409). Conserva `PuntajeTotalPonderado`, `FechaEnvio` y calificaciones; el `CHECK` existente de `evaluaciones` ya admite el estado invalidado (`motivo_invalidacion` no vacío), por lo que **no requiere migración sobre esa tabla**.
- `AsignacionEvaluacion.ReasignarPorConflicto(ahora, usuarioId)`: válido desde `Pendiente`, `EnProgreso` y `Completada`; desde `ReasignadaPorConflicto` lanza `AsignacionNoEvaluableException`.
- **Reconciliación explícita frente a DDD V7 L1635:** el DDD indica `Desde PENDIENTE o EN_PROGRESO → REASIGNADA_POR_CONFLICTO`. `RN-POS-06` (L1690) exige "invalida su evaluación previa", lo que incluye una evaluación ya enviada (asignación `COMPLETADA`). Prevalece la regla de negocio `RN-POS-06` y se amplía el origen de la transición a `COMPLETADA`; el resto de la máquina de estados se conserva. Acción de seguimiento (fuera de este cambio): actualizar DDD V7 L1635 a `PENDIENTE`, `EN_PROGRESO` o `COMPLETADA → REASIGNADA_POR_CONFLICTO`, con autorización explícita.
- **Consolidación cerrada:** el handler consulta `IResultadoConsolidadoRepository.ObtenerParaActualizarPorPostulacionAsync`; si existe y (`EstadoConfirmacionRanking == Confirmado` o `TieneDecisionCasoLimite`) → `ConsolidacionCerradaException` (`409 CONSOLIDACION_CERRADA`) antes de mutar nada. Si existe en `Provisional` sin decisión de caso límite, se elimina dentro de la misma transacción mediante el método aditivo `IResultadoConsolidadoRepository.Eliminar(resultado)` y, tras el commit, se invoca `IntentarConsolidarAutomaticamenteAsync` (S-3).

### D-5 Reasignación automática y `REEMPLAZO_PENDIENTE` (D5)

- Nuevo servicio de dominio puro `ServicioRegistroConflictoInteres.RegistrarDeEvaluador(...)` que orquesta: (1) `ConflictoInteres.Registrar`, (2) `asignacion.ReasignarPorConflicto`, (3) `evaluacion?.InvalidarPorConflicto`, (4) selección del reemplazo, y devuelve un `ResultadoRegistroConflicto` (conflicto, asignación reasignada, evaluación invalidada?, asignación de reemplazo?).
- La selección **reutiliza** `ServicioAsignacionEvaluadores`: se extrae `OrdenarCandidatos` (hoy dentro de `SeleccionarAutomatico`) y se añade el método no lanzador `ProponerReemplazo(comite, postulacionId, vigentes, cargaPorMiembro, usuariosExcluidos, ahora, fechaLimite, usuarioId)` que retorna `AsignacionEvaluacion?`. Es un cambio **aditivo**: la firma de `Asignar` solo gana un parámetro opcional final `usuariosExcluidos` (RF-06 lo usa para S-5). Se evita usar `EvaluadoresInsuficientesException` como control de flujo.
- Exclusiones: declarante, evaluadores con `ConflictoInteres` sobre la postulación (consulta `ListarUsuariosConConflictoPorPostulacionAsync`), y los evaluadores con asignación vigente (ya excluidos por el servicio). Orden: menor carga abierta, luego `FechaAsignacion`, luego `Id` (determinista, ya existente).
- Sin candidato o fecha límite vencida (S-7) → `EstadoSeguimiento = REEMPLAZO_PENDIENTE`, `asignacionReemplazoId = null`; la declaración **no** se aborta. Con reemplazo → `REEMPLAZADO`.
- Atomicidad: conflicto, asignación reasignada, evaluación invalidada y reemplazo se confirman con un único `IUnitOfWork.GuardarCambiosAsync`. Concurrencia: `version` (`C1`) en asignación/evaluación y el índice único parcial de evaluador vigente (`C5`) hacen que dos reemplazos simultáneos del mismo candidato produzcan `409 CONFLICTO_CONCURRENCIA` sin datos parciales (la transacción perdedora se reintenta desde el cliente).
- Cierre posterior (S-5): `AsignarEvaluadoresPostulacion` llama a `ConflictoInteres.MarcarReemplazado(asignacionId, ...)` en los pendientes más antiguos.

### D-6 Delegación del coordinador (D6)

- `ConflictoInteres.AsignarDelegado(usuarioDelegadoId, tipoDelegado, ahora, usuarioActorId)`: solo para `rolDeclarante = COORDINADOR` en `DELEGACION_PENDIENTE` (si no: `422 CONFLICTO_NO_REQUIERE_DELEGACION`; si ya `DELEGADO`: `409 DELEGACION_YA_ASIGNADA`); el delegado no puede ser el declarante ni tener conflicto sobre la postulación (`422 DELEGADO_INVALIDO`).
- Autorización: política `GestionDelegacionConflictoInteres` = `DIRECCION` o `COORDINADOR_PROGRAMA`; el handler rechaza con `403 CONFLICTO_INTERES_DECISOR` al invocador que sea el declarante o tenga conflicto sobre esa postulación (verificado con el mismo puerto).
- No amplía el modelo de roles: `tipoDelegado` ∈ {`COORDINADOR`, `DIRECCION`} (DDD V7 `RN-POS-06`: "otro coordinador o Dirección").

### D-7 Auditoría RF-35 y adaptador temporal (D7)

- Puerto `IPublicadorAuditoria` en `Application/Auditoria/Interfaces/` con operaciones específicas (estilo SDK, `ascenso-testing-ddd` §4.2): `PublicarConflictoInteresRegistradoAsync(EventoConflictoInteresRegistrado, ct)` y `PublicarDelegadoConflictoAsignadoAsync(EventoDelegadoConflictoAsignado, ct)`.
- Payload (`record`, sin PII): `Accion`, `ConflictoInteresId`, `PostulacionId`, `ConvocatoriaId`, `UsuarioActorId`, `RolDeclarante`, `MotivoJustificado`, `IpOrigen`, `EstadoSeguimiento`, `AsignacionReasignadaId?`, `AsignacionReemplazoId?`, `FechaUtc`. Sin nombres, cédula, ingresos ni datos socioeconómicos (`RN-PLT-05`). `motivoJustificado` es texto libre del declarante: se documenta que el cliente no debe incluir PII (advertencia en el contrato HTTP).
- Adaptador temporal `PublicadorAuditoriaSinOperacion` (Infrastructure/Adapters), registrado en DI.
- **Techo conocido:** descarta los eventos; RF-35 **no** queda cubierto extremo a extremo hacia `MS-AUD` (`RegistroAuditoria` inmutable de `RN-AUD-01`). La única evidencia durable es la tabla `conflictos_interes`.
- **Condición exacta de reemplazo:** reemplazar por un adaptador MassTransit/RabbitMQ (`DEC-08`) cuando (a) se autorice explícitamente agregar los paquetes y actualizar `packages.lock.json`, y (b) `MS-AUD` exponga el consumidor del evento (con *Idempotent Inbox*). El reemplazo es solo un cambio de registro DI y un nuevo adaptador; el puerto y los handlers no cambian.
- Regla de los dos adaptadores: el puerto está justificado por el adaptador temporal y el real previsto por `DEC-08`, más el doble de frontera en `Application.Tests`.

### D-8 Contrato HTTP y seguridad (D8)

Rutas en kebab-case/plural bajo `Api/Controllers/v1/ConflictosInteresController.cs`. Autorización por rol (no PBAC) en `PoliticasAutorizacionConflictosInteres`. Errores como `ProblemDetails` con `codigo`, igual que el resto del servicio.

| Operación | Método y ruta | Roles | Cuerpo / query | Respuestas |
|---|---|---|---|---|
| Registrar | `POST /api/v1/postulaciones/{postulacionId}/conflictos-interes` | `MIEMBRO_COMITE`, `COORDINADOR_PROGRAMA` | `{ "motivoJustificado": string, "rolDeclarante"?: "EVALUADOR"\|"COORDINADOR" }` | `201` + `Location`, `400`, `401`, `403`, `404`, `409`, `422` |
| Consultar por postulación | `GET /api/v1/postulaciones/{postulacionId}/conflictos-interes` | `MIEMBRO_COMITE` (solo propios), `COORDINADOR_PROGRAMA`, `DIRECCION` | — | `200` lista (acotada), `401`, `403` |
| Listar alertas | `GET /api/v1/conflictos-interes?convocatoriaId=&estadoSeguimiento=&pagina=&tamano=` | `COORDINADOR_PROGRAMA`, `DIRECCION` | `1 <= tamano <= 100` | `200` paginado, `400`, `401`, `403` |
| Delegar | `POST /api/v1/postulaciones/{postulacionId}/conflictos-interes/{conflictoId}/delegacion` | `DIRECCION`, `COORDINADOR_PROGRAMA` (sin conflicto) | `{ "usuarioDelegadoId": guid, "tipoDelegado": "COORDINADOR"\|"DIRECCION" }` | `200`, `400`, `401`, `403`, `404`, `409`, `422` |

`ConflictoInteresDto`: `id`, `postulacionId`, `convocatoriaId`, `usuarioDeclaranteId`, `rolDeclarante`, `motivoJustificado`, `fechaDeclaracion`, `estadoSeguimiento`, `asignacionReasignadaId?`, `asignacionReemplazoId?`, `usuarioReemplazoDelegadoId?`, `tipoDelegado?`, `fechaDelegacion?`, `irreversible`, `version`. **No** incluye `ipOrigen` ni PII.

Catálogo de errores nuevos (`ExcepcionReglaNegocio` / `ExcepcionEntidadNoEncontrada` existentes como base): `CONFLICTO_INTERES_YA_DECLARADO` 409, `CONSOLIDACION_CERRADA` 409, `DELEGACION_YA_ASIGNADA` 409, `ROL_DECLARANTE_NO_AUTORIZADO` 403, `CONFLICTO_INTERES_DECISOR` 403 (reutilizado), `ROL_DECLARANTE_REQUERIDO` 422, `EVALUADOR_SIN_ASIGNACION_VIGENTE` 422, `EVALUADOR_CON_CONFLICTO_INTERES` 422, `CONFLICTO_NO_REQUIERE_DELEGACION` 422, `DELEGADO_INVALIDO` 422, `POSTULACION_SIN_CONTEXTO_EVALUACION` 404, `CONFLICTO_INTERES_NO_ENCONTRADO` 404. Antes de codificar se verifica en `Domain/Excepciones/` la base real de cada tipo.

`ipOrigen`: el controlador lee `HttpContext.Connection.RemoteIpAddress` (normalizada con `MapToIPv4()` si es IPv4 mapeada), lo coloca en el comando y se ignora cualquier campo `ipOrigen` del body. Detrás de proxy/Gateway depende de que el pipeline ya tenga *Forwarded Headers* configurado; este cambio no lo modifica (riesgo documentado).

### D-9 Adaptador real (D9)

- `VerificadorConflictoInteresDecisor` (Infrastructure/Adapters) implementa `IVerificadorConflictoInteresDecisor` con `AsNoTracking().AnyAsync(...)` usando el índice único (prefijo `usuario_declarante_id`). Conserva las validaciones de argumentos del adaptador previo.
- Se **elimina** `VerificadorConflictoInteresDecisorSinOperacion` y su prueba (*replace, don't layer*); el registro DI pasa al adaptador real. El puerto no se toca.

### Modelo de dominio

```mermaid
classDiagram
  class ConflictoInteres {
    <<AggregateRoot>>
    +Guid Id
    +Guid PostulacionId
    +Guid ConvocatoriaId
    +Guid UsuarioDeclaranteId
    +RolConflicto RolDeclarante
    +string MotivoJustificado
    +DateTimeOffset FechaDeclaracion
    +string? IpOrigen
    +bool Irreversible
    +EstadoSeguimientoConflictoInteres EstadoSeguimiento
    +Guid? AsignacionReasignadaId
    +Guid? AsignacionReemplazoId
    +Guid? UsuarioReemplazoDelegadoId
    +TipoDelegado? TipoDelegado
    +DateTimeOffset? FechaDelegacion
    +Guid? DelegadoPorUsuarioId
    +Registrar(...)$ ConflictoInteres
    +MarcarReemplazado(asignacionId)
    +AsignarDelegado(usuarioDelegadoId, tipo, ahora, actorId)
  }
  class AsignacionEvaluacion {
    +ReasignarPorConflicto(ahora, actorId)
  }
  class Evaluacion {
    +InvalidarPorConflicto(motivo, ahora, actorId)
  }
  class ServicioRegistroConflictoInteres {
    <<DomainService>>
    +ResolverRolDeclarante(...)
    +RegistrarDeEvaluador(...)
    +RegistrarDeCoordinador(...)
  }
  ServicioRegistroConflictoInteres ..> ConflictoInteres
  ServicioRegistroConflictoInteres ..> AsignacionEvaluacion
  ServicioRegistroConflictoInteres ..> Evaluacion
  ServicioRegistroConflictoInteres ..> ServicioAsignacionEvaluadores : reutiliza
  ConflictoInteres ..> AsignacionEvaluacion : por Id
```

Enums nuevos (en `CodigoEnum`, `VARCHAR` mayúsculas): `RolConflicto` (`EVALUADOR`, `COORDINADOR`), `EstadoSeguimientoConflictoInteres` (`REEMPLAZADO`, `REEMPLAZO_PENDIENTE`, `DELEGACION_PENDIENTE`, `DELEGADO`), `TipoDelegado` (`COORDINADOR`, `DIRECCION`). Máquina de estados de `EstadoSeguimiento`: evaluador `REEMPLAZO_PENDIENTE → REEMPLAZADO` (o nace `REEMPLAZADO`); coordinador `DELEGACION_PENDIENTE → DELEGADO`; todos los demás saltos inválidos.

Puertos nuevos (ISP): `IConflictoInteresRepository` (`AgregarAsync`, `ObtenerPorIdAsync`, `ObtenerParaActualizarPorIdAsync`, `ExisteAsync(usuario, postulacion)`, `ListarPorPostulacionAsync`, `ListarUsuariosConConflictoPorPostulacionAsync`, `ListarPendientesReemplazoPorPostulacionAsync`, `ListarPaginadoAsync`) e `IConsultaContextoConflictoInteresRepository` (`ObtenerConvocatoriaIdPorPostulacionAsync`). Extensión aditiva (retrocompatible) en `IResultadoConsolidadoRepository`: `Eliminar(ResultadoConsolidadoRanking)` (S-3). En Application: `IPublicadorAuditoria`.

### Tabla e índices SQL (esquema `postulaciones`)

Nombres y tipos finales los fija la migración generada; la intención es:

```sql
CREATE TABLE postulaciones.conflictos_interes (
  id                           uuid         NOT NULL,
  postulacion_id               uuid         NOT NULL,
  convocatoria_id              uuid         NOT NULL,
  usuario_declarante_id        uuid         NOT NULL,
  rol_declarante               varchar(20)  NOT NULL,
  motivo_justificado           varchar(1000) NOT NULL,
  fecha_declaracion            timestamptz  NOT NULL,
  ip_origen                    varchar(45)  NULL,
  irreversible                 boolean      NOT NULL DEFAULT true,
  estado_seguimiento           varchar(30)  NOT NULL,
  asignacion_reasignada_id     uuid         NULL,
  asignacion_reemplazo_id      uuid         NULL,
  usuario_reemplazo_delegado_id uuid        NULL,
  tipo_delegado                varchar(20)  NULL,
  fecha_delegacion             timestamptz  NULL,
  delegado_por_usuario_id      uuid         NULL,
  -- columnas de auditoría y version heredadas de AggregateRoot (misma convención que las demás tablas)
  CONSTRAINT pk_conflictos_interes PRIMARY KEY (id),
  CONSTRAINT fk_conflictos_interes_asignacion_reasignada FOREIGN KEY (asignacion_reasignada_id) REFERENCES postulaciones.asignaciones_evaluacion (id),
  CONSTRAINT fk_conflictos_interes_asignacion_reemplazo  FOREIGN KEY (asignacion_reemplazo_id)  REFERENCES postulaciones.asignaciones_evaluacion (id),
  CONSTRAINT ck_conflictos_interes_irreversible CHECK (irreversible = true),
  CONSTRAINT ck_conflictos_interes_rol CHECK (rol_declarante IN ('EVALUADOR','COORDINADOR')),
  CONSTRAINT ck_conflictos_interes_estado CHECK (estado_seguimiento IN ('REEMPLAZADO','REEMPLAZO_PENDIENTE','DELEGACION_PENDIENTE','DELEGADO')),
  CONSTRAINT ck_conflictos_interes_motivo CHECK (length(btrim(motivo_justificado)) >= 10),
  CONSTRAINT ck_conflictos_interes_tipo_delegado CHECK (tipo_delegado IS NULL OR tipo_delegado IN ('COORDINADOR','DIRECCION')),
  CONSTRAINT ck_conflictos_interes_coherencia CHECK (
       (rol_declarante = 'EVALUADOR'   AND asignacion_reasignada_id IS NOT NULL AND estado_seguimiento IN ('REEMPLAZADO','REEMPLAZO_PENDIENTE')
          AND tipo_delegado IS NULL AND usuario_reemplazo_delegado_id IS NULL AND fecha_delegacion IS NULL AND delegado_por_usuario_id IS NULL
          AND ((estado_seguimiento = 'REEMPLAZADO' AND asignacion_reemplazo_id IS NOT NULL) OR (estado_seguimiento = 'REEMPLAZO_PENDIENTE' AND asignacion_reemplazo_id IS NULL)))
    OR (rol_declarante = 'COORDINADOR' AND asignacion_reasignada_id IS NULL AND asignacion_reemplazo_id IS NULL
          AND ((estado_seguimiento = 'DELEGACION_PENDIENTE' AND tipo_delegado IS NULL AND usuario_reemplazo_delegado_id IS NULL AND fecha_delegacion IS NULL AND delegado_por_usuario_id IS NULL)
            OR (estado_seguimiento = 'DELEGADO' AND tipo_delegado IS NOT NULL AND usuario_reemplazo_delegado_id IS NOT NULL AND fecha_delegacion IS NOT NULL AND delegado_por_usuario_id IS NOT NULL)))
  )
);
CREATE UNIQUE INDEX ux_conflictos_interes_declarante_postulacion ON postulaciones.conflictos_interes (usuario_declarante_id, postulacion_id);
CREATE INDEX ix_conflictos_interes_postulacion ON postulaciones.conflictos_interes (postulacion_id);
CREATE INDEX ix_conflictos_interes_convocatoria_estado ON postulaciones.conflictos_interes (convocatoria_id, estado_seguimiento, fecha_declaracion);
```

Notas: las columnas anulables en el `CHECK` de coherencia evalúan `NULL` de forma explícita (`IS NULL`/`IS NOT NULL`) para no depender de la lógica trivaluada ni del orden alfabético de evaluación de `CHECK`. Sin `ON DELETE CASCADE`. `evaluaciones` y `asignaciones_evaluacion` no requieren cambios de esquema (ya admiten los estados). La migración es **nueva** (`...ConflictosInteres`), sin editar migraciones previas; si el generador emite `new[] { ... }` se reemplaza por `[...]` (`CA1861`) y se verifica `dotnet ef migrations has-pending-model-changes`.

### Flujo del comando (Humble Object)

```mermaid
sequenceDiagram
  participant C as ConflictosInteresController
  participant H as RegistrarConflictoInteresCommandHandler
  participant D as ServicioRegistroConflictoInteres
  participant R as Repositorios (puertos)
  participant U as IUnitOfWork
  participant A as IPublicadorAuditoria
  C->>H: comando (motivo, rol?, IpOrigen del servidor)
  H->>R: contexto (convocatoria), consolidado, asignaciones, evaluación, comité, carga, conflictos
  H->>D: ResolverRolDeclarante + Registrar...
  D-->>H: ResultadoRegistroConflicto
  H->>R: agregar conflicto / reemplazo
  H->>U: GuardarCambiosAsync (una transacción)
  H->>A: publicar evento (post-commit, sin PII)
  H-->>C: ConflictoInteresDto
```

## Risks / Trade-offs

- [Recálculo con `PROVISIONAL` deja resultado obsoleto si quedan <2 evaluaciones definitivas] → tarea de verificación con escenario en Application/Integración; si el consolidador no lo retira, se escala antes de continuar (no se parcha en silencio).
- [`motivoJustificado` puede contener PII escrita por el usuario y viaja en el evento de auditoría] → es requisito aprobado; se documenta en el contrato HTTP y `MS-AUD` aplicará su propia anonimización.
- [Adaptador de auditoría *no-op* no entrega a `MS-AUD`] → techo y condición de reemplazo en D-7; evidencia durable local en `conflictos_interes`.
- [Eventos post-commit sin Outbox pueden perderse] → aceptado por `DEC-08`; el fallo se registra y no revierte la declaración (S-9).
- [Ampliar `COMPLETADA → REASIGNADA_POR_CONFLICTO` contradice DDD V7 L1635] → reconciliación documentada en D-4; actualización del DDD como seguimiento autorizado.
- [`ipOrigen` incorrecta tras proxy] → depende de *Forwarded Headers* existentes; se prueba con `RemoteIpAddress` simulada y se deja nulable.
- [Contención al elegir el mismo reemplazo] → `C1` + índice único parcial + `409` reintentable.
- [Cambios en `ServicioAsignacionEvaluadores` y handler de RF-06] → solo aditivos (parámetro opcional final, método nuevo); las 1,5k+ pruebas previas y `ArchitectureTests` deben seguir en verde.
- [Coordinador sin asignación local puede declarar sobre postulación sin contexto] → se responde `404 POSTULACION_SIN_CONTEXTO_EVALUACION` (S-1) hasta que exista el agregado `Postulacion`.

## Migration Plan

1. Aplicar la migración nueva (tabla `conflictos_interes`); no hay backfill (no hay conflictos previos).
2. Desplegar con el adaptador real registrado; el *no-op* de verificador desaparece, por lo que el bloqueo es efectivo desde el primer conflicto declarado.
3. Rollback: revertir despliegue y la migración (`Down` elimina la tabla); como la tabla es nueva y no hay otros consumidores, es seguro mientras no existan conflictos reales. Con conflictos reales, el rollback implica perder la evidencia: preferir *roll-forward*.

## Open Questions

- Ninguna que cambie especificaciones, enfoque o tareas. Los supuestos S-1 a S-9 se listan para confirmación en la revisión; cualquier ajuste se resuelve con `openspec-update-change`.
