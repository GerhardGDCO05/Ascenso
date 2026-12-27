# Registro de Auditoría — Cambio: rf15-rf17-int1-msbeca

- **Fecha de cierre:** 26 de diciembre de 2026 (UTC-4)
- **Cambio:** `rf15-rf17-int1-msbeca`
- **Rama original:** `feature/becas-bloque-a-int1`
- **Commit mergeado en `develop`:** `dae54960` (`feat(becas): implementar Bloque A de gestión de becas, listados fail-closed y auditoría de estados (#153)`), verificado en `origin/develop` (`a9aded17`).
- **Integrante:** 1 (`int1`)
- **Alcance:** `ms-becas` (`MS-BEC` · `Ascenso.Becas`) y `frontend` (Bloque A de Becas)

## Resumen de Entregables

1. **Backend `MS-BEC` (CQRS-Lite, sin migraciones nuevas):**
   - Nuevos DTOs y filtros de lectura inmutables: `PaginadoDto<T>`, `OfertaResumenDto`, `BecaResumenDto`, `FiltroListadoOfertas`, `FiltroListadoBecas`.
   - `IConsultasBeca` / `ConsultasBeca.cs` con `AsNoTracking()`, *left join* a `CompromisosBecarios` (sin N+1), `EF.Functions.ILike` y paginación `Skip`/`Take` en PostgreSQL 17.
   - Nuevos endpoints fail-closed: `GET /api/v1/becas/ofertas` (con resolución de `urlCartaPdf`) y `GET /api/v1/becas` (con proyección de cobertura, avance y `estadoCompromiso`).
   - `ResolvedorAlcanceListado` (`DIRECCION` global, `COORDINADOR_PROGRAMA` restringido a `programa_ids`, `POSTULANTE`/`BECARIO` restringido a `postulante_id`, `403` ante claim ausente/inválido o programa ajeno).
2. **Frontend Bloque A (5 pantallas, cero UUIDs):**
   - Separación de rutas del portal estudiantil (`/mis-ofertas`, `/mis-becas`) respecto a la gestión interna (`/becas/otorgamiento`, `/becas/ofertas`, `/becas/otorgadas`).
   - `BecasSubnav`, `OfertaDetalleDrawer`, `otp.service.ts` (`POST /api/v1/otp/solicitar` en `MS-PLT` + huella SHA-256 para revocación sin UUIDs).
   - Validación y sanitización en vivo reutilizando `frontend/src/lib/validation/*` y errores humanizados con `humanizarErrorServidor` + `<ProblemAlert ocultarMetadatosTecnicos />`.
   - Estados vacíos comunicativos por falta de alcance de programas y supresión de `EmptyState` bajo `ProblemAlert` ante error.
3. **Auditoría de máquinas de estado, historiales y resolución de conflictos:**
   - Clasificación correcta de `RENOVADA` como estado terminal de solo lectura tanto en `/mis-becas` como en `/becas/otorgadas`.
   - Comparación exacta `DateTimeOffset` para vencimiento de ofertas (`estaOfertaVencida`), etiquetas Title Case de `ModalidadCobertura`, mapeo de códigos de error `MS-BEC`/`MS-PLT` OTP y transiciones `Anterior → Nuevo` en historiales.
   - Reemplazo de `.catch(() => null)` por `Promise.allSettled` con banner de error y reintento en `/becas/otorgamiento`.
   - Integración limpia de guardas RBAC de PR #150/#151 (`roles-portal.ts`, `beca-session.ts`, `topbar.tsx`).

## Validación Ejecutada

```text
MS-BEC (Release):
  dotnet restore --locked-mode                    -> OK
  dotnet build --configuration Release --warnaserror -> 0 advertencias, 0 errores
  dotnet format --verify-no-changes --no-restore  -> limpio (salvo ENDOFLINE local)
  Pruebas completas MS-BEC Release                -> 1,043/1,043 superadas (Domain 211, Application 195, Architecture 8, Integration 629 + 1 omitida)
  Fábricas WebApplicationFactory<Program> auditadas -> 16

Frontend:
  node --test frontend/src/lib/auth/roles-portal.test.mjs -> 7/7 superadas
  npm --prefix frontend run typecheck                     -> exit 0 (0 errores)
  npm --prefix frontend run lint                          -> exit 0 (0 errores / 0 advertencias)
  npm --prefix frontend run build                         -> exit 0 (41/41 rutas)
  openspec validate rf15-rf17-int1-msbeca --strict        -> valid
```

## Notas de Seguimiento

- El Bloque B (`/becas/desembolsos`, `/becas/renovaciones`, `/becas/pausas`, `/becas/historial` + `/becas/historial/[id]`, `/becas/reportes`, flujos del becario en `/mis-becas` y asignación automática del rol `BECARIO` en `MS-PLT` vía `BecaActivada`) se gestiona en el cambio `rf19-rf27-int1-msbeca`.
