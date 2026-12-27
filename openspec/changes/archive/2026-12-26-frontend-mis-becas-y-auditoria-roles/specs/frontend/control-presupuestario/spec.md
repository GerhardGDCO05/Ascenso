## ADDED Requirements

### Requirement: Visibilidad de Cierre Contable y Navegación por Rol en Presupuesto (`/presupuesto`)
El sistema SHALL mostrar el botón **Ejecutar cierre de período** en `/presupuesto` únicamente a usuarios con roles financieros o de dirección/coordinación autorizados (`ADMIN_FINANCIERO`, `COORDINADOR_PROGRAMA` o `DIRECCION`), ocultándolo para roles de solo lectura y bloqueando el acceso a roles externos (`POSTULANTE`, `BECARIO`).

#### Scenario: Rol de solo lectura consulta `/presupuesto`
- **WHEN** un usuario con rol de solo lectura (como `AUDITOR_INTERNO`, `AUDITOR_EXTERNO` o `MIEMBRO_COMITE`) consulta `/presupuesto`
- **THEN** puede ver el balance presupuestario, los cupos y la bitácora de movimientos
- **AND** el botón **Ejecutar cierre de período** no se renderiza en el encabezado.

#### Scenario: Rol externo intenta abrir `/presupuesto` por URL
- **WHEN** un usuario con sesión exclusivamente externa (`POSTULANTE` o `BECARIO`) intenta navegar directamente a `/presupuesto`
- **THEN** `middleware.ts` lo redirige al portal externo sin cargar la vista presupuestaria.
