# Design

## Context

El portal web en `frontend/` ya cuenta con Next.js 15 (App Router), React 19, TypeScript estricto, Tailwind CSS v4, autenticación OIDC BFF con Keycloak (`next-auth` v5 + `ascenso-web`), `AuthGuard`, `PermissionGate`, proxy BFF (`/api/proxy/prg/...`) con parseo uniforme de `ProblemDetails` (`ApiProblemError`) y adaptador encapsulado `StorageAdapter` (Firebase Storage).

Los contratos reales de `MS-PRG` están definidos en:
- `Apps/services/ms-prg/Ascenso.Programas.Api/Controllers/v1/DonantesController.cs`
- `Apps/services/ms-prg/Ascenso.Programas.Api/Controllers/v1/UniversidadesController.cs`
- `Apps/services/ms-prg/Ascenso.Programas.Api/Controllers/v1/ProgramasController.cs`
- DTOs en `Apps/services/ms-prg/Ascenso.Programas.Application/{Donantes,Universidades,Programas}/DTOs/`
- Enums en `Apps/services/ms-prg/Ascenso.Programas.Domain/Enums/`

El objetivo de este diseño es alinear la UI con el sistema de diseño `Ascenso Higher Ed Portal` y conectar las 4 pantallas de `MS-PRG` **sin modificar el backend ni inventar endpoints**, documentando explícitamente cada brecha entre los prototipos visuales de Stitch y los DTOs actuales.

## Goals / Non-Goals

**Goals:**
- Unificar los tokens visuales de `Ascenso Higher Ed Portal` en `globals.css` y `layout.tsx` usando `next/font/google` (`Plus Jakarta Sans` + `Inter`) y `lucide-react` (sin CDNs externos ni referencias a `.local/stitch/`).
- Reemplazar el `Sidebar` lateral por el `Topbar` horizontal `ASCENSO MS-PRG` con perfil real OIDC, logout federado y menú móvil accesible.
- Mapear 1:1 todos los DTOs, requests y enums reales de `ms-prg` en `frontend/src/lib/api/ms-prg/`.
- Integrar `StorageAdapter` en los flujos de aportes (`RF-13`) y convenios (`RF-14`).
- Implementar estados de carga (`Skeleton`), vacío (`EmptyState`), paginación, validación previa y alertas de error `ProblemDetails` (`400`/`401`/`403`/`404`/`409`/`412`/`422`).

**Non-Goals:**
- Modificar controladores, DTOs, dominio o base de datos de `ms-prg`.
- Crear endpoints ficticios para acciones no soportadas hoy por `ms-prg` (exportaciones server-side, notificaciones, edición de ficha base de universidad o programa, transición manual de estado de programa).
- Referenciar archivos de `.local/stitch/` desde `frontend/`.

## Decisions

### 1. Arquitectura de módulos en `frontend/src/`

