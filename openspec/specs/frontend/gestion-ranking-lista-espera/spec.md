# gestion-ranking-lista-espera Specification

## Purpose

Definir el comportamiento funcional, de seguridad PBAC, contratos 1:1 y experiencia de usuario de la pantalla unificada **Ranking y Selección** en `/ranking` del portal web Ascenso (`RF-09`: Consolidación y Ranking; `RF-10`: Resolución de Empates, Casos Límite y Lista de Espera), conectada a los 12 endpoints públicos de `ms-postulaciones` vía el proxy BFF `"postulaciones"` preservando evaluación ciega sin PII (`RN-PLT-02`) y lenguaje ubicuo 100 % en español.

## Requirements

### Requirement: Ruta Protegida `/ranking`, Navegación Unificada y Sincronización de Estado en URL
El sistema SHALL proteger `/ranking` para equipo interno en `middleware.ts`, añadir la 5.ª pestaña **Ranking y Selección** en `EvaluacionSubnav` (`evaluaciones:leer_resultados` o `evaluaciones:consolidar`), usar Server Component con `await searchParams` sin `useSearchParams` sin `<Suspense>`, y sincronizar `?programaId&convocatoriaId&tab` al recargar.

#### Scenario: Usuario interno autorizado conserva programa, convocatoria y pestaña activa al recargar `/ranking`
- **GIVEN** un usuario interno autenticado con permiso `evaluaciones:leer_resultados` o `evaluaciones:consolidar` navegando en `/ranking`
- **WHEN** selecciona un Programa de Beca, una Convocatoria y cambia a la sub-pestaña **Ranking, Corte y Empates** (`tab=ranking`) o **Lista de Espera** (`tab=lista-espera`), y posteriormente recarga la página
- **THEN** la URL refleja `?programaId=<id>&convocatoriaId=<id>&tab=<tab>`
- **AND** tras la recarga, el Server Component lee `await searchParams` y restaura exactamente el programa, la convocatoria y la pestaña activa sin error de hidratación ni pérdida de contexto.

#### Scenario: Parámetro `tab` ausente o inválido en la URL
- **GIVEN** un usuario autorizado que abre `/ranking` sin parámetro `tab` o con un valor no reconocido
- **WHEN** se inicializa la vista
- **THEN** el sistema selecciona automáticamente la pestaña inicial **Consolidación y Discrepancias** (`consolidacion`) sin errores.

#### Scenario: Usuario no autenticado o perfil exclusivo de Postulante intenta acceder a `/ranking`
- **GIVEN** un visitante sin sesión válida o un usuario autenticado con rol exclusivo de Postulante
- **WHEN** solicita `/ranking` o cualquier subruta `/ranking/...`
- **THEN** el middleware redirige al visitante no autenticado hacia `/login` preservando la ruta y sus parámetros de consulta como retorno, o redirige al Postulante hacia `/convocatorias-abiertas`.

#### Scenario: Integración de la 5.ª pestaña Ranking y Selección en EvaluacionSubnav
- **GIVEN** un usuario autenticado dentro del módulo **Evaluación y Comité**
- **WHEN** sus permisos incluyen `evaluaciones:leer_resultados` o `evaluaciones:consolidar`
- **THEN** `EvaluacionSubnav` muestra la 5.ª pestaña **Ranking y Selección** apuntando a `/ranking` y la resalta como activa al encontrarse en dicha ruta
- **AND** la oculta para usuarios que carecen de ambos permisos.

### Requirement: Autorización PBAC Estricta y Modo Solo Lectura sin Columna Vacía de Acciones
El sistema SHALL controlar el acceso a `/ranking` exclusivamente mediante `PermissionGate` (`evaluaciones:leer_resultados` o `evaluaciones:consolidar`), proteger todas las operaciones de mutación con `PermissionGate` para `evaluaciones:consolidar`, y operar en modo de solo lectura —sin botones de mutación y sin renderizar columnas vacías de **Acciones** en ninguna tabla— cuando el usuario solo posea `evaluaciones:leer_resultados`.

#### Scenario: Perfil con solo `evaluaciones:leer_resultados` opera en modo solo lectura limpio
- **GIVEN** un usuario autenticado (por ejemplo con perfil de auditoría interna) cuyos permisos incluyen `evaluaciones:leer_resultados` y no incluyen `evaluaciones:consolidar`
- **WHEN** navega por las tres pestañas de `/ranking` (**Consolidación y Discrepancias**, **Ranking, Corte y Empates** y **Lista de Espera**)
- **THEN** puede consultar resultados consolidados, abrir el detalle de evaluaciones individuales, consultar el ranking provisional o definitivo y consultar la lista de espera y su siguiente candidato
- **AND** el sistema oculta todos los botones de mutación (**Consolidar / Recalcular postulación**, **Revisar discrepancia**, **Resolver caso límite**, **Confirmar ranking**, **Registrar vacante liberada**, **Promover siguiente en orden** y **Promover**) y omite completamente la columna **Acciones** en toda tabla donde no existan acciones de lectura disponibles (como la tabla de Lista de Espera y la tabla de Ranking).

