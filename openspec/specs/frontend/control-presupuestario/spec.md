# control-presupuestario Specification

## Purpose

Definir el comportamiento del control presupuestario en tiempo real, visualización de disponibilidad de cupos, bitácora inmutable de movimientos y modal de cierre contable de período en `/presupuesto` del portal web Ascenso.

## Requirements

### Requirement: Balance Presupuestario en Tiempo Real y Disponibilidad de Cupos (FR-12)
El sistema SHALL presentar en `/presupuesto` un selector de programa alimentado por `GET /api/v1/programas`, las cuatro tarjetas KPI del balance real (`presupuestoTotalAsignado`, `presupuestoReservado`, `presupuestoEjecutado`, `presupuestoDisponible`) y la barra segmentada de cupos (`cuposOcupados`, `cuposReservados`, `cuposDisponibles` sobre `cupoTotal`) desde `GET /api/v1/programas/{id}/balance`.

#### Scenario: Visualización del balance y actualización al cambiar de programa
- **GIVEN** un usuario autenticado en `/presupuesto` con al menos un programa disponible
- **WHEN** selecciona un programa en el selector superior o solicita actualizar
- **THEN** el sistema consulta `GET /api/proxy/prg/api/v1/programas/{id}/balance` y `movimientos` y renderiza los cuatro KPIs financieros con porcentajes derivados y la barra segmentada de cupos
- **AND** etiqueta claramente el indicador de reserva reflejando los datos reales disponibles en `BalancePresupuestarioProgramaResponse`.

### Requirement: Bitácora Inmutable y Filtrable de Movimientos Presupuestarios
El sistema SHALL mostrar una tabla paginada de solo lectura consumiendo `GET /api/v1/programas/{id}/movimientos` con filtros por `tipoMovimiento` (los 8 tipos de `TipoMovimientoPresupuestario`), `periodoAcademicoId` y `referenciaExternaId` (validando formato GUID), acción para copiar referencias truncadas y exportación CSV en cliente.

#### Scenario: Filtrado de bitácora y validación de referencia GUID
- **GIVEN** movimientos presupuestarios registrados para el programa seleccionado
- **WHEN** el usuario filtra por un chip de `tipoMovimiento`, por `periodoAcademicoId` o introduce una referencia externa
- **THEN** el sistema valida que `referenciaExternaId` sea un GUID válido antes de enviarlo como query param y actualiza la tabla paginada desde `ms-prg`
- **AND** permite copiar el `referenciaExternaId` completo o `usuarioAutorId` y descargar el archivo CSV de la bitácora visible.

### Requirement: Modal de Cierre Contable de Período
El sistema SHALL ofrecer un modal separado **Ejecutar Cierre Contable de Período** que muestre el resumen del balance actual, advierta sobre reservas pendientes (`presupuestoReservado > 0` o `cuposReservados > 0`), solicite `periodoAcademicoId`, `observaciones` y la casilla irreversible `cerrarProgramaDefinitivamente`, e invoque `POST /api/v1/programas/{id}/cerrar-periodo`.

#### Scenario: Cierre exitoso de período y refresco inmediato
- **GIVEN** un programa abierto con el modal de cierre contable abierto
- **WHEN** el usuario ingresa `periodoAcademicoId`, `observaciones` y confirma la operación
- **THEN** el sistema envía `POST /api/proxy/prg/api/v1/programas/{id}/cerrar-periodo` y ante `200 OK` cierra el modal, muestra `saldoNoEjecutadoConsolidado` y `estadoProgramaResultante`, y actualiza los KPIs, cupos y bitácora con el `movimientoCierre` devuelto.

#### Scenario: Manejo de rechazo del cierre por reservas pendientes o estado inválido
- **GIVEN** una solicitud de cierre contable rechazada por el backend con `400` o `409 Conflict`
- **WHEN** el cliente HTTP recibe el `ProblemDetails`
- **THEN** el modal permanece abierto mostrando el motivo exacto del rechazo mediante `ProblemAlert` para permitir su corrección.

### Requirement: Visibilidad de Cierre Contable y Navegación por Rol en Presupuesto (`/presupuesto`)
El sistema SHALL mostrar el botón **Ejecutar cierre de período** en `/presupuesto` únicamente a usuarios con roles financieros o de dirección/coordinación autorizados (`ADMIN_FINANCIERO`, `COORDINADOR_PROGRAMA` o `DIRECCION`), ocultándolo para roles de solo lectura y bloqueando el acceso a roles externos (`POSTULANTE`, `BECARIO`).

#### Scenario: Rol de solo lectura consulta `/presupuesto`
- **WHEN** un usuario con rol de solo lectura (como `AUDITOR_INTERNO`, `AUDITOR_EXTERNO` o `MIEMBRO_COMITE`) consulta `/presupuesto`
- **THEN** puede ver el balance presupuestario, los cupos y la bitácora de movimientos
- **AND** el botón **Ejecutar cierre de período** no se renderiza en el encabezado.

#### Scenario: Rol externo intenta abrir `/presupuesto` por URL
- **WHEN** un usuario con sesión exclusivamente externa (`POSTULANTE` o `BECARIO`) intenta navegar directamente a `/presupuesto`
- **THEN** `middleware.ts` lo redirige al portal externo sin cargar la vista presupuestaria.

### Requirement: Consulta y exportación del reporte financiero por programa (RF-23)
Control Presupuestario SHALL ofrecer una pestaña de solo lectura para consultar el último corte de MS-AUD y descargar su Excel por el proxy autenticado del portal.

#### Scenario: Selección y actualización
- **WHEN** un usuario autorizado abre Reporte financiero, cambia el programa o actualiza
- **THEN** ve fecha, periodo, moneda, presupuesto, compromisos, cupos y liberaciones por revocación del programa seleccionado sin identificadores técnicos
- **AND** conserva el acceso al balance operativo y su bitácora.

#### Scenario: Acceso y estados sin datos
- **WHEN** faltan el permiso programas:leer o los roles Dirección, Administración Financiera o Coordinación de Programa
- **THEN** la pestaña permanece oculta
- **AND** el servidor valida el alcance del programa y el segundo factor en cada operación.

#### Scenario: Corte pendiente
- **WHEN** la consulta devuelve 404
- **THEN** se muestra un estado vacío con opción de actualizar y sin datos o descarga del programa anterior.

#### Scenario: Archivo agregado
- **WHEN** el usuario solicita Excel con un corte disponible
- **THEN** se descarga el XLSX de la ruta de exportación de ese programa con un nombre público y se informa cualquier error sin revelar identificadores.
