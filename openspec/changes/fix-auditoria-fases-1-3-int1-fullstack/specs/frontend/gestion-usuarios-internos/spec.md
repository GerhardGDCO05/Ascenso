# Spec Delta

## ADDED Requirements

### Requirement: Modo solo lectura en usuarios inactivos, prevención de auto-desactivación, confirmación en reactivación y errores humanizados
Las vistas `/administracion/usuarios` y su modal de asignaciones SHALL renderizarse en modo solo lectura (con banner superior y controles deshabilitados) para usuarios `INACTIVO`, ocultar o deshabilitar la acción **Desactivar** sobre la propia cuenta autenticada, exigir confirmación y estado de carga al **Reactivar**, usar `noValidate`, y aplicar `humanizarErrorServidor` con `ocultarMetadatosTecnicos` en todas sus alertas.

#### Scenario: Edición bloqueada para usuario inactivo
- **WHEN** un administrador abre las asignaciones de un usuario en estado `INACTIVO`
- **THEN** la interfaz muestra un banner superior de solo lectura y deshabilita la modificación de roles y alcances

#### Scenario: Auto-desactivación bloqueada y confirmación al reactivar
- **WHEN** el administrador visualiza su propia fila o presiona **Reactivar** en un usuario inactivo
- **THEN** no puede desactivar su propia cuenta y la reactivación solicita confirmación explícita mostrando estado de carga mientras se procesa