#### Scenario: Perfil con `evaluaciones:leer_resultados` y `evaluaciones:consolidar` opera con gestión completa
- **GIVEN** un usuario autenticado cuyos permisos incluyen tanto `evaluaciones:leer_resultados` como `evaluaciones:consolidar`
- **WHEN** accede a `/ranking` y selecciona una convocatoria
- **THEN** el sistema habilita las consultas y todas las acciones de mutación según el estado real devuelto por `ms-postulaciones`.

#### Scenario: Usuario autenticado sin permisos de lectura de resultados ni consolidación
- **GIVEN** un usuario interno autenticado cuyo arreglo de permisos no incluye `evaluaciones:leer_resultados` ni `evaluaciones:consolidar`
- **WHEN** intenta abrir `/ranking`
- **THEN** el sistema muestra un aviso informativo claro en español natural sin jerga técnica ni nombres de roles fijos
- **AND** no dispara ninguna petición a los endpoints de resultados consolidados, rankings ni lista de espera en `ms-postulaciones`.

### Requirement: Selector Compartido y Legibilidad Sin PII (`RN-PLT-02`)
El sistema SHALL compartir en `/ranking` un encabezado con `EvaluacionSubnav`, `SelectorPrograma` y `SelectorConvocatoria`, hidratar *best-effort* el diccionario `postulacionId → codigoPostulacion` vía `listarPostulacionesEquipo({ convocatoriaId, tamanioPagina: 100 })` descartando toda PII del postulante, resolver nombres de actores internos mediante `useDirectorioUsuarios` y recurrir a `truncarGuid` únicamente como último respaldo.

#### Scenario: Hidratación ciega de códigos de postulación y actores internos sin exponer PII
- **GIVEN** una convocatoria seleccionada en `/ranking` con postulaciones consolidadas, en ranking o en lista de espera
- **WHEN** el sistema hidrata los nombres auxiliares de postulaciones y actores internos
- **THEN** conserva únicamente `id` y `codigoPostulacion` descartando nombre, documento, correo e información socioeconómica del postulante, resuelve los nombres de revisores, autorizadores, confirmadores, decisores y promotores internos vía `useDirectorioUsuarios`, y muestra el código de postulación en las tres pestañas, drawers y modales.

#### Scenario: Degradación limpia cuando el listado de postulaciones o el directorio de usuarios no están autorizados
- **GIVEN** un usuario autorizado en `/ranking` cuyo token recibe `403` o error de red en `listarPostulacionesEquipo` o `useDirectorioUsuarios`
- **WHEN** visualiza cualquiera de las tres pestañas
- **THEN** la vista continúa operando normalmente sin alertas bloqueantes y utiliza `truncarGuid` únicamente como respaldo acotado para los identificadores que no pudieron resolverse.

### Requirement: Pestaña 1 — Consolidación de Puntuaciones, Detalle Individual y Revisión de Discrepancias (`RF-09` / HU 9.1)
El sistema SHALL consumir los 4 endpoints de `/api/v1/resultados-consolidados/...` vía `"postulaciones"` ofreciendo tabla paginada filtrable por `alertaDiscrepancia` y `discrepanciaRevisada`, consolidación con `SelectorPostulacion` (`EN_EVALUACION`), drawer de detalle (`NotaEvaluacionIndividualDto[]`) sin PII y revisión de discrepancia (`10..1000` caracteres).

#### Scenario: Listado paginado y filtrado de resultados consolidados de una convocatoria
- **GIVEN** una convocatoria seleccionada en la pestaña **Consolidación y Discrepancias**
- **WHEN** el usuario carga la pestaña, aplica los filtros `alertaDiscrepancia` o `discrepanciaRevisada`, o navega entre páginas
- **THEN** el sistema invoca `GET /api/proxy/postulaciones/api/v1/resultados-consolidados/convocatorias/{convocatoriaId}` reiniciando la página a `1` al cambiar filtros
- **AND** muestra cada resultado con código de postulación sin PII, puntaje consolidado a 2 decimales, evaluaciones válidas, diferencia y umbral, indicador de excepción de evaluador único, estado de discrepancia y estado de confirmación de ranking en español natural.

