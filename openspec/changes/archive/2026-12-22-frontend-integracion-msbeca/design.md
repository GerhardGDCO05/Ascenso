# Design

## Context

Ver `proposal.md` para la motivación. El portal ya dispone de:

- Layout autenticado en `frontend/src/app/(dashboard)/layout.tsx` con `AuthGuard` y `Topbar`.
- Proxy BFF en `frontend/src/app/api/proxy/[service]/[...path]/route.ts` con allowlist de cabeceras y reenvío de `ProblemDetails`.
- Cliente HTTP en `frontend/src/lib/api/client.ts` y parseo de errores en `frontend/src/lib/api/problem-details.ts`.
- Panel `/becas` y nueve secciones visuales creadas en el cambio archivado `2026-12-21-frontend-vistas-msbeca`.
- Contratos públicos parciales de `MS-BECA` para otorgamiento, desembolsos, renovaciones, pausas y reportes académicos, sin endpoints de listado transversal, panel consolidado, configuración, historial unificado ni catálogo de reportes.

La integración debe conservar la interfaz y los textos de dominio existentes, no simular datos cuando el backend no responde y mantener las consultas planificadas listas para cuando se publiquen los contratos faltantes.

## Goals / Non-Goals

**Goals:**

- Centralizar los contratos, la normalización de enumeraciones y las utilidades de comando de becas en `frontend/src/lib/api/ms-becas/`.
- Conectar las diez rutas (`/becas` y las nueve secciones) con operaciones reales cuando el contrato está disponible y con consultas planificadas explícitamente marcadas cuando no lo está.
- Aplicar idempotencia en comandos, autorización OTP donde corresponde y validaciones de dominio equivalentes a las del backend antes de enviar solicitudes.
- Gestionar permisos por rol en la interfaz sin sustituir la autorización definitiva del servicio.
- Presentar estados de carga, error, contrato pendiente, servicio no disponible y permisos de forma consistente mediante componentes compartidos.
- Mantener terminología de dominio en español y eliminar referencias visibles a microservicios.

**Non-Goals:**

- Implementar o modificar endpoints en `MS-BECA` u otros microservicios.
- Ejecutar flujos E2E contra backends que no están levantados en el entorno local.
- Marcar como completados los RF de `MS-BECA` en los roadmaps.
- Cambiar el esquema de autenticación, el layout `(dashboard)` o la navegación global del `Topbar`.

## Decisions

### 1. Capa de API por servicio bajo `frontend/src/lib/api/ms-becas/`

Se crean módulos separados por agregado o flujo (`becas`, `ofertas`, `desembolsos`, `renovaciones`, `pausas`, `reportes-academicos`, `panel`, `historial`, `reportes`, `configuracion`) junto con `types.ts`, `catalogo.ts`, `http.ts` y `formatters.ts`.

- **Ventaja:** cada vista consume funciones tipadas y mantiene el mismo patrón que el resto del frontend (`frontend/src/lib/api/<servicio>/...`), sin acoplar componentes a rutas HTTP concretas.
- **Alternativa considerada:** llamar a `apiGet`/`apiPost` directamente desde los componentes. Se descarta para evitar duplicación de validaciones, cabeceras y normalización.

### 2. Contratos reales y consultas planificadas

Los servicios distinguen operaciones reales (consulta por identificador, emisión/aceptación de oferta, gestión de desembolsos, renovaciones, pausas y reportes académicos) de consultas planificadas contra rutas aún no publicadas por el backend. Las consultas planificadas invocan rutas reales del proxy BFF y las vistas interpretan `404`, `405` o `501` como contrato pendiente, y fallos de red o `502`/`503` como servicio no disponible.

- **Ventaja:** las vistas quedan listas para conectarse en cuanto el backend publique los endpoints, sin presentar datos ficticios ni ocultar la ausencia de contrato.
- **Alternativa considerada:** devolver arreglos vacíos locales para las consultas faltantes. Se descarta porque ocultaría el estado real de integración y mezclaría datos simulados con respuestas reales.

### 3. Cabeceras de comando, idempotencia, OTP y errores

`http.ts` encapsula la generación de `Idempotency-Key` para comandos `POST`, el envío de `X-Autorizacion-OTP-Id` cuando la operación lo requiere, la detección de errores de contrato pendiente o servicio no disponible y la sanitización de textos visibles. El proxy BFF permite reenviar `x-autorizacion-otp-id` y `problem-details.ts` acepta propiedades `codigo` o `code`.

- **Ventaja:** las vistas no repiten lógica de seguridad ni de clasificación de errores.
- **Consideración:** cada `POST`/`PUT`/`PATCH`/`DELETE` bajo `/api/v1` debe incluir una clave de idempotencia de longitud válida; los reintentos deben reutilizar la clave cuando corresponda.

### 4. Validaciones de dominio y comprobantes PDF

Las vistas validan antes de enviar: justificaciones y motivos con longitud mínima/máxima, orden de fechas, número de periodos, promedio y coherencia académica, campos obligatorios por rol y comprobantes PDF con límite de 5 MB, firma `%PDF-` y huella SHA-256 calculada en el navegador.

- **Ventaja:** se evitan solicitudes inválidas y se replica el contrato multipart del backend para pausas y reportes académicos.
- **Consideración:** los formularios multipart envían los códigos de enumeración en mayúsculas esperados por los conversores del backend (`estadoMatricula=MATRICULADO`, `tipoPausa=PAUSA`, etc.).

### 5. Normalización de enumeraciones y lenguaje de dominio

