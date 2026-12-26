# frontend/indicadores-direccion Specification

## Purpose

Proveer a la Dirección de la Fundación un panel ejecutivo en tiempo real (`/indicadores`) conectado a `MS-AUD` para monitorear postulantes activos del ciclo, tasa de aprobación, ejecución y disponibilidad presupuestaria separada por moneda y becarios en riesgo de incumplimiento, cumpliendo control de acceso PBAC con segundo factor (`RN-PLT-01`), privacidad sin datos personales (`RN-AUD-02`) y lenguaje ubicuo en español.

## Requirements

### Requirement: Contratos 1:1 y consumo autenticado de indicadores en `MS-AUD` vía proxy BFF
El sistema SHALL consumir `GET /api/v1/indicadores/direccion` exclusivamente mediante el cliente HTTP del proxy BFF (`"aud"`) enviando los filtros opcionales `periodoAcademicoId`, `programaBecaId` y `moneda`, con contratos tipados 1:1 respecto al resumen global, desglose por programa y periodo, presupuestos por moneda, filtros aplicados y notificación en tiempo real.

#### Scenario: Consulta global y filtrada con respuesta exitosa
- **GIVEN** un usuario autorizado con verificación en dos pasos activa en `/indicadores`
- **WHEN** el portal solicita los indicadores globales o filtrados por periodo académico, programa de becas o moneda ISO 4217
- **THEN** envía la petición a través del proxy BFF (`/api/proxy/aud/api/v1/indicadores/direccion`) adjuntando únicamente los filtros activos
- **AND** procesa la respuesta `200 OK` preservando `resumenGlobal`, `indicadores` (con `presupuestosPorMoneda` separados) y `filtrosAplicados` sin ejecutar `fetch` directos hacia puertos de microservicios.

#### Scenario: Normalización de filtro de moneda y respuesta `400 CONSULTA_INVALIDA`
- **GIVEN** una consulta hacia `GET /api/v1/indicadores/direccion` con código de moneda inválido
- **WHEN** el microservicio responde `400 Bad Request` en formato RFC 7807 con código `CONSULTA_INVALIDA`
- **THEN** el cliente HTTP parsea el error uniformemente como `ApiProblemError`
- **AND** la interfaz presenta un aviso humanizado en español sin exponer el código técnico crudo ni romper el estado del panel.

### Requirement: Sincronización en tiempo real con secuencia REST-primero, debounce y degradación a respaldo
El sistema SHALL abrir la suscripción en tiempo real únicamente después de confirmar `200 OK` en la consulta REST inicial, autenticándose mediante `GET /api/realtime/token`, aplicando *debounce* ante eventos `IndicadoresDireccionActualizados` antes de reconsultar REST con los filtros vigentes y degradando a respaldo periódico si el canal no está configurado o pierde conexión.

#### Scenario: Secuencia segura REST-primero y prevención de bucles ante `401` o `403`
- **GIVEN** un usuario autenticado que abre `/indicadores`
- **WHEN** la consulta REST inicial responde `401 SEGUNDO_FACTOR_REQUERIDO` o `403`
- **THEN** el portal muestra el estado de seguridad correspondiente y NO inicia conexión ni reintentos hacia el canal en tiempo real
- **AND** solo establece la conexión en tiempo real cuando la consulta REST inicial responde `200 OK`.

#### Scenario: Recepción de eventos en ráfaga con *debounce* y protección contra respuestas tardías
- **GIVEN** una sesión con el panel cargado y el canal en tiempo real conectado en estado **En vivo**
- **WHEN** llegan una o varias notificaciones `IndicadoresDireccionActualizados` en un lapso breve o el usuario cambia filtros durante una recarga en curso
- **THEN** el cliente agrupa las señales mediante *debounce* (`~450 ms`) antes de reconsultar REST con los filtros vigentes
- **AND** cancela o descarta respuestas tardías de solicitudes previas para evitar sobrescribir datos más recientes.

#### Scenario: Degradación automática a respaldo REST sin errores intrusivos
- **GIVEN** que la URL pública del canal en tiempo real (`NEXT_PUBLIC_MS_AUD_HUB_URL`) no está configurada o la conexión en tiempo real se cierra inesperadamente
- **WHEN** el panel continúa abierto en el navegador
- **THEN** la píldora de estado pasa limpiamente a **Actualización periódica** sin mostrar alertas de error disruptivas
- **AND** refresca silenciosamente vía REST cada ~30 segundos y al recuperar foco o visibilidad respetando un enfriamiento mínimo.

