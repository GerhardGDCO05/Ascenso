# Tasks

> Fase de planificación: ninguna tarea está iniciada. Cada rebanada sigue TDD vertical (Rojo → Verde → Refactor) con la arquitectura de pruebas en 3 capas (`Test → TestApi → ObjectMother`), sin *horizontal slicing*. Reglas transversales: `Domain` sin mocks; `Application.Tests` solo dobles en puertos de frontera, con `await` en todo `Received`/`DidNotReceive` y verificación de no-persistencia en fallos; reloj por `TimeProvider`; `CancellationToken` propagado; cero paquetes NuGet nuevos.

## Bloque 1 — Dominio + Aplicación + pruebas en 3 capas

### 1. Vocabulario de prueba y esqueleto del dominio

- [x] 1.1 Crear enums `RolConflicto`, `EstadoSeguimientoConflictoInteres`, `TipoDelegado` (con `CodigoEnum`, valores en mayúsculas) y verificar que `ArchitectureTests` sigue verde.
- [x] 1.2 Diseñar primero el vocabulario: `ConflictoInteresMother` (`DeEvaluador()`, `DeCoordinador()`, `ReemplazoPendiente()`, `Delegado()`), reutilizar `AsignacionEvaluacionMother`/`EvaluacionMother`/`ComiteEvaluadorMother` existentes, y `RegistrarConflictoInteresTestApi` (`Dado...`, `Cuando...`, `Entonces...`); verificar que compilan y que un test de humo de la TestApi pasa en rojo→verde con la primera rebanada.

### 2. Rebanada A — Evaluador declara, asignación pendiente, reemplazo automático (tracer bullet)

- [x] 2.1 Test (Domain): escenarios «Evaluador con asignación pendiente sin evaluación» y «Reasignación automática con candidato elegible». Implementar `ConflictoInteres.Registrar`, `AsignacionEvaluacion.ReasignarPorConflicto` (`Pendiente`/`EnProgreso`), la extracción `OrdenarCandidatos` y `ServicioAsignacionEvaluadores.ProponerReemplazo`, más `ServicioRegistroConflictoInteres.RegistrarDeEvaluador`; verificar `dotnet test` de `Domain.Tests` en verde.
- [x] 2.2 Test (Application): `RegistrarConflictoInteresCommandHandler` + validador + puertos nuevos `IConflictoInteresRepository` e `IConsultaContextoConflictoInteresRepository`; verificar persistencia en una sola llamada a `GuardarCambiosAsync` y respuesta con `ConflictoInteresDto` (sin `ipOrigen`).

### 3. Rebanada B — Invalidación de borrador y evaluación enviada; transición `COMPLETADA`

- [x] 3.1 Test (Domain): «Evaluador con borrador en curso», «Evaluador con evaluación definitiva ya enviada» (puntaje `80.00` conservado), «Asignación completada reasignada por conflicto», «Asignación ya reasignada no admite nuevas transiciones» y «Una evaluación invalidada no puede invalidarse de nuevo». Implementar `Evaluacion.InvalidarPorConflicto` y ampliar `ReasignarPorConflicto` a `Completada`; verificar tests de dominio y de transiciones existentes en verde.
- [x] 3.2 Test (Application): el handler invalida la evaluación del declarante (cargada con el puerto existente `ObtenerParaActualizarPorAsignacionAsync`); verificar que `Evaluacion` y asignación se persisten juntas.

### 4. Rebanada C — Sin candidato elegible: `REEMPLAZO_PENDIENTE`

- [x] 4.1 Test (Domain): «Sin candidato elegible», «Fecha límite vencida», «El candidato con conflicto propio no es reasignable» y «Selección balanceada del reemplazo»; verificar que el conflicto nace `REEMPLAZO_PENDIENTE`/`REEMPLAZADO` según corresponda sin lanzar `EvaluadoresInsuficientesException`.
- [x] 4.2 Test (Application): el handler no aborta, persiste el conflicto y devuelve `201` con `REEMPLAZO_PENDIENTE`; verificar persistencia y ausencia de nuevas asignaciones.

### 5. Rebanada D — Rol derivado del JWT, duplicados y validaciones de entrada

