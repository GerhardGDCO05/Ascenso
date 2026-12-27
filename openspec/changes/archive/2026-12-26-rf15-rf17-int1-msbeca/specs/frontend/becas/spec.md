## ADDED Requirements

### Requirement: Separación de rutas entre Portal del Estudiante y Gestión Interna de Becas

El frontend SHALL exponer `/mis-ofertas` y `/mis-becas` dentro del Portal del Postulante/Becario, mientras `/becas/*` queda reservado exclusivamente para el equipo interno. El `Topbar` SHALL mostrar **Gestión de Becas** en rutas internas y **Portal del Postulante** únicamente en rutas estudiantiles o sesiones exclusivamente externas.

#### Scenario: Navegación del postulante y becario hacia sus rutas propias

- **GIVEN** un usuario autenticado con rol `POSTULANTE` o `BECARIO` sin permisos internos
- **WHEN** selecciona **Mis Ofertas** o **Mis Becas** en el menú principal
- **THEN** el navegador navega a `/mis-ofertas` o `/mis-becas` con el subtítulo **Portal del Postulante**
- **AND** no se muestran enlaces ni paneles de gestión interna.

#### Scenario: Navegación del equipo interno dentro de /becas/*

- **GIVEN** un usuario interno autorizado que accede a `/becas/ofertas`, `/becas/otorgamiento` o `/becas/otorgadas`
- **WHEN** se renderiza el `Topbar`
- **THEN** el encabezado muestra **Gestión de Becas** y nunca **Portal del Postulante**.

### Requirement: Portal de ofertas propias en /mis-ofertas

La pantalla `/mis-ofertas` SHALL listar directamente las ofertas del usuario autenticado desde `GET /api/v1/becas/ofertas`, sin buscadores por UUID ni KPIs administrativos. Permitirá descargar la carta oficial PDF y aceptar o rechazar ofertas pendientes con confirmación explícita y validación en vivo.

#### Scenario: Visualización de oferta pendiente sin UUIDs

- **GIVEN** un postulante con una oferta en estado `PENDIENTE_RESPUESTA`
- **WHEN** abre `/mis-ofertas`
- **THEN** la vista muestra tarjetas con código legible de beca, nombre del programa, montos, duración, fecha límite y condiciones de permanencia
- **AND** no expone campos para pegar UUIDs ni identificadores técnicos crudos.

#### Scenario: Confirmación al aceptar o rechazar una oferta

- **GIVEN** un postulante visualizando una oferta pendiente en `/mis-ofertas`
- **WHEN** pulsa **Aceptar oferta** o **Rechazar oferta**
- **THEN** el sistema solicita confirmación previa en un modal antes de enviar el comando con `Idempotency-Key`
- **AND** si rechaza, valida en vivo la longitud del motivo opcional y refresca la lista tras completar la acción.

### Requirement: Portal de becas y compromiso en /mis-becas

La pantalla `/mis-becas` SHALL mostrar las becas del usuario desde `GET /api/v1/becas`, progreso de periodos, condiciones congeladas e historial reciente, sin pedir UUIDs. Cuando la beca requiera compromiso firmado, SHALL permitir subir un archivo PDF validado localmente (máx. 5 MB y firma `%PDF-`).

#### Scenario: Consulta de beca vigente y carga de compromiso

- **GIVEN** un becario autenticado con una beca `ACTIVA` que requiere compromiso firmado
- **WHEN** abre `/mis-becas` y selecciona un PDF válido para enviarlo
- **THEN** la vista valida formato, tamaño y firma `%PDF-` antes de enviar `POST /api/v1/becas/{becaId}/compromisos` con `Idempotency-Key`
- **AND** actualiza el estado del compromiso al finalizar sin recargar toda la página.

### Requirement: Bandeja de otorgamiento sin UUIDs en /becas/otorgamiento

La pantalla `/becas/otorgamiento` SHALL listar postulaciones seleccionadas/otorgadas desde `MS-POS` cruzadas con ofertas de `MS-BEC`, con buscador por nombre, cédula o código legible y filtros de Programa y Periodo por nombre. La emisión de oferta SHALL ejecutarse desde la fila seleccionada mediante modal contextual sin exigir pegar UUIDs.

#### Scenario: Emisión contextual desde la fila de postulación

- **GIVEN** un coordinador o miembro de dirección en `/becas/otorgamiento`
- **WHEN** filtra por estudiante o código legible y pulsa **Emitir oferta** en una fila sin oferta emitida
- **THEN** se abre un modal de confirmación con el resumen legible de la postulación y programa
- **AND** el identificador interno se envía por debajo al ejecutar `POST /api/v1/becas/ofertas`.

### Requirement: Bandejas internas paginadas en /becas/ofertas y /becas/otorgadas

Las pantallas `/becas/ofertas` y `/becas/otorgadas` SHALL consumir los listados paginados reales `GET /api/v1/becas/ofertas` y `GET /api/v1/becas`, usando selectores de Programa y Periodo por nombre, búsqueda por código o documento, drawer lateral de detalle, validación en vivo reutilizando `lib/validation/*` y errores humanizados sin UUIDs.

#### Scenario: Filtro por periodo y apertura de detalle lateral

- **GIVEN** un coordinador o usuario de dirección en `/becas/ofertas` o `/becas/otorgadas`
- **WHEN** selecciona un programa o periodo académico por nombre y abre el detalle de una fila
- **THEN** la tabla se actualiza desde el backend con paginación real
- **AND** el panel lateral muestra condiciones congeladas, estado de compromiso/oferta y acciones permitidas para ese estado sin pedir pegar ningún UUID.

#### Scenario: Validación en vivo y confirmación en acciones de impacto

- **GIVEN** un usuario autorizado en `/becas/ofertas` o `/becas/otorgadas`
- **WHEN** ejecuta anular oferta, revisar compromiso, suspender, reanudar o revocar una beca
- **THEN** el modal valida en vivo (`onBlur`/`onChange`) todos los campos obligatorios, fechas con `min`/`max` y caracteres permitidos
- **AND** muestra cualquier error del servidor humanizado mediante `humanizarErrorServidor` y `<ProblemAlert ocultarMetadatosTecnicos />`.
