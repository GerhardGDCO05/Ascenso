## ADDED Requirements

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