- [x] 5.1 Test (Domain): tabla de `ResolverRolDeclarante` (un rol, ambos roles, rol no poseído) con `[Theory]`; verificar `ROL_DECLARANTE_REQUERIDO` y `ROL_DECLARANTE_NO_AUTORIZADO`.
- [x] 5.2 Test (Application): validador del comando (motivo 10–1000 tras `trim`, `IpOrigen` ≤ 45), pre-chequeo `ExisteAsync` → `ConflictoInteresYaDeclaradoException`, `POSTULACION_SIN_CONTEXTO_EVALUACION`, `EVALUADOR_SIN_ASIGNACION_VIGENTE`; verificar que en cada fallo no se persiste ni se publica.

### 6. Rebanada E — Consolidación cerrada y recálculo provisional

- [x] 6.1 Test (Application): ranking `CONFIRMADO` o `TieneDecisionCasoLimite == true` → `ConsolidacionCerradaException` (409) sin cambios; ranking `PROVISIONAL` sin caso límite → elimina el resultado provisional en la misma transacción (`IResultadoConsolidadoRepository.Eliminar` aditivo) y solicita `IntentarConsolidarAutomaticamenteAsync` una vez tras el commit. Verificar con el consolidador real en pruebas de aplicación (S-3 resuelto) que con `< 2` evaluaciones definitivas (o con asignación pendiente) no queda resultado provisional obsoleto y con `>= 2` definitivas sin pendientes se recrea limpio.

### 7. Rebanada F — Coordinador declara y bloqueo real de facultades

- [x] 7.1 Test (Domain/Application): `RegistrarDeCoordinador` nace `DELEGACION_PENDIENTE` con `usuarioReemplazoDelegadoId`/`tipoDelegado` nulos y sin tocar asignaciones; verificar escenarios «Registro de conflicto de coordinador».
- [x] 7.2 Test (Application): `AutorizarExcepcionEvaluadorUnicoCommandHandler` consulta `IVerificadorConflictoInteresDecisor` con `[PostulacionId]` y `convocatoriaId` de las vigentes, lanza `ConflictoInteresDecisorExcepcionEvaluadorUnicoException` (403, `CONFLICTO_INTERES_DECISOR`) antes de persistir/consolidar, no consulta si no hay vigentes y no bloquea otra postulación. Mantener intactos los tests previos del handler.
- [x] 7.3 Confirmar con un test de aplicación existente/ajustado que `ResolverCasoLimiteRanking` mantiene su `403` con el puerto real (sin cambios de handler) y documentar en el log del cambio que RF-04 reutilizará el puerto.

### 8. Rebanada G — Delegación del coordinador inhabilitado

- [x] 8.1 Test (Domain): `AsignarDelegado` (éxito, `DELEGACION_YA_ASIGNADA`, `CONFLICTO_NO_REQUIERE_DELEGACION`, `DELEGADO_INVALIDO`); verificar la máquina de estados `DELEGACION_PENDIENTE → DELEGADO`.
- [x] 8.2 Test (Application): `AsignarDelegadoConflictoInteresCommandHandler` (404 si el conflicto no pertenece a la postulación; `403 CONFLICTO_INTERES_DECISOR` si el invocador es el declarante o tiene conflicto; delegado con conflicto → `422`); verificar persistencia única y no-persistencia en fallos.

### 9. Rebanada H — RF-06: exclusión de evaluadores con conflicto y cierre de pendientes

- [x] 9.1 Test (Domain): parámetro opcional `usuariosExcluidos` en `ServicioAsignacionEvaluadores.Asignar`; selección manual con conflicto → `EvaluadorConConflictoInteresException`; selección automática omite conflictuados; `EVALUACIONES_INSUFICIENTES` cuando no alcanzan. Verificar que todos los tests previos de `ServicioAsignacionEvaluadores` siguen verdes.
- [x] 9.2 Test (Application): `AsignarEvaluadoresPostulacionCommandHandler` consulta los usuarios con conflicto y cierra `REEMPLAZO_PENDIENTE` (`MarcarReemplazado`, más antiguo primero, sin exceder las asignaciones nuevas) en la misma transacción; verificar escenarios «Asignación manual cierra un reemplazo pendiente» y «Más asignaciones nuevas que conflictos pendientes».

### 10. Rebanada I — Auditoría RF-35 sin PII

