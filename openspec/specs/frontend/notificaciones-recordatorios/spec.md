# frontend/notificaciones-recordatorios Specification

## Purpose

Definir el comportamiento funcional, contratos 1:1, seguridad PBAC/2FA, mapeo seguro de destinos internos y experiencia de usuario en lenguaje ubicuo de la **Bandeja Interna de Notificaciones** (`/notificaciones` y campana en `Topbar`) y la **Configuración de Recordatorios del Comité** (`/administracion/recordatorios` y acceso contextual en `/comites`) en `frontend/`, conectadas exclusivamente a los 4 endpoints reales de `RF-31` en `ms-plt` a través del proxy BFF `"plt"`.

## Requirements

### Requirement: Contratos 1:1 y Servicios Tipados para Comunicaciones y Recordatorios (`ms-plt`)
El sistema SHALL extender aditivamente `frontend/src/lib/api/ms-plt/types.ts` (reutilizando `ListaPaginadaPltDto<T>`) con los 6 tipos de enumeraciones `UPPER_SNAKE_CASE` y DTOs reales de comunicaciones, y exponer `notificaciones.service.ts` y `recordatorios.service.ts` vía `@/lib/api/client` (`"plt"`) codificando parámetros de ruta con `encodeURIComponent(...)`.

#### Scenario: Consulta paginada, conteo ligero de no leídas y marcado de lectura de notificaciones
- **GIVEN** un usuario interno autenticado que interactúa con la campana del `Topbar` o la bandeja `/notificaciones`
- **WHEN** el cliente consulta sus notificaciones, calcula el contador de no leídas o marca una notificación como leída
- **THEN** `listarMisNotificaciones` invoca `GET /api/proxy/plt/api/v1/notificaciones/mias` con `soloNoLeidas`, `pagina` (`>= 1`) y `tamanoPagina` acotado al rango `1..50` (por defecto `20`)
- **AND** `contarMisNotificacionesNoLeidas` invoca `GET /api/proxy/plt/api/v1/notificaciones/mias?soloNoLeidas=true&pagina=1&tamanoPagina=1` y retorna `totalRegistros`
- **AND** `marcarNotificacionLeida` invoca `POST /api/proxy/plt/api/v1/notificaciones/{notificacionId}/lectura` manejando limpiamente la respuesta `204 No Content` sin error de parseo JSON.

#### Scenario: Consulta y actualización de configuración de recordatorios de evaluación del comité
- **GIVEN** un usuario autorizado en `/administracion/recordatorios` con un `programaBecaId` seleccionado
- **WHEN** consulta o guarda la configuración de recordatorios preventivos de evaluación del comité
- **THEN** `obtenerConfiguracionRecordatoriosComite` invoca `GET /api/proxy/plt/api/v1/programas/{programaBecaId}/configuracion-recordatorios/evaluacion-comite` retornando `ConfiguracionRecordatorioDto`
- **AND** `configurarRecordatoriosComite` invoca `PUT /api/proxy/plt/api/v1/programas/{programaBecaId}/configuracion-recordatorios/evaluacion-comite` enviando `{ diasAnticipacion, activo }` y retornando `ConfiguracionRecordatorioDto` actualizado.

### Requirement: Ruta Protegida `/notificaciones`, Bandeja Paginada, KPIs y Marcado de Lectura
El sistema SHALL proteger `/notificaciones` exclusivamente para equipo interno en `middleware.ts`, implementarla con un Server Component mínimo (`<= 15` líneas) que resuelva `await searchParams` (`soloNoLeidas`, `pagina`) sin `useSearchParams`, y presentar en la bandeja KPIs compactos, filtro **Todas** / **No leídas**, listado paginado de 20 elementos, etiquetas legibles en español y marcado individual de lectura sincronizado con la campana del `Topbar`.

