# Design

## Context

Ver `proposal.md` para la motivación y alcance. En `MS-PRG` (`Apps/services/ms-prg/`):

- `ObtenerPoliticaPausaInternaQueryHandler` actualmente consulta solo `IProgramaInternoReader.ObtenerProgramaPorIdAsync`, ignorando `programas.calendarios_academicos_programa` (tabla que ya es consultada por `IProgramaInternoReader.ObtenerDatosCalendarioAcademicoAsync`).
- `ProgramaBeca.ActivarReservaInterna` transfiere `monto` de `PresupuestoReservado` a `ComprometidoBecasActivas` (sin tocar `PresupuestoEjecutado`), pero construye `PresupuestoProgramaConfirmadoDominioEvent` pasando `ComprometidoBecasActivas` en el parámetro `presupuestoEjecutadoResultante`.
- `ReservaPresupuestaria.ConfirmarInterna` valida `Estado == EstadoReservaPresupuestaria.Reservada`, pero no evalúa `ExpiraEn <= fechaConfirmacion`. Cuando el job `ExpirarReservasPendientesJob` aún no ha corrido, una reserva vencida puede confirmarse indebidamente.
- `ManejadorExcepcionesDominio` traduce automáticamente cualquier `DomainException` a `ProblemDetails` con `Status = domainException.EstadoHttp` y `Extensions["codigo"] = domainException.Codigo`, compatible con `ProgramasClient.cs` (que trata `409` y `422` propagando `codigo` en `ReservaPresupuestoRechazadaException`).
- `ProgramaBeca.CriteriosElegibilidad.UniversidadesElegiblesIds` y `UniversidadAliada.UsuarioEnlaceId` / `TieneConvenioVigente()` ya modelan los datos necesarios para el futuro contrato `ENLACE_UNIVERSIDAD`, pero dicho contrato se documentará únicamente sin introducir código nuevo en este cambio.

## Goals / Non-Goals

**Goals:**
- Garantizar que `GET /internal/v1/programas/{programaBecaId}/politica-pausa?periodoId=...` valide la existencia y vigencia (`Activo == true`) del calendario académico del período en `MS-PRG` sin alterar el contrato `200`/`404` esperado por `PoliticaPausaProgramaClient.cs`.
- Corregir la semántica de `PresupuestoProgramaConfirmado` para que nunca mezcle `ComprometidoBecasActivas` con `PresupuestoEjecutado`.
- Cerrar la ventana de confirmación de reservas vencidas antes del job con `409 RESERVA_EXPIRADA` y cubrir los 4 escenarios de prueba faltantes en dominio, API y PostgreSQL concurrente.
- Dejar documentado el contrato propuesto para `ENLACE_UNIVERSIDAD` (`docs/contratos/ms-prg/vinculo-programa-universidad.md` y referencia en `docs/contratos/ms-bec/acuerdos-pendientes.md`) y actualizado `docs/contratos/ms-bec/politica-pausas.md`.

**Non-Goals:**
- Modificar `Apps/services/ms-becas/`, `ms-pos`, `ms-plt` o `frontend/`.
- Crear migraciones EF Core o alterar el esquema de base de datos PostgreSQL.
- Implementar endpoints o código C# para el vínculo programa-universidad (`ENLACE_UNIVERSIDAD`).

## Decisions

### 1. Validación de `periodoId` en política de pausa reutilizando `IProgramaInternoReader.ObtenerDatosCalendarioAcademicoAsync`
- **Decisión:** Cambiar `ObtenerPoliticaPausaInternaQueryHandler` para invocar `_programaInternoReader.ObtenerDatosCalendarioAcademicoAsync(query.ProgramaBecaId, query.PeriodoAcademicoId, cancellationToken)` en lugar de `ObtenerProgramaPorIdAsync`.
  - Si `datos is null` → `ProgramaBecaNoEncontradoException` (`404 PROGRAMA_BECA_NO_ENCONTRADO`).
  - Si `datos.Programa.Estado != EstadoProgramaBeca.Activo` → `ProgramaBecaInactivoException` (`404 PROGRAMA_BECA_INACTIVO`).
  - Si `datos.Programa.CondicionesPermanencia is null || datos.Programa.CondicionesPermanencia.DuracionMaximaPausaPeriodos < 0 || datos.Calendario is null || !datos.Calendario.Activo` → `PoliticaPausaNoEncontradaException` (`404 POLITICA_PAUSA_NO_ENCONTRADA`).
- **Alternativa descartada:** Agregar un método nuevo a `IProgramaInternoReader` o consultar solo `AnyAsync` en `CalendariosAcademicosPrograma`. Se descarta porque `ObtenerDatosCalendarioAcademicoAsync` ya existe, usa `AsNoTracking()`, carga exactamente `Programa` + `Calendario` y ya está mockeado en las suites existentes (`ContratosInternosApplicationTests` y `ContratosInternosApiIntegrationTests`).

### 2. Corrección semántica aditiva en `PresupuestoProgramaConfirmado`
- **Decisión:**
  - En `PresupuestoProgramaConfirmadoDominioEvent`: mantener `PresupuestoEjecutadoResultante` con el valor real de `PresupuestoEjecutado` y agregar `ComprometidoBecasActivasResultante` (`decimal`, con valor por defecto `0.00m` o parámetro explícito al final antes/después de los campos de correlación según convención del record). Se prefiere agregar `decimal comprometidoBecasActivasResultante` en posición explícita y actualizar ambos emisores (`ProgramaBeca.ConfirmarReservaPresupuesto` y `ProgramaBeca.ActivarReservaInterna`) y ambos handlers (`ConfirmarReservaPresupuestoCommandHandler` y `ActivarReservaInternaCommandHandler`).
  - En `PresupuestoProgramaConfirmado` (evento de integración): agregar `decimal ComprometidoBecasActivasResultante` como propiedad aditiva del `record`.