```text
frontend/src/
├── app/
│   ├── globals.css                               # Tokens Ascenso Higher Ed Portal (Tailwind v4)
│   ├── layout.tsx                                # Fuentes Plus Jakarta Sans + Inter (next/font/google)
│   └── (dashboard)/
│       ├── layout.tsx                            # AuthGuard + Topbar horizontal + contenedor max-w-7xl
│       ├── donantes/page.tsx                     # FR-13
│       ├── universidades/page.tsx                # FR-14
│       ├── programas/page.tsx                    # FR-11
│       └── presupuesto/page.tsx                  # FR-12
├── components/
│   ├── layout/
│   │   └── topbar.tsx                            # Reemplaza sidebar.tsx + header.tsx como shell principal
│   ├── ui/
│   │   ├── badge.tsx                             # Badges semánticos (estados, tipos, modalidades)
│   │   ├── drawer.tsx                            # Panel lateral derecho (registro de aportes)
│   │   ├── empty-state.tsx                       # Estado vacío uniforme
│   │   ├── file-upload-dropzone.tsx              # Selector PDF/imagen con preview y validación previa
│   │   ├── kpi-card.tsx                          # Tarjeta KPI financiera tabular-nums
│   │   ├── modal.tsx                             # Diálogo accesible con cierre por Escape/backdrop
│   │   ├── pagination.tsx                        # Controles de paginación para PaginadoResponse<T>
│   │   ├── problem-alert.tsx                     # Renderiza ApiProblemError + diccionario errors[]
│   │   └── skeleton.tsx                          # Placeholders de carga
│   ├── donantes/                                 # KPIs, tabla, modal alta/contacto, historial, drawer aporte
│   ├── universidades/                            # KPIs, directorio, ficha, convenios, carreras, aranceles
│   ├── programas/                                # Catálogo, stepper 3 pasos (base, fondos, elegibilidad)
│   └── presupuesto/                              # Selector, 4 KPIs, barra cupos, bitácora, modal cierre
└── lib/api/ms-prg/
    ├── types.ts                                  # Tipos y enums 1:1 con DTOs de Ascenso.Programas.Application
    ├── formatters.ts                             # USD, fechas, porcentajes, truncado de GUID
    ├── csv.ts                                    # Generación y descarga CSV segura en cliente
    ├── donantes.service.ts                       # Proxy /api/proxy/prg/api/v1/donantes*
    ├── universidades.service.ts                  # Proxy /api/proxy/prg/api/v1/universidades*
    ├── programas.service.ts                      # Proxy /api/proxy/prg/api/v1/programas*
    └── presupuesto.service.ts                    # Proxy /api/proxy/prg/api/v1/programas/{id}/{balance,movimientos,cerrar-periodo}
```

### 2. Tokens de diseño (`Ascenso Higher Ed Portal`)

Se prioriza la variante clara institucional (`#F97316` + `#F8FAFC` + `#FFFFFF` + `#E2E8F0`) con `Plus Jakarta Sans` para títulos/métricas e `Inter` para cuerpo/tablas:
- `--primary: #f97316`, `--primary-hover: #ea580c`, `--primary-soft: #fff7ed`, `--primary-border: #fed7aa`
- `--surface: #ffffff`, `--surface-dim: #f8fafc`, `--surface-container: #f1f5f9`
- `--border: #e2e8f0`, `--border-subtle: #f1f5f9`
- `--text-primary: #0f172a`, `--text-secondary: #475569`, `--text-muted: #94a3b8`
- `--success: #10b981`, `--warning: #f59e0b`, `--error: #ef4444`, `--info: #3b82f6`

Las fuentes se importan con `next/font/google` (`Plus_Jakarta_Sans` e `Inter`) en `layout.tsx`, y los iconos siguen usando `lucide-react` (sin cargar Material Symbols desde CDN).

### 3. Mapa 1:1 de pantallas/rutas ↔ endpoints reales de `ms-prg`

Todas las llamadas usan `frontend/src/lib/api/client.ts` con servicio `"prg"` (`/api/proxy/prg/...`):

| Ruta | Módulo | Endpoints reales de `ms-prg` consumidos |
| --- | --- | --- |
| `/donantes` | **FR-13** | `GET /api/v1/donantes`, `GET /api/v1/donantes/{id}`, `POST /api/v1/donantes`, `PUT /api/v1/donantes/{id}/contacto`, `POST /api/v1/donantes/{id}/desactivar`, `POST /api/v1/donantes/{id}/reactivar`, `GET /api/v1/donantes/{id}/aportes`, `POST /api/v1/donantes/{id}/aportes` (+ `StorageAdapter` perfil `comprobante-aporte`) |
| `/universidades` | **FR-14** | `GET /api/v1/universidades`, `GET /api/v1/universidades/{id}`, `POST /api/v1/universidades`, `POST /api/v1/universidades/{id}/convenios`, `POST /api/v1/universidades/{id}/convenios/{convenioId}/vencer`, `POST /api/v1/universidades/{id}/carreras`, `GET /api/v1/universidades/{id}/carreras/{carreraId}/costos-matricula`, `POST /api/v1/universidades/{id}/carreras/{carreraId}/costos-matricula` (+ `StorageAdapter` perfil `convenio-universidad`) |
| `/programas` | **FR-11** | `GET /api/v1/programas`, `GET /api/v1/programas/{id}`, `POST /api/v1/programas`, `POST /api/v1/programas/{id}/asignaciones-presupuesto`, `POST /api/v1/programas/{id}/asignaciones-presupuesto/{asignacionId}/reajustar`, `PUT /api/v1/programas/{id}/configuracion-elegibilidad`, más `GET /api/v1/donantes` (selector de fondos) y `GET /api/v1/universidades` / `/{id}` (selectores de elegibilidad) |
| `/presupuesto` | **FR-12** | `GET /api/v1/programas` (selector), `GET /api/v1/programas/{id}/balance`, `GET /api/v1/programas/{id}/movimientos`, `POST /api/v1/programas/{id}/cerrar-periodo` |

