# Tasks

## 1. Sistema de diseño, primitivos UI y Topbar horizontal (`ASCENSO MS-PRG`)

- [x] 1.1 Actualizar `frontend/src/app/globals.css` y `frontend/src/app/layout.tsx` con los tokens de `Ascenso Higher Ed Portal` (`#F97316`, `#F8FAFC`, `#FFFFFF`, `#E2E8F0`, badges semánticos) y fuentes `Plus_Jakarta_Sans` e `Inter` vía `next/font/google`; verificar que no existan CDNs de Tailwind ni referencias a `.local/stitch/`.
- [x] 1.2 Crear el componente `frontend/src/components/layout/topbar.tsx` (barra superior horizontal `ASCENSO MS-PRG` con enlaces a `/donantes`, `/universidades`, `/programas` y `/presupuesto`, menú móvil colapsable, identidad/roles reales de `useSession()` y logout federado) y actualizar `frontend/src/app/(dashboard)/layout.tsx` conservando `AuthGuard` y contenedor `max-w-7xl`; verificar visualmente en escritorio y móvil.
- [x] 1.3 Crear primitivos UI reutilizables bajo `frontend/src/components/ui/`: `badge.tsx`, `kpi-card.tsx`, `modal.tsx`, `drawer.tsx`, `pagination.tsx`, `problem-alert.tsx`, `empty-state.tsx`, `skeleton.tsx` y `file-upload-dropzone.tsx` (integrado con validaciones de tipo MIME y tamaño de `StorageAdapter`); verificar compilación limpia con `tsc --noEmit`.

## 2. Capa tipada de contratos reales de `MS-PRG`

- [x] 2.1 Implementar `frontend/src/lib/api/ms-prg/types.ts` mapeando 1:1 los DTOs, requests y enums reales de `Ascenso.Programas.Application` y `Ascenso.Programas.Domain` (incluyendo los 8 tipos de `TipoMovimientoPresupuestario`); verificar alineación exacta con los controladores públicos.
- [x] 2.2 Implementar `frontend/src/lib/api/ms-prg/formatters.ts` (moneda USD, fechas, porcentajes, truncado/validación GUID) y `csv.ts` (exportación CSV segura con escape de comillas y delimitadores en cliente); verificar funcionamiento sin errores de tipos.
- [x] 2.3 Implementar `donantes.service.ts`, `universidades.service.ts`, `programas.service.ts` y `presupuesto.service.ts` en `frontend/src/lib/api/ms-prg/` enrutando todas las llamadas por `client.ts` (`/api/proxy/prg/api/v1/...`); verificar que no se invoque ningún endpoint inexistente.

## 3. Módulo FR-13 — Gestión de Donantes y Aportes (`/donantes`)

- [x] 3.1 Implementar KPIs financieros (derivando `comprometido = saldoTotalHistorico - saldoDisponibleAsignacion`), barra de filtros (`busqueda`, `tipoDonante`, `estadoDonante`), tabla paginada y botón de exportación CSV cliente en `frontend/src/components/donantes/` conectados a `donantes.service.ts`.
- [x] 3.2 Implementar el modal de registro de donante (`POST /api/v1/donantes`), edición de contacto (`PUT .../contacto` con campos base en solo lectura) y acciones `desactivar`/`reactivar` con manejo visible de `400` y `409` (`IDENTIFICACION_FISCAL_DUPLICADA`, `DONANTE_CON_FONDOS`) vía `ProblemAlert`.
- [x] 3.3 Implementar la sección de historial de aportes (`GET .../aportes` filtrable por `periodoAcademicoId`) y el drawer lateral de registro de aporte (`POST .../aportes`) con subida real de comprobante vía `StorageAdapter` (perfil `comprobante-aporte`), manejando `400 COMPROBANTE_REQUERIDO` y `409 REFERENCIA_DUPLICADA`.
- [x] 3.4 Integrar el módulo en `frontend/src/app/(dashboard)/donantes/page.tsx` con estados de carga (`Skeleton`), vacío (`EmptyState`) y controles `PermissionGate`; verificar compilación y rutas.

## 4. Módulo FR-14 — Universidades Aliadas y Convenios (`/universidades`)