#### Scenario: Protección de `/notificaciones` frente a visitantes anónimos y perfiles exclusivos de Postulante
- **GIVEN** un visitante sin sesión válida o un usuario autenticado con rol exclusivo de Postulante
- **WHEN** intenta acceder a `/notificaciones` o cualquier subruta `/notificaciones/...`
- **THEN** el middleware redirige al visitante no autenticado a `/login` preservando la ruta de retorno, o redirige al perfil exclusivo de Postulante a `/convocatorias-abiertas`.

#### Scenario: Visualización paginada, KPIs y filtro rápido Todas / No leídas
- **GIVEN** un usuario interno autenticado con verificación en dos pasos activa que abre `/notificaciones` (con o sin `?soloNoLeidas=true&pagina=...`)
- **WHEN** carga la bandeja o alterna entre el filtro **Todas** y **No leídas**, o navega entre páginas
- **THEN** la vista muestra `KpiCard` compactas con el total de notificaciones no leídas y el total en bandeja, renderiza la lista paginada (`Pagination`, `tamanoPagina = 20`) reiniciando a página `1` al cambiar el filtro, y presenta en español natural la prioridad (destacando `ALTA`), el tipo de hito, el estado de entrega de correo (`ENVIADA`, `PENDIENTE`, `FALLIDA`), el tipo de entidad (`CONVOCATORIA`, `BECA`, `REPORTE_ACADEMICO`, `EVALUACION_PERMANENCIA`), las fechas en formato legible y el mensaje sin exponer valores crudos `UPPER_SNAKE_CASE` ni `entidadId` técnico como identificador principal.

#### Scenario: Marcado como leída con actualización sincronizada y manejo de 404/409
- **GIVEN** una notificación no leída (`leida === false`) visible en `/notificaciones`
- **WHEN** el usuario pulsa **Marcar como leída**
- **THEN** el sistema invoca `POST /api/proxy/plt/api/v1/notificaciones/{notificacionId}/lectura`, actualiza inmediatamente la fila reflejando el estado leído (ocultando el botón de marcar como leída y actualizando contadores/filtros) y emite el evento de ventana `ascenso:notificaciones-actualizadas` para refrescar el badge del `Topbar`
- **AND** ante `404 NOTIFICACION_NO_ENCONTRADA` o `409 CONCURRENCY_CONFLICT` muestra una alerta humanizada en español sin romper la bandeja ni perder la paginación vigente.

### Requirement: Resolución Segura de Destino de Acción y Manejo Explícito de `401 SEGUNDO_FACTOR_REQUERIDO` en `/notificaciones`
El sistema SHALL evitar utilizar como enlace directo las URLs absolutas externas o inexistentes provenientes de `urlAccion` en `ms-plt`, resolviendo en su lugar un destino interno seguro según `tipoHito` y `entidadTipo` hacia rutas reales del portal, y SHALL presentar un aviso explícito en español ante `401 SEGUNDO_FACTOR_REQUERIDO` sin provocar bucles de recarga o cierre de sesión.

#### Scenario: Mapeo determinista de botón de acción hacia rutas válidas del portal
- **GIVEN** una notificación en `/notificaciones` cuyo `urlAccion` apunta a una ruta externa o inexistente (por ejemplo `https://plataforma.ascenso.edu/evaluaciones/convocatorias/...`) o es `null`
- **WHEN** la tarjeta construye la acción navegable mediante `resolverDestinoNotificacion(notificacion)`
- **THEN** ignora la URL externa rota y mapea el destino seguro según el hito o entidad hacia rutas existentes del portal (`/evaluaciones` para hitos de evaluación del comité, `/becas/reportes` para hitos de reportes académicos, `/becas/otorgadas` para hitos de permanencia o entidad beca, y `/comites` cuando aplique a convocatoria sin hito de evaluación)
- **AND** solo renderiza el botón de navegación cuando existe una ruta válida del portal.

