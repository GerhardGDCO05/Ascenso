# Tasks

## 1. Proxy BFF y configuración de `ms-aud`

- [x] 1.1 Extraer o definir la lista `HEADERS_RESPUESTA_PERMITIDOS` (`content-type`, `etag`, `content-disposition`, `x-codigo-verificacion`, `x-hash-sha256`, `x-neto-desembolsado`) y el helper de copia de encabezados de respuesta, conectándolo en `frontend/src/app/api/proxy/[service]/[...path]/route.ts`, y verificar mediante una prueba unitaria ligera con `node --test` que se reenvían exactamente esos 6 encabezados cuando existen y se omiten encabezados no permitidos o ausentes.
- [x] 1.2 Verificar `frontend/src/lib/api/config.ts` (`aud -> MS_AUD_API_URL`) y actualizar `frontend/.env.example` para documentar `MS_AUD_API_URL=http://127.0.0.1:8084` en correspondencia con `compose.yaml`; verificar revisando el diff de ambos archivos.

## 2. Integración de `/becas/historial` con `ms-aud` (`RF-18` / `RF-28`)

- [x] 2.1 Actualizar los contratos y el servicio `frontend/src/lib/api/ms-becas/historial.service.ts` (y `frontend/src/lib/api/ms-becas/types.ts` según corresponda) para reemplazar la llamada a `api/v1/becas/historial` por llamadas reales al proxy `"aud"` hacia `GET api/v1/historial/becarios`, `GET api/v1/historial/becarios/{postulanteId}` y `GET api/v1/historial/mi-historial`, mapeando fielmente `PaginaResultado<T>`, `EstadoBecaDto`, `HechoHistorialDto`, `FichaHistorialDto` y `AlertaDobleBeneficioDto`; verificar con `npm.cmd --prefix frontend run typecheck`.
- [x] 2.2 Adaptar `frontend/src/components/becas/historial-view.tsx` y `frontend/src/components/becas/beca-section-configs.ts` para renderizar los datos reales de `ms-aud` según el rol (`buscarBecariosHistorial` + ficha integral por `postulanteId` con becas de la persona, último estado, hechos cronológicos y alertas de doble beneficio para roles administrativos, y `obtenerMiHistorialBecario` para `BECARIO`), manteniendo la consulta directa de beca por UUID; verificar que no queden referencias al endpoint inexistente `api/v1/becas/historial` y que `typecheck` pase sin errores.

## 3. Copy neutro en UI de carga de documentos

- [x] 3.1 Reemplazar las menciones visibles al usuario de `"Firebase Storage"` o `"Firebase"` en `frontend/src/components/ui/file-upload-dropzone.tsx`, `frontend/src/components/donantes/donantes-view.tsx`, `frontend/src/components/donantes/registrar-aporte-drawer.tsx`, `frontend/src/components/universidades/registrar-universidad-modal.tsx` y `frontend/src/components/universidades/universidades-view.tsx` por copy neutro orientado al dominio, sin alterar variables de entorno ni módulos/propiedades técnicas; verificar con búsqueda en `frontend/src/components/` que no queden textos visibles con `"Firebase"`.

## 4. Verificación integral del frontend

- [x] 4.1 Ejecutar `npm.cmd --prefix frontend run lint`, `npm.cmd --prefix frontend run build` y la prueba unitaria del proxy BFF, confirmando salida exitosa en cero errores y que `git status -sb` solo incluya cambios dentro de `frontend/` (y artefactos de OpenSpec) sin tocar `Apps/services/` ni `compose.yaml`.

## Workflow follow-up

- Presentar al usuario el diff resumido (incluyendo el mapeo `historial.service.ts` vs `HistorialController.cs`) y los resultados de `lint`/`build`/tests antes de cualquier `git commit` o `git push`.
- Archivar el cambio de OpenSpec tras aprobación del usuario.