#### Scenario: Consolidación o recálculo de una postulación en evaluación y manejo de errores 409/422
- **GIVEN** un usuario con permiso `evaluaciones:consolidar` que selecciona una postulación de la convocatoria activa mediante `SelectorPostulacion` (filtrado a estado `EN_EVALUACION`)
- **WHEN** ejecuta **Consolidar / Recalcular postulación** hacia `POST /api/proxy/postulaciones/api/v1/resultados-consolidados/postulaciones/{postulacionId}`
- **THEN** ante `201 Created` o `200 OK` informa la consolidación o actualización exitosa y refresca el listado de resultados consolidados
- **AND** ante `409` (`EVALUACIONES_PENDIENTES`, `RANKING_YA_CONFIRMADO`) o `422` (`EVALUACIONES_INSUFICIENTES`) mantiene el diálogo/panel abierto y muestra el error RFC 7807 traducido al español natural.

#### Scenario: Consulta de detalle con evaluaciones definitivas individuales sin PII
- **GIVEN** una fila de resultado consolidado en la tabla de la Pestaña 1
- **WHEN** el usuario selecciona **Ver detalle**
- **THEN** el sistema abre un `Drawer` e invoca `GET /api/proxy/postulaciones/api/v1/resultados-consolidados/postulaciones/{postulacionId}`
- **AND** exhibe los datos de consolidación, la justificación de excepción de evaluador único cuando exista, el comentario de revisión de discrepancia cuando corresponda y la lista de evaluaciones definitivas individuales (`NotaEvaluacionIndividualDto[]`) con evaluador interno resuelto, puntaje a 2 decimales, fecha de envío y comentarios generales sin PII del postulante.

#### Scenario: Revisión de discrepancia con comentario obligatorio y preservación de formulario ante error
- **GIVEN** un usuario con permiso `evaluaciones:consolidar` sobre un resultado con alerta de discrepancia sin revisar y ranking provisional
- **WHEN** abre el modal **Revisar discrepancia**, ingresa un comentario válido de entre `10` y `1000` caracteres tras recortar espacios y confirma el envío a `POST /api/proxy/postulaciones/api/v1/resultados-consolidados/postulaciones/{postulacionId}/discrepancia/revisar`
- **THEN** ante `200 OK` cierra el modal, informa la revisión registrada y actualiza la tabla reflejando la discrepancia revisada
- **AND** ante validación cliente fallida o respuesta `400`, `409` (`DISCREPANCIA_YA_REVISADA`, `RANKING_YA_CONFIRMADO`) o `422` (`DISCREPANCIA_NO_DETECTADA`, `COMENTARIO_REVISION_REQUERIDO`), mantiene el modal abierto conservando el comentario escrito y mostrando `<ProblemAlert />`.

### Requirement: Pestaña 2 — Ranking, Línea de Corte, Resolución de Casos Límite y Confirmación (`RF-09` HU 9.2 y `RF-10` HU 10.1)
El sistema SHALL consumir los 3 endpoints de `/api/v1/rankings/convocatorias/{convocatoriaId}...` vía `"postulaciones"` con KPIs diferenciados para `PROVISIONAL` (`disponibilidad !== null`) y `CONFIRMADO` (`disponibilidad === null`), tabla paginada filtrable por `clasificacion`, resolución de casos límite/empates y confirmación definitiva del ranking.

#### Scenario: Visualización de Ranking Provisional con disponibilidad de cupos y presupuesto
- **GIVEN** una convocatoria cuyo ranking consultado mediante `GET /api/proxy/postulaciones/api/v1/rankings/convocatorias/{convocatoriaId}` devuelve `estadoRanking === "PROVISIONAL"` y `disponibilidad !== null`
- **WHEN** se renderiza la Pestaña 2
- **THEN** las `KpiCard` muestran cupos disponibles efectivos (junto con cupos asignados/del programa), presupuesto disponible efectivo en USD diferenciando bruto vs. comprometido por renovaciones, total dentro de cupo con monto acumulado y total en lista de espera
- **AND** la tabla paginada permite filtrar por clasificación (**Dentro de cupo** o **Lista de espera**) mostrando badges de línea de corte, empate, discrepancia, excepción de evaluador único y caso límite.

#### Scenario: Visualización de Ranking Confirmado inmutable con `disponibilidad: null`
- **GIVEN** una convocatoria cuyo ranking consultado devuelve `estadoRanking === "CONFIRMADO"` y `disponibilidad === null`
- **WHEN** se renderiza la Pestaña 2
- **THEN** la interfaz muestra sin errores la fotografía inmutable del ranking utilizando `totalDentroDeCupo`, `totalListaDeEspera`, `montoTotalDentroDeCupo` en USD, `fechaConfirmacionRanking` formateada en español (`es-VE` / `America/Caracas`) y el actor confirmador resuelto, sin asumir ni acceder a `disponibilidad`
- **AND** oculta los controles de resolución de caso límite y confirmación de ranking.