`catalogo.ts` normaliza valores numéricos y cadenas con formato PascalCase o código a códigos de dominio en mayúsculas, centraliza etiquetas en español y variantes de badge, y ofrece conversores para formularios multipart. Los mensajes visibles se sanitizan para reemplazar referencias técnicas como `MS-BECA` por términos de dominio (**Gestión de becas**, **Postulaciones**, **Programación académica**).

- **Ventaja:** los contratos devuelven representaciones heterogéneas y este punto único evita etiquetas inconsistentes o filtraciones de nombres técnicos.
- **Consideración:** los mapas cubren los enums conocidos de becas, ofertas, desembolsos, renovaciones, pausas y reportes; los valores desconocidos se conservan de forma legible.

### 6. Permisos por rol en la interfaz

`beca-session.ts` expone `usePermisosBeca` para derivar los roles de la sesión y habilitar o deshabilitar acciones según corresponda: solicitud de renovación o pausa para el becario propietario, evaluación/dictamen/reactivación/consecuencias para coordinación de programa con 2FA, y gestión de desembolsos según coordinación o administración financiera.

- **Ventaja:** la interfaz explica por qué una acción no está disponible y mantiene visible el alcance de cada rol.
- **Consideración:** el backend sigue siendo la autoridad final de autorización y titularidad.

### 7. Componentes compartidos de sección

`BecaSectionShell` concentra encabezado, referencia **Gestión de becas**, KPIs, filtros, acciones, avisos, estados de carga/vacío/error, paginación y contenido posterior a la tabla. `campos-beca.tsx` reutiliza estilos, avisos de éxito/pendiente/rol y resúmenes; `Modal` y `ProblemAlert` se reutilizan para formularios y errores.

- **Ventaja:** las nueve vistas mantienen consistencia visual y de accesibilidad, y reducen duplicación en el manejo de estados.
- **Consideración:** cada vista conserva su lógica de dominio y sus consultas, sin convertir el shell en un componente de negocio.

### 8. Flujos por sección

| Sección | Consulta real disponible | Contrato planificado / flujos principales |
| --- | --- | --- |
| `/becas` | — | Resumen operativo planificado; seis KPIs y actividad solo si el servicio responde; nueve accesos |
| `/becas/ofertas` | Obtener, emitir, aceptar, rechazar y anular oferta | Listado transversal y adjudicables planificados |
| `/becas/otorgamiento` | Emitir y obtener oferta por identificador | Postulaciones adjudicables planificadas |
| `/becas/otorgadas` | Obtener beca, compromiso e historial embebido; ciclo de vida y firma de compromiso | Listado transversal de becas planificado |
| `/becas/desembolsos` | Calendarios, cuotas, datos de pago, ejecución, incidencias, reintentos y confirmación con OTP por beca | Listado transversal planificado |
| `/becas/renovaciones` | Renovaciones por beca, detalle, solicitud y evaluación con 2FA | Listado transversal planificado |
| `/becas/pausas` | Solicitud multipart con PDF/SHA-256, evaluación y reactivación | Listado transversal planificado |
| `/becas/historial` | Historial embebido en `obtenerBeca` | Historial unificado planificado |
| `/becas/reportes` | Registro, consulta, evaluación, confirmación y consecuencia de reportes académicos; OTP en revocación | Catálogo y generación de reportes planificados |
| `/becas/configuracion` | — | Consulta de parámetros por tipo/origen planificada y solo lectura |

### 9. Rutas y navegación

Las nueve páginas bajo `frontend/src/app/(dashboard)/becas/` ahora montan sus vistas conectadas. Se mantiene el layout `(dashboard)` con `AuthGuard` y `Topbar`, el enlace **Volver al panel de becas** y el resaltado de `/becas` por prefijo.

## Risks / Trade-offs

- **Contratos backend ausentes o en evolución:** las consultas planificadas pueden requerir ajustes cuando `MS-BECA` publique los endpoints. **Mitigación:** tipos y funciones aislados por servicio, estados explícitos de contrato pendiente y sin datos simulados.
- **Backends no disponibles en local:** no se pudo validar el comportamiento extremo a extremo contra `MS-BECA` (`8081`) ni `MS-PRG` (`5121`), y las variables de otros servicios están vacías. **Mitigación:** verificación estática con `typecheck`, `lint`, validación estricta de OpenSpec, revisión de contratos y comprobación de que las diez rutas responden `200` en el servidor local.
- **Duplicación entre validación frontend y backend:** los límites de dominio podrían divergir si el backend cambia. **Mitigación:** las constantes y validaciones están centralizadas en las vistas/servicios y documentadas en la especificación; cualquier error del backend se presenta mediante `ProblemAlert`.
- **Flujos con dependencia de otros servicios:** la aplicación de consecuencias de permanencia y la revocación pueden responder `503` por contratos financieros pendientes. **Mitigación:** la vista muestra aviso explícito y no marca la operación como aplicada.
- **Cobertura E2E incompleta:** los RF de `MS-BECA` siguen sin marcar en los roadmaps. **Mitigación:** registrar la limitación en la bitácora y no declarar cierres funcionales no verificados.

## Migration Plan

No aplica migración de datos ni cambios de infraestructura. Los cambios son de frontend y de la especificación OpenSpec; al desplegar `frontend/` las vistas consumen el proxy BFF existente. Para revertir, se restauran los componentes, las vistas y la capa `ms-becas` a su versión anterior y se revierte la allowlist de cabeceras del proxy; no hay estado persistente que migrar.