### 4. Brechas detectadas entre Stitch y los DTOs/endpoints reales de `ms-prg` (y su resolución)

| Pantalla / Elemento en Stitch | Contrato real en `ms-prg` | Resolución en `frontend/` (sin tocar backend) |
| --- | --- | --- |
| **Topbar:** selector de ciclo global, botones de notificaciones y ayuda, nombre/cargo estáticos | `ms-prg` no expone endpoints de notificaciones, ayuda ni catálogo de ciclos (`ms-plt` fuera de alcance) | Mostrar identidad, roles y logout reales desde `useSession()`; omitir campana/ayuda falsas o dejarlas sin tráfico de red; el filtro de período vive dentro de cada módulo donde el endpoint lo soporta (`periodoAcademicoId` / `periodoInicialId`). |
| **FR-13 Donantes:** columna/KPI `Saldo Comprometido` y KPIs agregados globales | `DonanteResumenDto` / `DonanteDetalleDto` traen `saldoTotalHistorico` y `saldoDisponibleAsignacion`, no `saldoComprometido` ni endpoint agregado de KPIs | Derivar `comprometido = saldoTotalHistorico - saldoDisponibleAsignacion` por fila y sumar los KPIs sobre la respuesta paginada (indicando en subtítulo cuando aplica al lote cargado). |
| **FR-13 Donantes:** botón "Descargar reporte contable" | No existe endpoint de exportación en `DonantesController.cs` | Implementar exportación **CSV en cliente** con los registros visibles. |
| **FR-13 Donantes:** edición completa de ficha de donante | Solo existe `PUT /api/v1/donantes/{id}/contacto` (`email`, `telefono`, `direccionFiscal`, `contactoPrincipal`) | Mostrar razón social, tipo e identificación fiscal como solo lectura en modo edición y enviar solo los campos de contacto. |
| **FR-13 Donantes:** comprobante acepta "PDF / Imagen" | El escenario de `ms-prg/donantes/spec.md` exige `urlComprobanteFirebase` bajo `/donantes/{donanteId}/aportes/{uuid}.pdf` | Mantener soporte del `StorageAdapter` (priorizando PDF en el texto guía del dropzone) y propagar cualquier error `400 COMPROBANTE_REQUERIDO` del backend vía `ProblemAlert`. |
| **FR-14 Universidades:** botón "Editar" ficha base de universidad | No existe `PUT /api/v1/universidades/{id}` en `UniversidadesController.cs` | No ofrecer formulario de edición ficticio; las mutaciones disponibles son alta inicial, nuevos convenios, vencimiento de convenios, alta de carreras y publicación de aranceles. |
| **FR-14 Universidades:** KPIs globales de "Intercambio Automatizado" y "Arancel Promedio Ref." | `UniversidadResumenDto` no incluye `permiteIntercambioAutomaticoDatos` ni arancel promedio; no existe endpoint agregado | Calcular "Instituciones" y "Carreras Validadas" del listado real; mostrar "Intercambio automático" y "Arancel vigente" desde el detalle de la universidad/carrera seleccionada (o `N/D` si no hay datos). |
| **FR-14 Universidades:** campo `Fecha Efectiva Desde` en formulario de nuevo arancel y `Exportar Reporte` | `ActualizarCostoMatriculaRequest` solo recibe `periodoAcademicoId`, `montoReferenciaMatricula` y `moneda` (la fecha la fija el servidor); no hay endpoint de export | Omitir el input editable `Fecha Efectiva Desde` (mostrar texto informativo "asignada automáticamente al publicar") y resolver exportación con CSV cliente. |
| **FR-11 Programas:** edición de datos base de un programa existente y cambio manual de estado | No existe `PUT /api/v1/programas/{id}` ni endpoint de transición manual de estado | Paso 1 crea un programa nuevo (`POST /api/v1/programas`) o muestra los datos base en **solo lectura** si se seleccionó uno existente. El estado se actualiza automáticamente desde el backend (ej. al completar `PUT .../configuracion-elegibilidad`). |
| **FR-11 Programas:** tabla de asignaciones muestra nombre del donante | `AsignacionFondoProgramaDto` contiene `donanteId` (GUID), no `razonSocialNombre` | Cruzar `donanteId` contra el mapa cargado desde `GET /api/v1/donantes` (con fallback a GUID truncado). |
| **FR-11 Programas:** pills de universidades y carreras elegibles por nombre | `CriteriosElegibilidadProgramaDto` usa `universidadesElegiblesIds` y `carrerasElegiblesIds` (GUIDs) | Cargar opciones desde `GET /api/v1/universidades` y `GET /api/v1/universidades/{id}` para mostrar etiquetas legibles y enviar los GUIDs reales. |
| **FR-12 Presupuesto:** etiqueta `comprometidoBecasActivas` en KPI 2 | `BalancePresupuestarioProgramaResponse` expone `presupuestoReservado` (no un campo separado `comprometidoBecasActivas`) | Mostrar `presupuestoReservado` como valor real en la tarjeta 2 con subtítulo aclaratorio ("Incluye fondos reservados; desglose separado no expuesto por el backend"). |
| **FR-12 Presupuesto:** columna `Autor` con nombre humano y búsqueda libre `REF-...` | `MovimientoPresupuestarioResponse` devuelve `usuarioAutorId` (GUID) y `GET .../movimientos` filtra `referenciaExternaId` como `Guid?` | Mostrar `usuarioAutorId` truncado con botón copiar (sin inventar nombres); validar formato GUID en el filtro de búsqueda antes de enviarlo al backend; incluir los 8 valores reales de `TipoMovimientoPresupuestario` (`ASIGNACION_DONANTE`, `REAJUSTE_DONANTE`, `RESERVA_CUPO`, `CONFIRMACION_RESERVA`, `ACTIVACION_BECA`, `CONFIRMACION_DESEMBOLSO`, `LIBERACION_RESERVA`, `CIERRE_PERIODO`). |
| **FR-12 Presupuesto:** "Exportar bitácora" y badge "huella SHA-256" | No existe endpoint de export ni campo hash en `MovimientoPresupuestarioResponse` | Implementar exportación CSV cliente; usar etiqueta fiel "Registro inmutable · Solo lectura" sin afirmar hash SHA-256 inexistente en el payload. |

