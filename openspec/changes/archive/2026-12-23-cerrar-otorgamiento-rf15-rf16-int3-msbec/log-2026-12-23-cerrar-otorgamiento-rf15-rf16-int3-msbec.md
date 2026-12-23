# Bitácora de cierre — `cerrar-otorgamiento-rf15-rf16-int3-msbec`

- **Fecha:** 2026-12-23
- **Rama:** `feat/ms-becas-cierre-rf15-rf16-integraciones`
- **Responsable:** Integrante 3 (`MS-BEC` — cierre de integraciones de `RF-15` y `RF-16`)

## Resumen de ejecución

1. **Identidad M2M en Keycloak:** se verificó que `service-account-ms-bec-internal` ya cuenta con `programas:leer` y `programas:asignar_cupos` en `Apps/services/ms-becas/deploy/local/keycloak-overlay.json` (manteniendo `deploy/keycloak/ascenso-realm.json` sin `users` según `scripts/generar-realm-local.py`) y que `python scripts/generar-realm-local.py --check` retorna `EXIT=0`.
2. **Desacoplamiento `RF-16` vs `RF-19`:** se hizo opcional `PlanDesembolsoPrograma?` en `IntencionAceptacionOferta`, `AceptarOfertaBecaHandler` y `FinalizadorAceptacionOferta` (sin migración EF Core), permitiendo activar la beca y cerrar la reserva en `MS-PRG` aun cuando el contrato de plan de desembolsos de `RF-19` no está disponible.
3. **Eventos hacia `MS-AUD`:** se declararon `EventoIntegracion<T>`, `DecisionAuditable` y `HechoReportable` en `Ascenso.Contratos.Auditoria` y se configuraron los exchanges `Ascenso.Auditoria:DecisionAuditable` y `Ascenso.Auditoria:HechoReportable` vía Outbox transaccional (`OTORGAMIENTO`, `ACTIVACION`, `CIERRE_OFERTA` por `DEC-03` y `BECA_ACTIVADA`), con fallback seguro de identidad de sistema (`SISTEMA` / `Sistema MS-BEC`) en `ExpirarOfertaBecaHandler`.
4. **Tolerancia con `MS-PRG`:** `ProgramasClient.CambiarEstadoReservaAsync` traduce `409 TRANSICION_ESTADO_RESERVA_INVALIDA` a `ReservaPresupuestoRechazadaException` (`409 Conflict`) en lugar de `503`.
5. **Validación integral:**
   - `dotnet build Apps/services/ms-becas/Ascenso.Becas.sln --no-restore -c Release -warnaserror`: **0 advertencias, 0 errores**.
   - `Ascenso.Becas.Domain.Tests`: **211/211 ✅**
   - `Ascenso.Becas.Application.Tests`: **167/167 ✅**
   - `Ascenso.Becas.ArchitectureTests`: **8/8 ✅**
   - `Ascenso.Becas.IntegrationTests`: **609/609 ✅**
   - **Total:** **995/995 pruebas superadas**.
6. **Contratos y roadmaps:** actualizados `docs/contratos/ms-bec/` (`eventos.md`, `identidad-integraciones.md`, `evidencia-rf.md`), `openspec/changes/tech-bootstrap-int4-msbeca/tasks.md` (`15.1`, `15.3`, `15.4`, `15.6` `[x]`) y marcados `[x]` **RF-15** y **RF-16** en `openspec/roadmaps/por_integrante.md` y `openspec/roadmaps/por_microservicio.md`.