- [x] 4.1 Implementar la franja de KPIs (indicando explícitamente cuando provienen del lote/detalle seleccionado), el directorio lateral filtrable/buscable y la ficha detallada (`GET /api/v1/universidades` y `GET .../universidades/{id}`) en `frontend/src/components/universidades/`, más exportación CSV cliente.
- [x] 4.2 Implementar el modal de alta de universidad con convenio inicial PDF vía `StorageAdapter` (perfil `convenio-universidad`, `POST /api/v1/universidades`), el bloque de convenios con alerta cuando `tieneConvenioVigente === false`, modal de nuevo convenio (`POST .../convenios`) y confirmación para marcar convenio como vencido (`POST .../convenios/{convenioId}/vencer`), manejando `400`/`409`.
- [x] 4.3 Implementar la gestión de carreras elegibles (`POST .../carreras`), tabs de selección de carrera, historial cronológico de costos de matrícula (`GET .../costos-matricula`) y formulario para publicar nueva versión inmutable N+1 (`POST .../costos-matricula`) con aviso de inmutabilidad.
- [x] 4.4 Integrar el módulo maestro-detalle en `frontend/src/app/(dashboard)/universidades/page.tsx` con estados `Skeleton`, `EmptyState`, `ProblemAlert` y `PermissionGate`; verificar compilación y ausencia de formulario de edición de ficha base inexistente.

## 5. Módulo FR-11 — Catálogo y Configuración de Programas de Becas (`/programas`)

- [x] 5.1 Implementar el catálogo paginado con tabs de estado (`BORRADOR`, `CONFIGURADO`, `ACTIVO`, `CERRADO`, `ARCHIVADO`), búsqueda, filtros por `modalidadCobertura` y `periodoInicialId`, y selección de programa (`GET /api/v1/programas` y `/{id}`) en `frontend/src/components/programas/`.
- [x] 5.2 Implementar el Stepper de 3 pasos — **Paso 1:** creación de programa con tarjetas radio de modalidad (`TOTAL`, `PARCIAL`, `MONTO_FIJO`) y switches (`POST /api/v1/programas`, vista solo lectura para programas ya creados) con manejo de `400`/`409`.
- [x] 5.3 Implementar **Paso 2:** selector de donantes activos (`GET /api/v1/donantes?tamanoPagina=100`), barra de resumen de presupuesto asignado, alta de asignaciones (`POST .../asignaciones-presupuesto`) y reajuste (`POST .../reajustar`) cruzando `donanteId` con nombre real.
- [x] 5.4 Implementar **Paso 3:** formulario de criterios de elegibilidad (cargando universidades/carreras desde `ms-prg` para mostrar nombres y enviar GUIDs) y condiciones de permanencia (`PUT .../configuracion-elegibilidad`), actualizando el estado devuelto por el backend (`CONFIGURADO`) y mostrando errores `400`/`422`.
- [x] 5.5 Integrar el catálogo y stepper en `frontend/src/app/(dashboard)/programas/page.tsx` y verificar flujo de selección/creación sin errores de tipos.

## 6. Módulo FR-12 — Control Presupuestario y Cierre de Período (`/presupuesto`)

- [x] 6.1 Implementar el selector de programa (`GET /api/v1/programas`), las 4 tarjetas KPI financieras reales (`presupuestoTotalAsignado`, `presupuestoReservado` con etiqueta aclaratoria, `presupuestoEjecutado`, `presupuestoDisponible`) y la barra segmentada de disponibilidad de cupos (`GET .../balance`) en `frontend/src/components/presupuesto/`.
- [x] 6.2 Implementar la bitácora inmutable paginada (`GET .../movimientos`) con chips para los 8 tipos reales de `TipoMovimientoPresupuestario`, filtro por `periodoAcademicoId`, filtro por `referenciaExternaId` con validación GUID, acción de copiar GUIDs (`referenciaExternaId` y `usuarioAutorId`) y exportación CSV en cliente.
- [x] 6.3 Implementar el modal separado **Ejecutar Cierre Contable de Período** (`POST .../cerrar-periodo`) con pre-validación/advertencia de reservas pendientes, observaciones, checkbox irreversible `cerrarProgramaDefinitivamente`, manejo de `400`/`409` sin cerrar el modal y refresco inmediato de balance y bitácora al confirmar.
- [x] 6.4 Integrar el módulo en `frontend/src/app/(dashboard)/presupuesto/page.tsx` con estados `Skeleton`, `EmptyState`, `ProblemAlert` y `PermissionGate`; verificar compilación limpia.

## 7. Verificación integral de compilación, contratos y limpieza

- [x] 7.1 Ejecutar en `frontend/`: `npm.cmd run typecheck`, `npm.cmd run lint` y `npm.cmd run build` confirmando código de salida `0` en los tres comandos sin errores ni warnings bloqueantes.
- [x] 7.2 Verificar mediante búsqueda en `frontend/src/` y `git status -sb` que no existan referencias a `.local/stitch/`, CDNs externos de Tailwind/Material Symbols, archivos temporales ni cambios en `Apps/`, `deploy/`, `compose.yaml` o `.github/workflows/`.
- [x] 7.3 Validar el escaneo de secretos (`gitleaks`) sobre los archivos modificados en `frontend/` confirmando `0` secretos filtrados.
