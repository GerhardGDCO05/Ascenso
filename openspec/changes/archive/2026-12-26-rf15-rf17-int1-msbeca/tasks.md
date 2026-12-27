# Tasks

## 1. Backend MS-BEC — Grupo 1: Dominio y Contratos de Lectura

- [x] 1.1 Verificar invariantes de `Beca`, `OfertaBeca` y `CompromisoBecario` (sin setters públicos ni modificaciones destructivas) y documentar que no se requieren migraciones EF Core porque las columnas ya existen en `becas.beca`, `becas.oferta_beca` y `becas.compromiso_becario`. Verificación: `dotnet build Apps/services/ms-becas/Ascenso.Becas.Domain/Ascenso.Becas.Domain.csproj -c Release --warnaserror` en verde.
- [x] 1.2 Definir los DTOs y filtros de lectura inmutables en `Ascenso.Becas.Application/Otorgamiento/Dtos/`: `PaginadoDto<T>`, `OfertaResumenDto`, `BecaResumenDto`, `FiltroListadoOfertas` y `FiltroListadoBecas` (manteniendo `{ items, pagina, tamanoPagina, totalRegistros }` compatible con el frontend). Verificación: compilación limpia de `Ascenso.Becas.Application` sin advertencias.

## 2. Backend MS-BEC — Grupo 2: Aplicación (CQRS-Lite + Pruebas Unitarias)

- [x] 2.1 Ampliar `IConsultasBeca` con `ListarOfertasAsync(FiltroListadoOfertas, CancellationToken)` y `ListarBecasAsync(FiltroListadoBecas, CancellationToken)`. Verificación: la interfaz compila con `CancellationToken` por defecto.
- [x] 2.2 Implementar `ListarOfertasQuery`, `ListarOfertasValidator` (`pagina >= 1`, `tamanoPagina` en `1..50`, `estado` válido si se indica) y `ListarOfertasHandler`, más `ListarBecasQuery`, `ListarBecasValidator` (incluyendo `estadoCompromiso`) y `ListarBecasHandler` y su registro DI en `Application`. Verificación: `dotnet build Apps/services/ms-becas/Ascenso.Becas.Application/Ascenso.Becas.Application.csproj -c Release --warnaserror` en verde.
- [x] 2.3 Agregar pruebas unitarias en `Application.Tests` usando Fakes/Stubs (cero `Verify` en consultas) cubriendo paginación, valores límite (`pagina=0`, `pagina=1`, `tamanoPagina=50`, `tamanoPagina=51`), filtros de búsqueda/estado/alcance y `CancellationToken`. Verificación: `dotnet test` de `Application.Tests` y `ArchitectureTests` en `Release` con 0 fallos.

## 3. Backend MS-BEC — Grupo 3: Infraestructura (EF Core + PostgreSQL real)

- [x] 3.1 Implementar `ListarOfertasAsync` y `ListarBecasAsync` en `ConsultasBeca.cs` con `AsNoTracking()`, joins explícitos (left join a `CompromisosBecarios` sin N+1), `EF.Functions.ILike` para `busqueda` (código de beca, número de documento o nombre de programa), filtros por `postulante_id` / `programa_ids` y paginación `Skip`/`Take` en PostgreSQL. Verificación: `dotnet build Apps/services/ms-becas/Ascenso.Becas.Infrastructure/Ascenso.Becas.Infrastructure.csproj -c Release --warnaserror` y `dotnet format --verify-no-changes` limpios.
- [x] 3.2 Actualizar todos los dobles/implementaciones de `IConsultasBeca` en `tests/` y agregar pruebas de integración PostgreSQL 17 real para `ListarOfertasAsync` y `ListarBecasAsync` (filtros combinados, insensibilidad a mayúsculas, orden descendente, izquierda sin compromiso y paginación exacta). Verificación: pruebas de persistencia en `IntegrationTests` en verde.

## 4. Backend MS-BEC — Grupo 4: API REST, Seguridad, OpenAPI y CI

- [x] 4.1 Agregar `[HttpGet]` en `OfertasBecaController` (`GET /api/v1/becas/ofertas`, resolviendo `urlCartaPdf` con `IAlmacenamientoArchivos`) y `[HttpGet]` en `BecasController` (`GET /api/v1/becas`), con autorización simétrica fail-closed (`DIRECCION` global, `COORDINADOR_PROGRAMA` restringido a `programa_ids`, `POSTULANTE`/`BECARIO` restringido a `postulante_id`, `403` ante claim ausente/inválido o programa ajeno). Verificación: anotaciones OpenAPI `ProducesResponseType` completas y compilación `--warnaserror`.
- [x] 4.2 Agregar pruebas de integración HTTP en `IntegrationTests` verificando `200`, `400` (paginación/estado inválido), `401`, `403` (sin claim `postulante_id`, coordinador sin `programa_ids` o pidiendo programa ajeno, rol no permitido) y filtrado real. Auditar todas las fábricas `WebApplicationFactory<Program>` de `MS-BEC`. Verificación: los 5 pasos exactos de `.github/workflows/ci-cd.yml` (`restore --locked-mode`, `build Release --warnaserror`, `format --verify-no-changes`, pruebas unitarias/arquitectura y suite completa `IntegrationTests` en `Release`) en verde.

## 5. Frontend — Pantalla 1: Capa API, Topbar y `/mis-ofertas`