#### Scenario: Resolución de empate o caso límite con justificación obligatoria y manejo de errores críticos
- **GIVEN** un ranking provisional con `tieneCasoLimiteActivo === true`, `tieneCasoLimiteResuelto === false` y un usuario con permiso `evaluaciones:consolidar`
- **WHEN** abre el panel/modal **Resolver caso límite**, visualiza el tipo de caso límite (`EMPATE_POR_CUPO`, `EMPATE_POR_PRESUPUESTO` o `CASO_LIMITE_PRESUPUESTARIO` en etiqueta española), cupos y presupuesto disponibles del caso límite, selecciona mediante checkboxes una o más postulaciones de `postulacionesEnCasoLimiteActivo`, ingresa una justificación de `10..1000` caracteres tras recortar espacios y envía `POST /api/proxy/postulaciones/api/v1/rankings/convocatorias/{convocatoriaId}/casos-limite/resolver`
- **THEN** ante `200 OK` actualiza el ranking reflejando el caso límite resuelto con su justificación y decisor
- **AND** ante `403` (`CONFLICTO_INTERES_DECISOR`), `409` (`CASO_LIMITE_YA_RESUELTO`, `PERIODO_REVISION_ABIERTO`, `EVALUACIONES_PENDIENTES`, `RANKING_YA_CONFIRMADO`), `422` (`SELECCION_CASO_LIMITE_EXCEDE_DISPONIBILIDAD`, `SELECCION_CASO_LIMITE_INVALIDA`, `JUSTIFICACION_CASO_LIMITE_REQUERIDA`) o `503` (`DEPENDENCIA_NO_DISPONIBLE`), mantiene el modal abierto preservando las selecciones y la justificación escrita con `<ProblemAlert />` en español natural.

#### Scenario: Confirmación definitiva de ranking con advertencia de discrepancias en corte y manejo de 409/422/503
- **GIVEN** un ranking provisional y un usuario con permiso `evaluaciones:consolidar` que abre el modal **Confirmar ranking**
- **WHEN** `tieneAdvertenciaDiscrepanciasEnCorte === true`
- **THEN** el modal informa la cantidad exacta de discrepancias sin revisar en o adyacentes a la línea de corte (`cantidadDiscrepanciasSinRevisarEnCorte`) y exige marcar el checkbox explícito de aceptación para enviar `{ confirmarConAdvertenciaDiscrepancias: true }` a `POST /api/proxy/postulaciones/api/v1/rankings/convocatorias/{convocatoriaId}/confirmar`
- **AND** ante `200 OK` actualiza la vista al estado **Confirmado**; ante `409` (`PERIODO_REVISION_ABIERTO`, `EVALUACIONES_PENDIENTES`, `RANKING_YA_CONFIRMADO`), `422` (`EMPATES_SIN_RESOLVER`, `DISCREPANCIAS_SIN_REVISAR_EN_CORTE`, `DECISION_CASO_LIMITE_EXCEDE_DISPONIBILIDAD`) o `503` (`DEPENDENCIA_NO_DISPONIBLE`), mantiene el modal abierto mostrando la alerta RFC 7807 correspondiente.

### Requirement: Pestaña 3 — Lista de Espera FIFO, Vacante Liberada y Promoción (`RF-10` / HU 10.2)
El sistema SHALL consumir los 5 endpoints de `/api/v1/lista-espera/convocatorias/{convocatoriaId}...` vía `"postulaciones"` mostrando 4 `KpiCard`, la tarjeta del siguiente candidato (`404 LISTA_ESPERA_SIN_CANDIDATOS` como `EmptyState` neutro), tabla FIFO paginada filtrable por `estado`, registro de vacante liberada y promoción con disponibilidad verificada.

#### Scenario: Carga de indicadores globales, tabla FIFO y siguiente candidato con 404 neutro
- **GIVEN** una convocatoria seleccionada en la pestaña **Lista de Espera**
- **WHEN** el sistema consulta en paralelo `GET /api/proxy/postulaciones/api/v1/lista-espera/convocatorias/{convocatoriaId}` y `GET /api/proxy/postulaciones/api/v1/lista-espera/convocatorias/{convocatoriaId}/siguiente`
- **THEN** renderiza las 4 `KpiCard` (`totalEnListaEspera`, `totalEnEspera`, `totalElegiblesPorVacante`, `totalPromovidas`) y la tabla FIFO paginada filtrable por estado en español natural (**En espera**, **Elegible por vacante**, **Promovida**)
- **AND** si `GET .../siguiente` responde `404` con código `LISTA_ESPERA_SIN_CANDIDATOS`, la tarjeta del siguiente candidato muestra un `<EmptyState />` neutro indicando que no hay candidatos pendientes, sin presentar una alerta de error.

