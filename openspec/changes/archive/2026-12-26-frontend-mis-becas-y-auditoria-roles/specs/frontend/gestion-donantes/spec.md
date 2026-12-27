## ADDED Requirements

### Requirement: Visibilidad de Acciones de Escritura y Navegación por Rol en Donantes (`/donantes`)
El sistema SHALL mostrar los controles de escritura en `/donantes` (**Registrar donante**, **+ Aporte**, **Editar contacto**, **Desactivar/Reactivar**) únicamente a usuarios con roles autorizados (`ADMIN_FINANCIERO`, `COORDINADOR_PROGRAMA` o `DIRECCION`), ocultándolos por completo para roles de solo lectura y bloqueando el acceso a roles externos (`POSTULANTE`, `BECARIO`).

#### Scenario: Rol de solo lectura accede a `/donantes`
- **WHEN** un usuario con rol de solo lectura (como `AUDITOR_INTERNO`, `AUDITOR_EXTERNO` o `MIEMBRO_COMITE`) visualiza `/donantes`
- **THEN** puede consultar el listado y los KPIs sin ver los botones **Registrar donante**, **+ Aporte**, **Editar contacto** ni **Desactivar/Reactivar**.

#### Scenario: Rol externo intenta abrir `/donantes` por URL
- **WHEN** un usuario con sesión exclusivamente externa (`POSTULANTE` o `BECARIO`) intenta navegar directamente a `/donantes`
- **THEN** `middleware.ts` lo redirige al portal externo sin cargar la vista de donantes.
