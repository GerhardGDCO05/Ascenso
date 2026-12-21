# Design

## Context

Ver `proposal.md` para la motivación. El portal ya dispone de:

- Layout autenticado en `frontend/src/app/(dashboard)/layout.tsx` que envuelve las vistas con `AuthGuard` y `Topbar`.
- Entrada **Panel de Becas** (`/becas`) en `NAV_ITEMS` del `Topbar`; la detección de ruta activa resalta `/becas` y cualquier subruta por prefijo.
- Primitivos de UI institucionales en `frontend/src/components/ui/`: `Badge`, `EmptyState` y `KpiCard`.
- Panel inicial `/becas` ya creado en `frontend/src/components/becas/panel-becas-view.tsx`.

El alcance de este cambio es exclusivamente la estructura visual de las nueve secciones de `MS-BECA`. No existen aún contratos de lectura ni de escritura conectados en el frontend para esas secciones, y la regla del proyecto es no mostrar datos ficticios.

## Goals / Non-Goals

**Goals:**

- Exponer desde `/becas` accesos navegables a las nueve secciones operativas de `MS-BECA`.
- Reutilizar una única vista seccional parametrizada por configuración declarativa, evitando duplicar maquetación en nueve componentes.
- Mostrar de forma explícita el estado pendiente de contrato en cada sección, con KPIs en `—`, tabla vacía y controles de acción/filtro deshabilitados.
- Mantener la estética institucional (`Ascenso Higher Ed Portal`), el comportamiento responsivo y la accesibilidad básica del shell existente.

**Non-Goals:**

- Consumir endpoints de `MS-BECA` o de otros microservicios, ni crear clientes/servicios tipados en esta fase.
- Implementar filtros, paginación, acciones de escritura o flujos de negocio de los RF de `MS-BECA`.
- Modificar `middleware.ts`, `Topbar`, `AuthGuard` o el layout `(dashboard)`.
- Alterar el backend, los contratos de integración, Keycloak o la infraestructura.

## Decisions

### 1. Vista seccional única con configuración declarativa

Se crea `BecaSectionView` en `frontend/src/components/becas/beca-section-view.tsx` y un objeto `configuracionesBecas` en `frontend/src/components/becas/beca-section-configs.ts`. Cada ruta de sección es un wrapper mínimo que pasa su configuración a la vista.

- **Ventaja:** las nueve rutas comparten estructura, estilos y comportamiento; la futura conexión de contratos se concentra en la configuración y en la vista compartida.
- **Alternativa considerada:** crear nueve componentes independientes. Se descarta por duplicación masiva y alto riesgo de divergencia visual antes de tener contratos reales.

### 2. Modelo de configuración de cada sección

Cada entrada de `configuracionesBecas` define:

- `label`, `title`, `description` e `icon` (Lucide) para el encabezado.
- `status` y `statusVariant` para comunicar el estado de integración (`Contrato pendiente`, `Integración pendiente`, `Datos pendientes`, `Diseño inicial` o `Consulta disponible al integrar contratos`).
- `actionLabel` opcional para mostrar una acción primaria deshabilitada con título explicativo.
- `filters`: búsqueda de texto o `select` con opciones estáticas; el botón **Aplicar filtros** permanece deshabilitado.
- `columns`: cabecera de la tabla de registros.
- `emptyTitle` y `emptyDescription`: mensaje de estado vacío que explica qué contrato falta.
- `kpis`: cuatro tarjetas con valor `—`, color de acento, icono y pie descriptivo.

Las opciones y columnas declaradas usan terminología de dominio de `MS-BECA` cuando ya está definida (por ejemplo estados de oferta, desembolso y pausa) y se marcan como estáticas hasta que el contrato real las confirme.

### 3. Mapa de rutas y secciones

| Ruta | Configuración | Estado mostrado | Acción deshabilitada |
| --- | --- | --- | --- |
| `/becas/ofertas` | `ofertas` | `Contrato pendiente` | `Nueva oferta` |
| `/becas/otorgamiento` | `otorgamiento` | `Integración pendiente` | `Emitir oferta` |
| `/becas/otorgadas` | `otorgadas` | `Contrato pendiente` | — |
| `/becas/desembolsos` | `desembolsos` | `Integración pendiente` | `Programar desembolso` |
| `/becas/renovaciones` | `renovaciones` | `Datos pendientes` | `Iniciar renovación` |
| `/becas/pausas` | `pausas` | `Integración pendiente` | `Solicitar pausa` |
| `/becas/historial` | `historial` | `Contrato pendiente` | — |
| `/becas/reportes` | `reportes` | `Diseño inicial` | `Generar reporte` |
| `/becas/configuracion` | `configuracion` | `Consulta disponible al integrar contratos` | — |

Cada ruta se implementa como `page.tsx` de menos de diez líneas dentro de `frontend/src/app/(dashboard)/becas/`, siguiendo el patrón de las rutas existentes.

### 4. Panel de Becas como punto de entrada

`PanelBecasView` mantiene los seis KPIs en estado pendiente y reemplaza los accesos sin destino por nueve tarjetas con `href` a las rutas anteriores. Cada tarjeta conserva el badge **Próximamente** y el enlace visual **Ver módulo**. La sección de actividad reciente continúa usando `EmptyState` y el aviso inferior declara que el panel es visual y no muestra datos ficticios.

### 5. Protección de rutas y navegación

Las nuevas páginas viven dentro del grupo `(dashboard)`, por lo que heredan `AuthGuard`, `Topbar` y el layout institucional. No se añaden entradas ni prefijos a `middleware.ts` porque el grupo `(dashboard)` ya exige sesión autenticada en cliente y el `Topbar` ya resalta `/becas` y sus subrutas por prefijo. El enlace **Volver al panel de becas** de `BecaSectionView` navega a `/becas`.

### 6. Accesibilidad y comportamiento responsivo

La vista compartida usa encabezados semánticos, `aria-label` en la sección de resumen, etiquetas asociadas a los controles de filtro y cabecera de tabla con `th`. Las rejillas de accesos, KPIs y filtros se adaptan de móvil a escritorio con utilidades Tailwind ya presentes en el proyecto.

## Risks / Trade-offs

- **Desalineación futura entre opciones estáticas y contratos reales:** las opciones de filtro y columnas se definieron con la terminología conocida de `MS-BECA`, pero podrían cambiar al integrar los endpoints. **Mitigación:** centralizar todo en `beca-section-configs.ts` y marcar cada estado como pendiente para evitar que se interpreten como funcionalidad activa.
- **Controles que parecen interactivos pero están deshabilitados:** los selects y búsquedas permiten ver la futura estructura, aunque no ejecutan consultas. **Mitigación:** el botón **Aplicar filtros** y las acciones primarias están deshabilitados con título explicativo; el estado vacío y los KPIs en `—` comunican que no hay datos conectados.
- **Cobertura funcional incompleta de los RF de `MS-BECA`:** estas vistas no cierran ningún RF ni contrato de integración. **Mitigación:** documentar explícitamente el fuera de alcance en propuesta, diseño y bitácora, y mantener los RF sin marcar en los roadmaps hasta contar con integración real.

## Migration Plan

No aplica migración de datos ni cambios de infraestructura. Las rutas se incorporan al build de Next.js y quedan disponibles al desplegar `frontend/`. Para revertir, basta con eliminar las nueve páginas, los dos componentes nuevos y restaurar `panel-becas-view.tsx`; no hay estado persistente ni cambios de backend que deshacer.