### Requirement: Control de acceso cliente PBAC, espera de sesión y manejo estricto de `401 2FA`, `403`, errores y vacío
La vista `/indicadores` SHALL esperar a que la sesión finalice su carga antes de emitir solicitudes, exigir el permiso `reportes:leer_institucional` en cliente y presentar estados dedicados para verificación en dos pasos requerida (`401 SEGUNDO_FACTOR_REQUERIDO`), acceso restringido (`403`), error inicial, error al refrescar y ausencia de datos sin mostrar KPIs falsos en cero.

#### Scenario: Espera de carga de sesión y bloqueo sin peticiones cuando falta el permiso
- **GIVEN** un usuario cuya sesión aún está resolviéndose o que carece del permiso `reportes:leer_institucional`
- **WHEN** se monta la vista de `/indicadores`
- **THEN** durante la carga de sesión muestra únicamente esqueletos sin disparar solicitudes HTTP ni de tiempo real
- **AND** al confirmarse la ausencia de `reportes:leer_institucional` muestra un aviso claro de acceso restringido sin invocar `ms-aud` ni abrir el canal en tiempo real.

#### Scenario: Respuesta `401 SEGUNDO_FACTOR_REQUERIDO` en la consulta del panel
- **GIVEN** un usuario con permiso `reportes:leer_institucional` cuya sesión no completó la verificación en dos pasos
- **WHEN** `GET /api/v1/indicadores/direccion` responde `401` con código `SEGUNDO_FACTOR_REQUERIDO`
- **THEN** el panel muestra un aviso dedicado de verificación en dos pasos en español
- **AND** no renderiza tarjetas KPI falsas en cero ni intenta conectarse al canal en tiempo real.

#### Scenario: Respuesta `403` detectada por estado HTTP
- **GIVEN** una consulta al panel rechazada por el servidor con estado `403 Forbidden` (con o sin campo `codigo` en el cuerpo)
- **WHEN** el cliente recibe el error
- **THEN** detecta el rechazo mediante `error.status === 403` y muestra el estado dedicado de acceso restringido sin abrir el canal en tiempo real.

#### Scenario: Error inicial frente a error de refresco preservando datos previos
- **GIVEN** un fallo `500`, `502`, `503` o de red al consultar indicadores
- **WHEN** ocurre en la carga inicial sin datos previos
- **THEN** muestra `<ProblemAlert ocultarMetadatosTecnicos />` acompañado de un botón **Reintentar**, sin renderizar KPIs falsos en cero ni estado vacío
- **WHEN** ocurre durante una actualización con indicadores ya visibles en pantalla
- **THEN** muestra `<ProblemAlert ocultarMetadatosTecnicos />` en la parte superior preservando intactos los datos ya cargados.

#### Scenario: Respuesta `200 OK` sin indicadores proyectados
- **GIVEN** una consulta exitosa con `indicadores.length === 0`
- **WHEN** se renderiza el contenido del panel
- **THEN** muestra un estado vacío claro en español explicando que no hay indicadores disponibles para los criterios actuales
- **AND** ofrece el botón **Limpiar filtros** cuando existen filtros activos.

### Requirement: Barra de filtros sincronizada con URL y degradación resiliente de catálogos
La ruta `/indicadores` SHALL leer filtros iniciales (`periodoAcademicoId`, `programaBecaId`, `moneda`) desde `await searchParams` en el Server Component sin `useSearchParams()`, sincronizar cambios con la URL mediante `window.history.replaceState`, cargar catálogos de periodos y programas de forma desacoplada y degradar limpiamente si algún catálogo falla sin exponer UUIDs crudos.

#### Scenario: Restauración desde URL y limpieza condicional de filtros
- **GIVEN** un usuario autorizado que abre `/indicadores?periodoAcademicoId=...&programaBecaId=...&moneda=USD` o modifica cualquier selector de la barra de filtros
- **WHEN** cambia periodo académico, programa de becas o moneda
- **THEN** la URL se sincroniza mediante `window.history.replaceState` reflejando los filtros vigentes y se reconsulta `GET /api/v1/indicadores/direccion`
- **AND** el botón **Limpiar filtros** aparece únicamente cuando existe al menos un filtro activo y restablece todos los filtros al pulsarlo.

#### Scenario: Carga paralela de catálogos con esqueletos y degradación no bloqueante
- **GIVEN** la apertura de `/indicadores` solicitando periodos académicos (`ms-plt`) y programas (`ms-prg` con `tamanoPagina: 100`) en paralelo
- **WHEN** los catálogos están cargando
- **THEN** la barra de filtros muestra esqueletos `<Skeleton />` sin mostrar campos de texto manuales ni identificadores técnicos crudos
- **WHEN** uno o ambos catálogos fallan o devuelven `403` o no contienen el identificador de un registro proyectado
- **THEN** los indicadores KPI y gráficos se renderizan normalmente sin bloquear la pantalla y muestran etiquetas legibles sin exponer UUIDs técnicos crudos como etiqueta principal.