#### Scenario: Respuesta `401 SEGUNDO_FACTOR_REQUERIDO` en la bandeja `/notificaciones`
- **GIVEN** un usuario interno autenticado sin verificación en dos pasos activa en su token (por ejemplo un enlace institucional) que navega directamente a `/notificaciones`
- **WHEN** `GET /api/proxy/plt/api/v1/notificaciones/mias` responde `401` con código `SEGUNDO_FACTOR_REQUERIDO`
- **THEN** la pantalla muestra un estado informativo claro en español explicando que se requiere verificación en dos pasos activa para consultar las notificaciones
- **AND** no dispara reintentos automáticos en bucle ni cierra forzadamente la sesión.

### Requirement: Ruta Protegida `/administracion/recordatorios`, Autorización PBAC y Aislamiento de Estado por Programa
El sistema SHALL proteger `/administracion/recordatorios` para equipo interno mediante `middleware.ts` y `<PermissionGate permission="mensajeria:atender_postulaciones">`, utilizar un Server Component mínimo (`<= 15` líneas) con `await searchParams` para `programaId`, reutilizar `SelectorPrograma` + `cargarProgramasAuxiliares` sincronizando `?programaId=...` en la URL, y garantizar aislamiento estricto del estado del formulario al cambiar de programa.

#### Scenario: Bloqueo limpio sin llamadas no autorizadas cuando falta `mensajeria:atender_postulaciones`
- **GIVEN** un usuario interno autenticado cuyo arreglo de permisos no incluye `mensajeria:atender_postulaciones`
- **WHEN** intenta abrir `/administracion/recordatorios`
- **THEN** `middleware.ts` lo redirige a la primera pestaña administrativa autorizada (o `/` si no tiene ninguna), y si la vista llega a montarse sin ese permiso `<PermissionGate permission="mensajeria:atender_postulaciones">` muestra un aviso neutro de acceso restringido en español sin disparar peticiones `GET` ni `PUT` de recordatorios.

#### Scenario: Sincronización de `?programaId=...` en URL y aislamiento estricto al cambiar de programa
- **GIVEN** un usuario con permiso `mensajeria:atender_postulaciones` en `/administracion/recordatorios` que ha editado borradores, visto errores o mensajes de éxito para un Programa de Beca A
- **WHEN** selecciona un Programa de Beca B (o recarga la página con `?programaId=<id>`)
- **THEN** la URL se sincroniza con `?programaId=<id>` para restaurar la selección tras recargar
- **AND** al cambiar del Programa A al Programa B se reinicia completamente el estado del formulario, limpiando borradores no guardados, alertas de error y mensajes de éxito anteriores, e ignorando cualquier respuesta tardía de una consulta previa para evitar contaminar el programa recién seleccionado.

### Requirement: Configuración de Recordatorios de Evaluación del Comité y Detección de Valores Predeterminados (`esPorDefecto`)
El sistema SHALL etiquetar inequívocamente la vista como **Recordatorios de Evaluación del Comité** sin exponer controles para otros tipos de plazo inexistentes, destacar visualmente cuando la configuración devuelta corresponde al valor predeterminado del sistema (`esPorDefecto: true`), y ofrecer un editor validado de días de anticipación (`1..30`, sin duplicados, orden descendente) junto con el interruptor de activación y la fecha de última modificación.

#### Scenario: Visualización de programa con configuración predeterminada (`esPorDefecto === true`)
- **GIVEN** un usuario autorizado que selecciona un Programa de Beca sin configuración personalizada en `ms-plt`
- **WHEN** `GET .../configuracion-recordatorios/evaluacion-comite` devuelve `{ diasAnticipacion: [5, 2], activo: true, esPorDefecto: true, fechaUltimaModificacion: null }`
- **THEN** la interfaz muestra un banner y badge informativo claro indicando que se aplica la configuración predeterminada del sistema (**5 y 2 días** antes del vencimiento) y que aún no ha sido personalizada para ese programa
- **AND** precarga los chips `5` y `2` junto con el interruptor activo para facilitar su personalización inmediata.

