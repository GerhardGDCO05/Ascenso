# Spec Delta

## ADDED Requirements

### Requirement: Acceso Contextual a Configuración de Recordatorios desde Comités Evaluadores
El sistema SHALL ofrecer en `/comites` un botón secundario discreto **Configurar recordatorios**, protegido exclusivamente mediante `<PermissionGate permission="mensajeria:atender_postulaciones">`, que navegue a `/administracion/recordatorios` trasladando el parámetro `?programaId=...` cuando exista un Programa de Beca seleccionado en la pantalla.

#### Scenario: Navegación contextual preservando el Programa de Beca seleccionado
- **GIVEN** un usuario autenticado en `/comites` cuyos permisos incluyen `mensajeria:atender_postulaciones`
- **WHEN** visualiza el encabezado de `/comites` con o sin un Programa de Beca seleccionado y pulsa **Configurar recordatorios**
- **THEN** el enlace navega a `/administracion/recordatorios?programaId=<id>` si hay un programa válido seleccionado, o a `/administracion/recordatorios` en caso contrario
- **AND** si el usuario carece de `mensajeria:atender_postulaciones`, el botón **Configurar recordatorios** no se renderiza.
