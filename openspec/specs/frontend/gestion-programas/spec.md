# gestion-programas Specification

## Purpose

Definir el comportamiento del catálogo paginado y el flujo guiado de configuración en tres pasos de programas de becas en `/programas` del portal web Ascenso, abarcando datos base, asignación de fondos desde donantes y criterios de elegibilidad y permanencia.

## Requirements

### Requirement: Catálogo Paginado y Filtrable de Programas de Becas (FR-11)
El sistema SHALL mostrar en `/programas` un catálogo paginado consumiendo `GET /api/v1/programas` con filtros por `estado` (`BORRADOR`, `CONFIGURADO`, `ACTIVO`, `CERRADO`, `ARCHIVADO`), `modalidadCobertura` (`TOTAL`, `PARCIAL`, `MONTO_FIJO`), `periodoInicialId` y `busqueda`, y cargar el detalle completo (`GET /api/v1/programas/{id}`) al seleccionar un programa.

#### Scenario: Filtrado del catálogo y selección de programa
- **GIVEN** un usuario autenticado visualizando `/programas`
- **WHEN** cambia de pestaña de estado, busca por código/nombre o selecciona un programa de la tabla
- **THEN** la tabla se actualiza mediante `GET /api/proxy/prg/api/v1/programas` y el panel de configuración carga `GET /api/proxy/prg/api/v1/programas/{id}` destacando visualmente la fila seleccionada.

### Requirement: Configuración Guiada en 3 Pasos de Programas de Becas
El sistema SHALL implementar un flujo de 3 pasos conectado a endpoints reales de `ms-prg`: (1) creación del programa y política de cobertura (`POST /api/v1/programas`), (2) asignación y reajuste de fondos desde donantes activos (`POST .../asignaciones-presupuesto` y `POST .../reajustar`), y (3) criterios de elegibilidad y condiciones de permanencia (`PUT .../configuracion-elegibilidad`) reflejando la transición de estado devuelta por el backend.

#### Scenario: Paso 1 — Creación de nuevo programa con política de cobertura
- **GIVEN** el usuario en modo creación en el Paso 1
- **WHEN** selecciona modalidad (`TOTAL`, `PARCIAL` o `MONTO_FIJO`), completa los campos obligatorios y guarda
- **THEN** el sistema envía `POST /api/proxy/prg/api/v1/programas`, carga el programa creado (en estado `BORRADOR`), refresca el catálogo y habilita los Pasos 2 y 3
- **AND** si `ms-prg` responde `400` o `409`, muestra el detalle de `ProblemDetails` sin perder los datos ingresados.

#### Scenario: Paso 2 — Asignación y reajuste de fondos de donantes
- **GIVEN** un programa seleccionado y la lista de donantes `ACTIVO` cargada desde `GET /api/v1/donantes`
- **WHEN** el usuario asigna un monto a un donante o reajusta una asignación existente
- **THEN** el sistema invoca `POST .../asignaciones-presupuesto` o `POST .../asignaciones-presupuesto/{asignacionId}/reajustar` y refresca las asignaciones, el `presupuestoTotalAsignado` y el saldo disponible de los donantes.

#### Scenario: Paso 3 — Configuración de elegibilidad y permanencia con transición a CONFIGURADO
- **GIVEN** un programa existente con universidades y carreras cargadas desde `ms-prg`
- **WHEN** el usuario completa los criterios de elegibilidad, las condiciones de permanencia y guarda la configuración
- **THEN** el sistema invoca `PUT /api/proxy/prg/api/v1/programas/{id}/configuracion-elegibilidad`, actualiza el estado devuelto por el backend (ej. `CONFIGURADO`) y muestra errores `400`/`422` mediante `ProblemAlert` si alguna regla no se cumple.
