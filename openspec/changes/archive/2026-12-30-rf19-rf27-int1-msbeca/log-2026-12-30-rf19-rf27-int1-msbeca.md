# Registro de Auditoría — Cambio: rf19-rf27-int1-msbeca

- **Fecha de cierre:** 30 de diciembre de 2026 (UTC-4)
- **Cambio:** `rf19-rf27-int1-msbeca`
- **Rama original:** `feature/becas-bloque-b-int1`
- **Commit de origen:** `a759e0cf` — mergeado en `develop` mediante PR `#154` (`f49e3a74`)
- **Integrante:** 1 (`int1`)
- **Alcance:** `ms-becas` (`MS-BEC` · `Ascenso.Becas`), `ms-plt` (`MS-PLT` · `Ascenso.Plataforma`) y `frontend` (Bloque B de Becas + rediseño real de `/becas`)

## Resumen de Entregables

1. **Backend `MS-BEC` (CQRS-Lite, sin migraciones nuevas):**
   - Extensión retrocompatible de `BecaActivadaEvento` / `BecaActivada` con `PostulanteEstudianteId` opcional (sin PII adicional).
   - 5 endpoints `GET` fail-closed y paginados:
     - `GET /api/v1/becas/desembolsos` (incluye `incidenciaAbiertaId`, `nombreBanco`, `totalCuotasCalendario`; `DIRECCION` en solo lectura).
     - `GET /api/v1/becas/{becaId}/datos-pago` (metadatos seguros sin cuenta completa ni ciphertext).
     - `GET /api/v1/becas/renovaciones`.
     - `GET /api/v1/pausas` (con `urlSoportePdf` resuelta).
     - `GET /api/v1/becas/reportes-academicos` (con `urlComprobanteNotasFirebase`, evaluación embebida y `ENLACE_UNIVERSIDAD` fail-closed `403`).
2. **Backend `MS-PLT` (asignación automática del rol `BECARIO`):**
   - Consumidor RabbitMQ `BecaActivadaConsumidor` en la cola dedicada `ms-plt.asignacion-rol-becario` (enlazada a `Ascenso.Becas:BecaActivada`).
   - `ProcesarBecaActivadaCommandHandler` idempotente con deduplicación por `EventId`, manejo tolerante de advertencias terminales y reintento ante fallos transitorios.
   - Asignación estrictamente aditiva del rol realm `BECARIO` en Keycloak preservando roles existentes sin revocar sesiones.
3. **Frontend Bloque B (sin UUIDs visibles, sin stubs ni jerga técnica):**
   - Capa API/OTP/validación: servicios `ms-becas` (`desembolsos`, `datos-pago`, `renovaciones`, `pausas`, `reportes-academicos`), `ms-aud/reportes.service.ts`, huellas SHA-256 OTP en `ms-plt/otp.service.ts` (`montoEjecutado.toFixed(2)`), `becas-form.ts` y humanización de errores en `problem-details.ts`.
   - `BecasSubnav` con filtro PBAC (oculto para `ENLACE_UNIVERSIDAD` exclusivo) e integrado en `/becas`.
   - Vistas implementadas: `/becas/desembolsos`, `/becas/renovaciones`, `/becas/pausas`, `/becas/historial` (preselección automática de periodo vigente), `/becas/historial/[id]`, `/becas/reportes` (dos pestañas DDD: Seguimiento Académico `MS-BEC` + Reportes Institucionales `MS-AUD`), `/mis-becas` (trámites del becario: renovación, pausa y reporte académico) y rediseño real del Panel de Becas (`/becas`) sin stubs.

## Validación Ejecutada

```text
MS-BEC (Release):
  dotnet restore --locked-mode                    -> OK
  dotnet build --configuration Release --warnaserror -> 0 advertencias, 0 errores
  dotnet format --verify-no-changes --no-restore  -> limpio (salvo ENDOFLINE local)
  Pruebas completas MS-BEC Release                -> 1,073/1,073 superadas (1 omitida)

MS-PLT (Release):
  dotnet restore --locked-mode                    -> OK
  dotnet build --configuration Release --warnaserror -> 0 advertencias, 0 errores
  dotnet format --verify-no-changes --no-restore  -> limpio (salvo ENDOFLINE local)
  Pruebas completas MS-PLT Release                -> 676/676 superadas (WireMock + MassTransit + PostgreSQL 17)
  Flujo real E2E RabbitMQ -> MS-PLT -> Keycloak   -> verificado en vivo

Frontend:
  node --test frontend/src/lib/auth/roles-portal.test.mjs -> 7/7 superadas
  npm --prefix frontend run typecheck                     -> exit 0 (0 errores)
  npm --prefix frontend run lint                          -> exit 0 (0 errores / 0 advertencias)
  npm --prefix frontend run build                         -> exit 0 (41/41 rutas estáticas + dinámica)

OpenSpec:
  openspec validate rf19-rf27-int1-msbeca --strict -> valid
  openspec validate --specs                        -> 72 passed, 0 failed
```

## Specs Sincronizadas

- `openspec/specs/frontend/becas/spec.md` (`+5` requisitos)
- `openspec/specs/ms-beca/desembolsos-pagos/spec.md` (`+3` requisitos)
- `openspec/specs/ms-beca/seguimiento-y-ciclo-vida/spec.md` (nueva spec principal, `3` requisitos)
- `openspec/specs/ms-plt/asignacion-rol-becario/spec.md` (nueva spec principal, `3` requisitos)
