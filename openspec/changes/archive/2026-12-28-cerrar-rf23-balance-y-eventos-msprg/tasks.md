# Tasks

## 1. Dominio y Persistencia: Bolsa de Renovaciones en Curso (`RN-PRG-03`)

- [x] 1.1 Agregar `ReservasRenovacionEnCurso` (setter privado) y `ComprometidoOfertasPendientes` (solo lectura) en `ProgramaBeca`, actualizar la fórmula de `PresupuestoDisponible`, y enrutar `TipoReservaPresupuestaria.Renovacion` vs `OfertaBeca` en `ActivarReservaInterna`, `LiberarReservaInterna`, `ExpirarReservaPendiente` y `ReajustarAsignacionFondo`; verificar con pruebas unitarias en `Ascenso.Programas.Domain.Tests` (`dotnet test Apps/services/ms-prg/tests/Ascenso.Programas.Domain.Tests/Ascenso.Programas.Domain.Tests.csproj -c Release`).
- [x] 1.2 Actualizar `ProgramaBecaConfiguracion` (`reservas_renovacion_en_curso`, `ck_programa_beca_reservas_renovacion_no_negativo`, `ck_programa_beca_presupuesto_dentro_de_limite`), `ProgramaBecaRepository` (`ReservarPresupuestoInternoAtomicoAsync` y `ExpirarReservaPendienteAtomicaAsync` enrutando por `TipoReserva`) y generar 1 migración EF Core aditiva (`AgregarReservasRenovacionEnCurso`) con reclasificación SQL segura y rollback en `Down()`; verificar aplicando la migración en PostgreSQL y pasando `ModeloPersistenciaProgramasTests`.

## 2. Endpoint `GET /api/v1/programas/{programaId}/balance` Retrocompatible

- [x] 2.1 Ampliar `BalancePresupuestarioProgramaResponse` y `ProgramaBecaMapeador.ABalanceResponse` agregando los campos aditivos `comprometidoOfertasPendientes` y `reservasRenovacionEnCurso`, manteniendo `presupuestoReservado = comprometidoOfertasPendientes + reservasRenovacionEnCurso` y todos los campos previos intactos; verificar con pruebas unitarias en `ProgramasCommandAndQueryHandlerTests` (`dotnet test Apps/services/ms-prg/tests/Ascenso.Programas.Application.Tests/Ascenso.Programas.Application.Tests.csproj -c Release`).

## 3. Evento Unificado `MovimientoFinancieroPrograma` vía Outbox (`MS-PRG` → `MS-AUD`)

- [x] 3.1 Declarar `MovimientoFinancieroPrograma` (payload completo con `tipoOperacion`, `tipoCierre`, `monto`, `moneda`, snapshot de las 6 bolsas DDD V7 y conteos/cupos) y agregar `Version = 1` en `EventoIntegracion<T>` dentro de `Ascenso.Contratos.Auditoria`, junto con el constructor/mapeador determinista de snapshot y de `tipoCierre` (`DEC-03`); verificar con pruebas unitarias que cubran todos los valores de `tipoOperacion`, `tipoCierre` y `version = 1`.
- [x] 3.2 Configurar el exchange explícito `Ascenso.Programas:MovimientoFinancieroPrograma` (`fanout`, routing key `""`) en `DependencyInjection.cs` tanto en `UsingRabbitMq` como en `UsingInMemory`, manteniendo intactos `HechoReportable` y `PresupuestoProgramaConfirmado`; verificar en `ConfiguracionMensajeriaIntegrationTests`.
- [x] 3.3 Publicar atómicamente `EventoIntegracion<MovimientoFinancieroPrograma>` vía Outbox en todos los handlers financieros y de cupos (`AsignarPresupuestoDonantes` capturando `aggregateVersion` creciente por cada asignación, `ReajustarPresupuestoDonante`, `ReservarPresupuestoInterno`, `ReservarPresupuestoPrograma`, `ConfirmarReservaPresupuesto`, `ActivarReservaInterna`, `LiberarReservaInterna`, `LiberarReservaPresupuesto`, `ExpirarReservasPendientes`, `RegistrarMovimientoPresupuestoInterno`, `LiberarCupoOcupadoInterno` y `CerrarPeriodoPrograma`); verificar actualizando y pasando todas las pruebas de `Ascenso.Programas.Application.Tests`.

## 4. Contratos Oficiales (`docs/contratos/ms-prg/`)

- [x] 4.1 Actualizar `docs/contratos/ms-prg/eventos.md` con la especificación completa v1 de `MovimientoFinancieroPrograma` (incluyendo el `record` C# exacto listo para copiar en `MS-AUD`, matriz de `tipoOperacion`, reglas de `tipoCierre` según `DEC-03` y deduplicación por `eventId` + `aggregateVersion`) y `docs/contratos/ms-prg/asyncapi.json` (AsyncAPI 3.0.0 válido); verificar que el JSON parsea sin errores y refleja exactamente los campos serializados en código.

## 5. Verificación de Integración PostgreSQL + Outbox, Evidencia y Handoff

- [x] 5.1 Crear la suite de integración PostgreSQL 16 + Outbox (`Testcontainers`) recorriendo el ciclo financiero completo (asignación → reajuste → reserva oferta + reserva renovación → activación → desembolso confirmado → suspensión → reanudación → revocación → liberación oferta → expiración TTL → conclusión → cierre), comprobando que `GET /balance` cuadra al centavo con cada snapshot en `programas.outbox_message`, que `aggregateVersion` es estrictamente monótono, que `tipoCierre` cumple `DEC-03` y que replays idempotentes y rechazos `409` no duplican mensajes; verificar pasando `dotnet test Apps/services/ms-prg/Ascenso.Programas.sln -c Release` y `dotnet format Apps/services/ms-prg/Ascenso.Programas.sln --verify-no-changes --no-restore`.
- [x] 5.2 Actualizar `docs/contratos/ms-prg/evidencia-integracion.md` con la sección formal de RF-23 (comandos ejecutados, resultados exactos de pruebas y verificación de que no se tocaron `ms-aud`, `ms-becas`, `ms-postulaciones`, `ms-plt`, `frontend` ni `compose.yaml`) y preparar el mensaje de handoff listo para enviar al encargado de `MS-AUD` y a Gerhard con el contrato final, exchange, `record` C# y evidencia.

## Workflow follow-up

- Revisar el diff completo y proponer el mensaje de commit antes de ejecutar `git commit` en la rama `feat/ms-prg-cerrar-rf23-balance-y-eventos`.
- Archivar el cambio OpenSpec (`openspec archive cerrar-rf23-balance-y-eventos-msprg`) una vez completada y aprobada la implementación.