- [x] 10.1 Test (Application): eventos `CONFLICTO_INTERES_REGISTRADO` y `DELEGADO_CONFLICTO_ASIGNADO` con `motivoJustificado`, `ipOrigen`, ids y sin PII; `await Received(1)` tras el commit, `DidNotReceive` ante rechazo, y fallo del publicador sin revertir (log, `201`). Crear `IPublicadorAuditoria` y los `record` de evento; verificar que el payload no incluye campos socioeconómicos.

### 11. Rebanada J — Consultas

- [x] 11.1 Test (Application): `ObtenerConflictosInteresPostulacionQuery` (el evaluador solo ve los propios; coordinador/dirección ven todos) y `ListarConflictosInteresQuery` (paginado `1 <= tamano <= 100`, filtro por `convocatoriaId` y `estadoSeguimiento`, orden `fechaDeclaracion ASC`); verificar escenarios de consulta y `400` por tamaño inválido.

### 12. Cierre del Bloque 1

- [x] 12.1 Ejecutar `dotnet build --configuration Release` (0 advertencias/errores), `dotnet test` de `Domain.Tests`, `Application.Tests` y `ArchitectureTests`, y `dotnet format --verify-no-changes --no-restore --include <rutas nuevas/modificadas>`; verificar trazabilidad escenario → test por capa sin duplicados triviales ni `if` en tests (checklist de `ascenso-testing-ddd` §8, puntos 1–4).

## Bloque 2 — Infraestructura + API + pruebas de integración (Testcontainers PostgreSQL)

> Requiere el Bloque 1 en verde. Las pruebas de este bloque usan PostgreSQL real con las migraciones reales; prohibido `UseInMemoryDatabase`/SQLite.

### 13. Persistencia EF Core y migración

- [x] 13.1 Crear `ConflictoInteresConfiguracion` (tabla `postulaciones.conflictos_interes`, enums `VARCHAR`, `timestamptz`, `CHECK`, índice único `(usuario_declarante_id, postulacion_id)` e índices de consulta, FKs sin cascada, `version`) y registrar el `DbSet`; verificar que el modelo compila.
- [x] 13.2 Generar la migración nueva `ConflictosInteres` (sin editar migraciones previas), reemplazar `new[] { ... }` por `[...]` si dispara `CA1861`, y verificar `dotnet ef migrations has-pending-model-changes` sin pendientes y `dotnet build --configuration Release` limpio.
- [x] 13.3 Prueba de integración de migración (`MigracionConflictosInteresTests`, estilo de las existentes): tabla, columnas, índices y `CHECK` presentes y `Down` revierte; verificar en verde.

### 14. Repositorios, adaptadores y DI

