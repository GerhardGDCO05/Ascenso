# Tasks

## 1. Capa de API de becas y proxy BFF

- [x] 1.1 Crear `frontend/src/lib/api/ms-becas/types.ts` con los contratos de lectura y escritura reales de becas, ofertas, otorgamiento, desembolsos, renovaciones, pausas y reportes académicos, así como los contratos planificados de panel, listados transversales, historial unificado, reportes y configuración.
- [x] 1.2 Implementar `frontend/src/lib/api/ms-becas/http.ts` con cabeceras de comando (`Idempotency-Key` y `X-Autorizacion-OTP-Id`), detección de contrato pendiente (`404`, `405`, `501`) y servicio no disponible (`502`, `503`, red), cálculo SHA-256, validación PDF (`%PDF-`, 5 MB) y sanitización de textos visibles.
- [x] 1.3 Implementar `frontend/src/lib/api/ms-becas/catalogo.ts` y `formatters.ts` con mapas de enumeraciones numéricas y textuales, etiquetas en español, variantes de badge, conversión de enums para formularios multipart y formateadores de fecha/moneda/identificadores.
- [x] 1.4 Implementar los servicios reales de becas, ofertas, desembolsos, renovaciones, pausas y reportes académicos bajo `frontend/src/lib/api/ms-becas/`; verificado con `npm run typecheck`.
- [x] 1.5 Implementar los servicios planificados de panel, historial, reportes y configuración, y los listados transversales de ofertas, otorgamiento, becas, desembolsos, renovaciones y pausas contra rutas reales del proxy BFF sin datos simulados.
- [x] 1.6 Añadir `x-autorizacion-otp-id` a `HEADERS_SOLICITUD_PERMITIDOS` en `frontend/src/app/api/proxy/[service]/[...path]/route.ts` y aceptar `code` o `codigo` en `frontend/src/lib/api/problem-details.ts`.

## 2. Componentes compartidos y permisos

- [x] 2.1 Crear `frontend/src/components/becas/beca-section-shell.tsx` con encabezado de sección, referencia **Gestión de becas**, KPIs, filtros conectados, acciones, avisos, estados de carga/vacío/error, paginación y contenido posterior a la tabla.
- [x] 2.2 Crear `frontend/src/components/becas/campos-beca.tsx` con estilos y componentes reutilizables de avisos (`AvisoExitoBeca`, `AvisoPendienteContrato`, `AvisoRolBeca`), resúmenes y selector/validación de PDF.
- [x] 2.3 Crear `frontend/src/components/becas/beca-session.ts` con `usePermisosBeca` para habilitar o restringir acciones según los roles de la sesión y mostrar explicaciones cuando falta el rol requerido.
- [x] 2.4 Actualizar `beca-section-configs.ts` y `beca-section-view.tsx` para usar etiquetas de dominio, filtros conectados y el nuevo shell sin referencias técnicas visibles.

## 3. Secciones conectadas

- [x] 3.1 Conectar `panel-becas-view.tsx` al resumen operativo planificado, mostrar seis KPIs y actividad solo desde la respuesta, aviso explícito de pendiente/no disponible y nueve accesos operativos.
- [x] 3.2 Conectar `ofertas-view.tsx` con listado planificado y operaciones reales de obtención, emisión, aceptación, rechazo y anulación de oferta.
- [x] 3.3 Conectar `otorgamiento-view.tsx` con adjudicables planificados y emisión/consulta real de oferta.
- [x] 3.4 Conectar `otorgadas-view.tsx` con listado planificado y consulta de beca, ciclo de vida, compromiso e historial embebido.
- [x] 3.5 Conectar `desembolsos-view.tsx` con listado planificado y flujos reales de calendario, programación, cuota, datos de pago con OTP, ejecución, incidencias, reintentos y confirmación con OTP.
- [x] 3.6 Conectar `renovaciones-view.tsx` con listado planificado y consulta por beca, detalle, solicitud y evaluación con 2FA.
- [x] 3.7 Conectar `pausas-view.tsx` con listado planificado y solicitud multipart con PDF/SHA-256, evaluación y reactivación.
- [x] 3.8 Conectar `historial-view.tsx` con historial unificado planificado y consulta real del historial embebido en la beca.
- [x] 3.9 Conectar `reportes-view.tsx` con catálogo/generación planificados y flujo completo de reportes académicos: registro multipart, consulta, evaluación, confirmación y aplicación de consecuencia con OTP cuando corresponde.
- [x] 3.10 Conectar `configuracion-view.tsx` con consulta planificada de parámetros, filtros por tipo y origen, detalle de solo lectura y estado pendiente explícito.
- [x] 3.11 Actualizar las nueve páginas bajo `frontend/src/app/(dashboard)/becas/*/page.tsx` para renderizar sus vistas conectadas y mantener `/becas` con el panel conectado.

## 4. Lenguaje de dominio y normalización

- [x] 4.1 Sustituir referencias visibles a `MS-BECA` por **Gestión de becas** y **Otorgamiento y seguimiento**, y sanitar mensajes de backend mediante `textoVisibleBeca` / `errorVisibleBeca`.
- [x] 4.2 Normalizar enumeraciones en los servicios de renovaciones, pausas, reportes académicos, configuración y reportes, y enviar códigos en mayúsculas en los formularios multipart; verificado por inspección y `npm run typecheck`.

## 5. Especificación y verificación

- [x] 5.1 Actualizar `openspec/specs/frontend/becas/spec.md` con el comportamiento integrado, estados explícitos, validaciones, permisos y normalización; validado con `openspec validate frontend/becas --type spec --strict`.
- [x] 5.2 Ejecutar `npm run typecheck`, `npm run lint`, `git diff --check` y la comprobación de las diez rutas (`/becas` y las nueve secciones) contra el servidor local con respuestas `200`.
- [x] 5.3 Documentar las limitaciones de backend no disponible y los contratos pendientes en la bitácora de cierre, sin marcar RF de `MS-BECA` como completados en los roadmaps.

## Workflow follow-up

- Archivar el cambio en `openspec/changes/archive/2026-12-22-frontend-integracion-msbeca/` con sus artefactos completos y bitácora de cierre.
- Verificar que `openspec/specs/frontend/becas/spec.md` conserve la especificación integrada y que no queden cambios sin confirmar ajenos al archivo histórico.