#### Scenario: Edición de chips de días de anticipación, validaciones inmediatas y guardado exitoso
- **GIVEN** un usuario autorizado configurando un Programa de Beca en `/administracion/recordatorios`
- **WHEN** agrega días enteros entre `1` y `30`, elimina chips, utiliza el atajo para restablecer `[5, 2]`, ajusta el interruptor **Envío de recordatorios activo** y guarda
- **THEN** la interfaz mantiene los chips ordenados descendentemente, impide guardar con lista vacía, valores fuera de `1..30` o duplicados mostrando validación inmediata en español
- **AND** al enviar `PUT .../configuracion-recordatorios/evaluacion-comite` con datos válidos y recibir `200 OK`, refleja `esPorDefecto: false`, los días normalizados descendentes devueltos por el servidor, el estado activo y la fecha `fechaUltimaModificacion` formateada en `es-VE` (`America/Caracas`) con confirmación clara de guardado.

### Requirement: Manejo Explícito de Errores RFC 7807 en Configuración de Recordatorios (incluyendo `403` sin `codigo`)
El sistema SHALL manejar y presentar en español natural todos los errores HTTP/RFC 7807 de `GET` y `PUT .../configuracion-recordatorios/evaluacion-comite`, detectando explícitamente `403` por `error.status === 403` aun cuando la respuesta carezca de `codigo: "PERMISO_DENEGADO"`, y preservando los valores editados en el formulario ante cualquier error.

#### Scenario: Errores de validación, autorización, existencia, concurrencia, 2FA y disponibilidad
- **GIVEN** un usuario en `/administracion/recordatorios` consultando o guardando la configuración de un programa
- **WHEN** el servidor responde `400` (`DIAS_ANTICIPACION_INVALIDOS`, `PROGRAMA_INVALIDO` o `NOTIFICACION_COMITE_INVALIDA`), `401` (`SEGUNDO_FACTOR_REQUERIDO`), `403` (con o sin campo `codigo` en el cuerpo), `404` (`PROGRAMA_NO_ENCONTRADO`), `409` (`CONCURRENCY_CONFLICT` o `CONFLICTO_UNICIDAD`) o `503` (`DEPENDENCIA_NO_DISPONIBLE`)
- **THEN** el sistema preserva los días y estado ingresados en el formulario y renderiza una alerta clara en español mediante `<ProblemAlert ocultarMetadatosTecnicos />`
- **AND** ante `error.status === 403` sin `codigo` despliega igualmente el mensaje de falta de permisos sin exigir `codigo === "PERMISO_DENEGADO"`.

### Requirement: Lenguaje Ubicuo y Humanización de Errores en Comunicaciones y Recordatorios
La interfaz de `/notificaciones`, la campana del `Topbar` y `/administracion/recordatorios` SHALL cumplir estrictamente el lenguaje ubicuo del portal en español, extendiendo `frontend/src/lib/api/problem-details.ts` para todos los códigos y enumeraciones del módulo y prohibiendo exponer valores técnicos crudos al usuario final.

#### Scenario: Cero exposición de términos técnicos, códigos internos o roles fijos en UI
- **GIVEN** cualquier estado (carga, vacío, éxito o error) en la campana del `Topbar`, `/notificaciones` o `/administracion/recordatorios`
- **WHEN** se renderizan textos, etiquetas, badges o alertas `ProblemAlert`
- **THEN** todos los códigos (`NOTIFICACION_NO_ENCONTRADA`, `DIAS_ANTICIPACION_INVALIDOS`, `PROGRAMA_NO_ENCONTRADO`, `PROGRAMA_INVALIDO`, `NOTIFICACION_COMITE_INVALIDA`, `SEGUNDO_FACTOR_REQUERIDO`) y enumeraciones se presentan en español natural
- **AND** no aparece ningún valor crudo `UPPER_SNAKE_CASE`, código interno (`RF-31`, `HU`, `RN-`), jerga técnica (`Guid`, `UUID`, `DTO`, `payload`, `null`) ni nombre de rol fijo en textos visibles.