#### Scenario: Registro de vacante liberada con motivo operativo opcional
- **GIVEN** un usuario con permiso `evaluaciones:consolidar` en la pestaña **Lista de Espera**
- **WHEN** abre el modal **Registrar vacante liberada**, revisa el texto de ayuda que aclara que el motivo es operativo de registro y no se muestra en la tabla, ingresa opcionalmente `motivoVacante` de hasta `500` caracteres y confirma el envío a `POST /api/proxy/postulaciones/api/v1/lista-espera/convocatorias/{convocatoriaId}/vacantes-liberadas`
- **THEN** ante `200 OK` cierra el modal, informa la actualización de la siguiente entrada a estado **Elegible por vacante** y refresca los KPIs, la tarjeta de siguiente candidato y la tabla
- **AND** ante `400`, `404` (`LISTA_ESPERA_SIN_CANDIDATOS`) o `409` (`ENTRADA_LISTA_ESPERA_YA_ELEGIBLE`), mantiene el modal abierto preservando el texto ingresado y mostrando `<ProblemAlert />`.

#### Scenario: Promoción del siguiente candidato o por entrada específica con disponibilidad verificada y control FIFO
- **GIVEN** un usuario con permiso `evaluaciones:consolidar` que invoca **Promover siguiente en orden** (`POST .../promover-siguiente`) o **Promover** sobre una entrada específica (`POST .../entradas/{entradaListaEsperaId}/promover`) con `motivoPromocion` opcional de hasta `500` caracteres
- **WHEN** el backend responde `200 OK` con `PromocionListaEsperaDto`
- **THEN** la interfaz cierra el modal, muestra un resumen destacado confirmando `habilitadaParaAdjudicacion` (*"Habilitada para adjudicación"*) junto con los cupos y presupuesto efectivos verificados en `disponibilidadVerificada`, y refresca los contadores, la tarjeta de siguiente candidato y la tabla FIFO
- **AND** si el backend responde `409` (`ORDEN_LISTA_ESPERA_VIOLADO`, `SIN_CUPO_DISPONIBLE_PROMOCION`, `ENTRADA_LISTA_ESPERA_YA_PROMOVIDA`), `422` (`PRESUPUESTO_INSUFICIENTE_PROMOCION`, `MOTIVO_PROMOCION_INVALIDO`) o `503` (`DEPENDENCIA_NO_DISPONIBLE`), mantiene el modal abierto preservando el motivo ingresado y mostrando el mensaje traducido al español natural.

### Requirement: Etiquetas de Dominio, Formateo Consistente y Lenguaje Ubicuo Estricto
El sistema SHALL extender `etiquetas-dominio.ts` con etiquetas en español natural y variantes de `Badge` para `EstadoRanking`, `ClasificacionRanking`, `TipoCasoLimite` y `EstadoListaEspera`, formatear montos en USD (`numeric(18,2)`), puntajes a 2 decimales y fechas en español (`es-VE` / `America/Caracas`), y omitir completamente valores crudos `UPPER_SNAKE_CASE`, códigos internos y jerga técnica en toda la interfaz visible de `/ranking`.

#### Scenario: Renderizado de los 4 enums reales sin valores crudos ni jerga técnica
- **GIVEN** cualquier vista, filtro `<option>`, badge, tarjeta, drawer, modal o mensaje de error en `/ranking`
- **WHEN** se muestran valores de `EstadoRanking`, `ClasificacionRanking`, `TipoCasoLimite`, `EstadoListaEspera`, montos, puntajes o fechas
- **THEN** todos los enums se presentan en español natural (por ejemplo **Provisional**, **Confirmado**, **Dentro de cupo**, **Lista de espera**, **Empate por cupo**, **Empate por presupuesto**, **Caso límite presupuestario**, **En espera**, **Elegible por vacante**, **Promovida**), los montos se muestran en USD con 2 decimales, los puntajes con 2 decimales y las fechas en formato `es-VE` (`America/Caracas`)
- **AND** ningún texto visible contiene valores crudos `UPPER_SNAKE_CASE`, códigos internos (`RF-09`, `RF-10`, `HU`, `RN-`), `Guid`, `UUID`, `DTO`, `payload` ni `null`.