- **Alternativa descartada:** Eliminar `PresupuestoProgramaConfirmado` o renombrar `PresupuestoEjecutadoResultante`. Se descarta porque el flujo clásico `ConfirmarReservaPresupuesto` sí actualiza `PresupuestoEjecutado` y su spec existente (`ms-prg/presupuesto/spec.md`) referencia el evento por ese nombre. Al no existir consumidores en otros servicios, el cambio aditivo es limpio y 100% libre de rupturas.

### 3. Rechazo `409 RESERVA_EXPIRADA` en confirmación interna antes del job
- **Decisión:**
  - Crear `ReservaPresupuestariaExpiradaException : DomainException` en `Ascenso.Programas.Domain/Excepciones/` con `CodigoError = "RESERVA_EXPIRADA"` y `EstadoHttp = 409`.
  - En `ReservaPresupuestaria.ConfirmarInterna(Guid usuarioModificacionId, DateTimeOffset fechaConfirmacion)`: después de verificar `Estado == EstadoReservaPresupuestaria.Reservada`, validar `if (ExpiraEn <= fechaUtc) throw new ReservaPresupuestariaExpiradaException(Id, ExpiraEn, fechaUtc);`.
  - No agregar chequeo de `ExpiraEn` en `Activar` (las reservas `Confirmada` no expiran por TTL) ni en `LiberarInterna` (liberar una reserva `Reservada` vencida antes del job es idempotente respecto al efecto financiero y deja `Estado = Liberada`, evitando doble restitución cuando corra el job).
  - Para la prueba de concurrencia real en PostgreSQL (`ExpirarReservasPendientesIntegrationTests`): ejecutar en paralelo `ExpirarReservasPendientesJob.EjecutarAsync()` contra `ConfirmarReservaInternaCommandHandler` (y en otro escenario contra `LiberarReservaInternaCommandHandler`) sobre la misma reserva vencida, verificando invariantes de saldo/cupo y ausencia de movimientos duplicados.
- **Alternativa descartada:** Expirar lazy la reserva dentro del `POST /confirmar` mutando el agregado y devolviendo `409`. Se descarta porque una respuesta `409` en un comando transaccional con idempotencia no debe persistir mutaciones parciales ni saltarse el flujo de `ExpirarReservasPendientesJob`; el rechazo puro `409 RESERVA_EXPIRADA` mantiene la responsabilidad única y deja al job liberar el saldo de forma atómica.

### 4. Documentación del contrato propuesto `ENLACE_UNIVERSIDAD`
- **Decisión:** Documentar en `docs/contratos/ms-prg/vinculo-programa-universidad.md` el contrato propuesto:
  - `GET /internal/v1/programas/{programaBecaId:guid}/universidades/{universidadAliadaId:guid}/vinculo` (PBAC `programas:leer`), devolviendo `{ programaBecaId, universidadAliadaId, vinculadaAlPrograma, universidadActiva, tieneConvenioVigente, usuarioEnlaceId }`.
  - Opción aditiva de incluir `usuarioEnlaceId` en `UniversidadInternaCatalogoDto` (`GET /internal/v1/universidades/{id}/validar`).
  - Explicitar los campos ya existentes en `MS-PRG` (`CriteriosElegibilidadPrograma.UniversidadesElegiblesIds`, `UniversidadAliada.UsuarioEnlaceId`, `UniversidadAliada.TieneConvenioVigente`) y la matriz de dependencias abiertas en `MS-PLT` (claim `universidad_id` en JWT vs. `sub == UsuarioEnlaceId`) y `MS-BEC` (`IUniversidadBecaAutorizacion`).
  - Referenciar este documento en `docs/contratos/ms-bec/acuerdos-pendientes.md`.

## Risks / Trade-offs

- **[Riesgo] Pruebas existentes de `politica-pausa` sin calendario mockeado podrían fallar al empezar a leer `ObtenerDatosCalendarioAcademicoAsync`** → **Mitigación:** En `ContratosInternosApiIntegrationTests` y `ContratosInternosApplicationTests` revisar que el stub de `ObtenerDatosCalendarioAcademicoAsync` devuelva el calendario activo configurado para `periodo1Id` y añadir casos negativos explícitos para período inexistente y período inactivo (`Activo = false`).
- **[Riesgo] Carrera de concurrencia entre `ExpirarReservasPendientesJob` (que usa SQL atómico en `ExpirarReservaPendienteAtomicaAsync`) y `LiberarReservaInternaCommandHandler` (que carga el agregado con EF Core)** → **Mitigación:** Verificar mediante la prueba de integración real en PostgreSQL (`Testcontainers`) que `xmin` / concurrencia optimista o la condición de estado en `ExpirarReservaPendienteAtomicaAsync` garantice exactamente una liberación sin doble descuento; si la prueba revela una ventana en `LiberarReservaInterna`, ajustarla durante `apply` sin cambiar el contrato HTTP.
- **[Trade-off] Rechazar `/confirmar` con `409 RESERVA_EXPIRADA` antes del job deja la reserva en `Reservada` hasta la siguiente corrida del job (o hasta que `MS-BEC` llame `/liberar`)** → Aceptable porque `ExpirarReservasPendientesJob` corre periódicamente y `MS-BEC` también puede invocar `/liberar` con efecto seguro e idempotente.