### Requirement: Encabezado ejecutivo y fila de cuatro tarjetas KPI sin mezcla de monedas
El panel SHALL presentar un encabezado ejecutivo con estado de sincronización discreto, marca de última actualización en `es-VE` (`America/Caracas`), botón **Actualizar** no destructivo y cuatro tarjetas `KpiCard` para postulantes activos del ciclo, tasa de aprobación, presupuesto disponible separado por moneda y becarios en riesgo de incumplimiento resaltados cuando superan cero.

#### Scenario: Encabezado ejecutivo y recarga no destructiva
- **GIVEN** el panel cargado con indicadores visibles
- **WHEN** el usuario observa el encabezado o pulsa el botón **Actualizar**
- **THEN** visualiza el título **Panel de Indicadores**, la píldora discreta de sincronización (**En vivo**, **Reconectando...** o **Actualización periódica**) y la marca de última actualización formateada en `es-VE` (`America/Caracas`)
- **AND** al pulsar **Actualizar** muestra retroalimentación sutil de recarga sin ocultar las tarjetas ni gráficos ya visibles.

#### Scenario: Cuatro tarjetas KPI con separación de monedas y resaltado de riesgo
- **GIVEN** una respuesta `200 OK` con conteos operativos, presupuestos en múltiples monedas (por ejemplo `USD` y `VES`) y becarios en riesgo
- **WHEN** se renderiza la fila de cuatro `KpiCard`
- **THEN** muestra: (1) **Postulantes activos del ciclo** con subtítulo del total de postulaciones recibidas, (2) **Tasa de aprobación** en formato `XX,XX %` con subtítulo de becas activadas sobre recibidas, (3) **Presupuesto disponible** desglosado por moneda sin sumar monedas distintas, y (4) **Becarios en riesgo de incumplimiento** con resaltado visual de alerta cuando el conteo es mayor a cero.

### Requirement: Visualizaciones responsivas en SVG y Tailwind CSS v4 sin librerías de gráficos externas
El panel SHALL presentar la ejecución presupuestaria por moneda (`Ejecutado`, `Comprometido` si supera cero, `Disponible` y `% ejecutado`) y el desglose comparativo de tasa de aprobación por programa y periodo acompañado de tabla responsiva utilizando únicamente SVG y Tailwind CSS v4 sin incorporar dependencias externas de gráficos.

#### Scenario: Visualización de ejecución presupuestaria por moneda
- **GIVEN** totales financieros por una o más monedas en el resumen global
- **WHEN** se renderiza el bloque de ejecución presupuestaria
- **THEN** presenta por cada moneda un gráfico SVG responsivo que diferencia `Ejecutado`, `Comprometido` (únicamente cuando supera `0`) y `Disponible`, junto con el porcentaje ejecutado y montos exactos formateados con dos decimales
- **AND** nunca combina cifras de monedas distintas en un mismo total o barra.

#### Scenario: Desglose comparativo por programa y periodo con tabla responsiva
- **GIVEN** uno o más registros en `indicadores`
- **WHEN** se renderiza la sección de desglose por programa y periodo
- **THEN** muestra un gráfico comparativo en SVG de tasa de aprobación por programa y periodo junto con una tabla responsiva (`overflow-x-auto`) ordenada y legible en español con nombres resueltos de programa y periodo, métricas operativas y montos separados por moneda.

### Requirement: Lenguaje ubicuo en español y privacidad sin datos personales (`RN-AUD-02`)
Toda la interfaz de `/indicadores` SHALL redactarse íntegramente en español natural según el lenguaje ubicuo institucional, sin exponer datos personales (`RN-AUD-02`), valores `UPPER_SNAKE_CASE`, códigos internos de requerimientos o reglas, jerga técnica de infraestructura ni nombres de roles fijos en textos visibles.

#### Scenario: Verificación de lenguaje ubicuo y privacidad en todos los estados de pantalla
- **GIVEN** cualquier estado de `/indicadores` (carga, datos visibles, alertas de error, acceso restringido, 2FA o vacío)
- **WHEN** se inspeccionan los textos, etiquetas, encabezados de tabla, leyendas SVG y alertas
- **THEN** no aparecen nombres de personas, documentos de identidad ni ingresos familiares
- **AND** no se muestra ningún `UPPER_SNAKE_CASE`, código interno (`RF-40`, `HU`, `RN-`), término técnico (`Guid`, `UUID`, `DTO`, `payload`, `SignalR`, `Hub`, `null`) ni nombre de rol fijo al usuario final.
