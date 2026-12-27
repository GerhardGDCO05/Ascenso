## ADDED Requirements

### Requirement: Visibilidad de Acciones de Escritura y Navegación por Rol en Universidades (`/universidades`)
El sistema SHALL mostrar los controles de escritura en `/universidades` (**Registrar universidad**, **Nuevo convenio**, **Marcar como VENCIDO**, **Agregar carrera** y el formulario de publicación de costos de matrícula) únicamente a roles administrativos autorizados (`COORDINADOR_PROGRAMA` o `DIRECCION`), ocultándolos para roles de solo lectura (`ADMIN_FINANCIERO`, `MIEMBRO_COMITE`, auditores) y bloqueando el acceso a roles externos (`POSTULANTE`, `BECARIO`).

#### Scenario: Rol sin permisos de gestión de convenios consulta `/universidades`
- **WHEN** un usuario con rol `ADMIN_FINANCIERO`, `AUDITOR_INTERNO`, `AUDITOR_EXTERNO` o `MIEMBRO_COMITE` consulta `/universidades`
- **THEN** puede inspeccionar universidades, convenios, carreras y costos históricos en modo lectura
- **AND** no se renderizan los botones **Registrar universidad**, **Nuevo convenio**, **Marcar como VENCIDO**, **Agregar carrera** ni el formulario para publicar nuevos aranceles.

#### Scenario: Rol externo intenta abrir `/universidades` por URL
- **WHEN** un usuario con sesión exclusivamente externa (`POSTULANTE` o `BECARIO`) intenta navegar directamente a `/universidades`
- **THEN** `middleware.ts` lo redirige al portal externo sin cargar la vista de universidades.