- [x] 14.1 Implementar `ConflictoInteresRepository` (lecturas con `AsNoTracking`, paginación) e `ConsultaContextoConflictoInteresRepository` (convocatoria desde asignaciones o resultados consolidados); verificar con pruebas de repositorio sobre PostgreSQL real.
- [x] 14.2 Implementar `VerificadorConflictoInteresDecisor` real, eliminar `VerificadorConflictoInteresDecisorSinOperacion` y su prueba (*replace, don't layer*), e implementar `PublicadorAuditoriaSinOperacion` documentando techo y condición de reemplazo (`DEC-08`) en comentario breve; verificar con pruebas del adaptador real (conflicto en grupo, ajeno al grupo, otra convocatoria).
- [x] 14.3 Registrar en `DependencyInjection` (repositorios, verificador real, publicador no-op, adaptador `IRegistradorFalloAuditoria` sobre `ILogger`, handlers) y traducir la violación del índice único en `TraductorExcepcionesPersistencia` a `ConflictoInteresYaDeclaradoException`; verificar `InyeccionDependenciasTests` y la traducción con un test de integración.
- [x] 14.4 Extender `AsignacionEvaluacionRepository`/consultas de RF-06 solo con métodos aditivos necesarios (usuarios con conflicto, pendientes por postulación) e implementar `ResultadoConsolidadoRepository.Eliminar` en EF Core (S-3); verificar que las pruebas previas de repositorios siguen verdes y probar la eliminación del provisional sobre PostgreSQL real.

### 15. API y seguridad

- [x] 15.1 Crear `PoliticasAutorizacionConflictosInteres` (registro: `MIEMBRO_COMITE` o `COORDINADOR_PROGRAMA`; consulta: + `DIRECCION`; alertas y delegación: `COORDINADOR_PROGRAMA` o `DIRECCION`) siguiendo el estilo de `PoliticasAutorizacionAsignaciones`, reutilizando `ManejadorResultadoAutorizacionRubricas` para `403 PERMISO_DENEGADO`; verificar con `AutorizacionConflictosInteresTests`.
- [x] 15.2 Crear `ConflictosInteresController` con las 4 rutas del diseño, DTO de request que **no** incluye `ipOrigen`, y lectura de `HttpContext.Connection.RemoteIpAddress` (`MapToIPv4`) en el servidor; mapear nuevas excepciones a `ProblemDetails` con `codigo`; verificar contratos en `SwaggerApiTests` y `ConflictosInteresControllerTests` (201+`Location`, 400, 401, 403, 404, 409, 422).
- [x] 15.3 Verificar en integración que `ipOrigen` persistida proviene de la conexión y que un `ipOrigen` en el body se ignora, y que ninguna respuesta expone `ipOrigen`.

### 16. Pruebas de integración de comportamiento y concurrencia

- [x] 16.1 Flujo completo evaluador sobre PostgreSQL real: asignación `COMPLETADA` + evaluación `ENVIADA_DEFINITIVA` → declaración → asignación `REASIGNADA_POR_CONFLICTO`, evaluación `INVALIDADA_POR_CONFLICTO` con puntaje conservado, reemplazo creado; y variante `REEMPLAZO_PENDIENTE`; verificar atomicidad (rollback completo ante fallo).
- [x] 16.2 Concurrencia real con `Task.WhenAll` y `IServiceScope`/`DbContext` independientes: declaraciones duplicadas del mismo usuario (una `201`, otra `409 CONFLICTO_INTERES_YA_DECLARADO`), dos declaraciones que compiten por el mismo reemplazo (`C1`/`C5`, `409 CONFLICTO_CONCURRENCIA` sin datos parciales) y delegaciones simultáneas.
- [x] 16.3 `CHECK` de coherencia y `irreversible = true` probados con inserciones directas inválidas (filas parcialmente nulas incluidas) contra PostgreSQL real; verificar rechazo.
- [x] 16.4 Integración de bloqueos: coordinador con conflicto recibe `403 CONFLICTO_INTERES_DECISOR` en `excepcion-evaluador-unico` y en la resolución de casos límite de RF-10 (con adaptador real), sin bloqueo en otra postulación; `409 CONSOLIDACION_CERRADA` con ranking `CONFIRMADO`.
- [x] 16.5 Delegación e2e (`DIRECCION` y otro coordinador, `409 DELEGACION_YA_ASIGNADA`, `403` al declarante) y RF-06 e2e (`EVALUADOR_CON_CONFLICTO_INTERES`, cierre de `REEMPLAZO_PENDIENTE`).

### 17. Verificación final

- [x] 17.1 Ejecutar `dotnet restore --locked-mode` (sin cambios en `packages.lock.json`), `dotnet build --configuration Release` (0 advertencias/errores), `dotnet test` de toda la solución en verde, `dotnet format --verify-no-changes --no-restore --include <rutas nuevas/modificadas>` y `ascenso-code-review`; confirmar cero archivos modificados fuera de `Apps/services/ms-postulaciones/` y de este cambio. *(Nota: `ascenso-code-review` y sus correcciones quirúrgicas completadas y validadas con `1,725/1,725` pruebas en verde.)*

## Workflow follow-up

- Con autorización posterior: actualizar DDD V7 L1635 (origen `COMPLETADA`), marcar RF-39 en `openspec/roadmaps/por_integrante.md` y `por_microservicio.md`, y documentar contratos en `docs/contratos/` si se solicita.
- Sincronizar specs y archivar el cambio tras la revisión (`openspec-sync-specs`, `openspec-archive-change`).
- Seguimiento diferido: reemplazar `PublicadorAuditoriaSinOperacion` por el adaptador MassTransit/RabbitMQ hacia `MS-AUD` cuando se autoricen los paquetes y exista el consumidor (`DEC-08`); conectar RF-04 `AnularElegibilidad` al puerto `IVerificadorConflictoInteresDecisor`.