### 5. PBAC y manejo de errores

- Los botones de mutación se protegen con `PermissionGate` cuando aplique (nota: los controladores públicos de `ms-prg` no exigen aún políticas explícitas en todos los endpoints, pero la UI respeta permisos si el token los incluye y siempre maneja `403 PERMISO_DENEGADO` vía `ProblemAlert` si el backend rechaza la operación).
- Todo error HTTP (`400`, `401`, `403`, `404`, `409`, `412`, `422`) se renderiza mediante `ProblemAlert` usando las propiedades de `ApiProblemError` (`title`, `detail`, `codigo`, `errors`).

## Risks / Trade-offs

- **Catálogos paginados para selectores/cruce de nombres:** `GET /api/v1/donantes` y `GET /api/v1/universidades` están paginados. **Mitigación:** solicitar `tamanoPagina=100` para poblar selectores y mapas de cruce en FR-11, con fallback a GUID truncado si un ID no está en la primera página.
- **Ausencia de `PUT` para ficha base de programas/universidades:** El usuario no podrá editar campos base tras la creación. **Mitigación:** explicitarlo en la interfaz con badges de "Solo lectura" y avisos claros para evitar expectativas engañosas.
- **Alineación visual con Stitch sin `.local/stitch/`:** Se usarán iconos de `lucide-react` en lugar de Material Symbols CDN y `next/font/google` en lugar de `<link>` manuales, preservando fidelidad de layout, jerarquía, colores y espaciado.