- [x] 5.1 Actualizar `frontend/src/lib/api/ms-becas/` (`types.ts`, `ofertas.service.ts`, `becas.service.ts`) con los DTOs y query params exactos de los nuevos `GET` de `MS-BEC`, y actualizar `frontend/src/components/layout/topbar.tsx` (`NAV_ITEMS_POSTULANTE` y `RUTAS_PORTAL_POSTULANTE` apuntando a `/mis-ofertas` y `/mis-becas`, retirando `/becas/ofertas` y `/becas/otorgadas` de `RUTAS_PORTAL_POSTULANTE`). Verificación: `npm --prefix frontend run typecheck` y `lint` en verde.
- [x] 5.2 Implementar `/mis-ofertas` (`src/app/(dashboard)/mis-ofertas/page.tsx` y `MisOfertasView`) según captura de Stitch: tarjetas propias sin UUIDs ni KPIs administrativos, descarga de carta PDF, modales de confirmación para aceptar/rechazar con validación en vivo del motivo (reutilizando `lib/validation/*`) y `humanizarErrorServidor` + `<ProblemAlert ocultarMetadatosTecnicos />`. Verificación: auditoría de lenguaje ubicuo/contratos/validaciones + `typecheck` y `lint` en verde.

## 6. Frontend — Pantalla 2: `/mis-becas`

- [x] 6.1 Implementar `/mis-becas` (`src/app/(dashboard)/mis-becas/page.tsx` y `MisBecasView`) según captura de Stitch: beca vigente, progreso de periodos, condiciones congeladas, historial reciente y carga de compromiso firmado PDF validado localmente (extensión, máx. 5 MB y firma `%PDF-`) sin UUIDs. Verificación: auditoría de lenguaje ubicuo/contratos/validaciones + `typecheck` y `lint` en verde.

## 7. Frontend — Pantalla 3: `/becas/otorgamiento`

- [x] 7.1 Rediseñar `frontend/src/components/becas/otorgamiento-view.tsx` según captura de Stitch: bandeja paginada de postulaciones seleccionadas/otorgadas desde `GET /api/v1/postulaciones` (`MS-POS`) cruzadas con `GET /api/v1/becas/ofertas` (`MS-BEC`), buscador por nombre/cédula/código, selectores de Programa (`MS-PRG`) y Periodo (`MS-PLT`) por nombre, y modal contextual **Emitir oferta** sin pegar UUIDs. Verificación: auditoría de lenguaje ubicuo/contratos/validaciones + `typecheck` y `lint` en verde.

## 8. Frontend — Pantalla 4: `/becas/ofertas`

- [x] 8.1 Rediseñar `frontend/src/components/becas/ofertas-view.tsx` según captura de Stitch: tabla paginada real contra `GET /api/v1/becas/ofertas`, filtros por búsqueda/programa/periodo/estado con nombres legibles, `Drawer` de detalle lateral, descarga de carta y modal de anulación con confirmación + validación en vivo (sin bloque de consulta directa por UUID). Verificación: auditoría de lenguaje ubicuo/contratos/validaciones + `typecheck` y `lint` en verde.

## 9. Frontend — Pantalla 5: `/becas/otorgadas`

- [x] 9.1 Rediseñar `frontend/src/components/becas/otorgadas-view.tsx` según captura de Stitch: cartera paginada real contra `GET /api/v1/becas`, filtros por búsqueda/programa/periodo/estado/compromiso con nombres legibles, `Drawer` de detalle con revisión de compromiso PDF y modales de ciclo de vida (suspender, reanudar, revocar) con `DateTimePicker` acotado, validación en vivo y cero UUIDs. Verificación: auditoría de lenguaje ubicuo/contratos/validaciones + `typecheck` y `lint` en verde.

## 10. Verificación Integrada, Build Limpio y Cierre del Bloque A

- [x] 10.1 Levantar entorno local (`MS-PLT`, `MS-PRG`, `MS-POS`, `MS-BEC`, `next dev`) y probar en vivo las 5 pantallas con `postulante.local` y `lector-convocatorias.local` / `direccion.local` verificando aislamiento de rutas, listados reales, descarga de PDF y errores humanizados. Verificación: recorrido visual y de consola sin errores inesperados.
- [x] 10.2 Ejecutar auditoría final (`git grep` de `http://localhost:`, cero UUIDs visibles, cero fugas técnicas, `Validar2Fa` intacto en repo), detener daemons locales y ejecutar `npm --prefix frontend run typecheck`, `lint`, `build` y `openspec validate rf15-rf17-int1-msbeca --strict`. Verificación: todos los comandos terminan con código `0`.
- [x] 10.3 Proponer título y descripción detallada del commit (excluyendo `.gitignore` raíz local), esperar confirmación explícita del usuario, commitear, hacer push y entregar el enlace del PR hacia `develop`.

## Workflow follow-up

- Una vez mergeado el PR del Bloque A en `develop`, archivar `rf15-rf17-int1-msbeca` con su bitácora `log-YYYY-MM-DD-rf15-rf17-int1-msbeca.md` y actualizar roadmaps.
- Crear el Cambio 2 (Bloque B) para `/becas/desembolsos`, `/becas/renovaciones`, `/becas/pausas`, `/becas/historial` (directorio + detalle) y `/becas/reportes` (Seguimiento Académico + Reportes Operativos).
