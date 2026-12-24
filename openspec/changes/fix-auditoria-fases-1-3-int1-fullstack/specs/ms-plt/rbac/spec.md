# Spec Delta

## ADDED Requirements

### Requirement: Protección contra eliminación de roles en uso, permisos críticos de Dirección y consulta PBAC para asignación
El sistema `MS-PLT` SHALL impedir eliminar un rol personalizado con usuarios asignados devolviendo `409 Conflict` (`ROL_EN_USO`) tanto por verificación previa como por traducción de FK `23503`, proteger los permisos críticos de gobernanza de `DIRECCION` (`roles:gestionar`, `usuarios:asignar_roles`), y permitir lectura de `GET /api/v1/roles` a usuarios con `roles:gestionar` o `usuarios:asignar_roles`.

#### Scenario: Eliminación de rol personalizado con asignaciones activas
- **WHEN** un administrador intenta eliminar un rol personalizado que tiene al menos un usuario asignado (o colisiona con la restricción FK `23503`)
- **THEN** el sistema responde `409 Conflict` con `codigo = ROL_EN_USO` en lugar de `500 Internal Server Error`

#### Scenario: Protección contra auto-bloqueo de permisos en el rol DIRECCION
- **WHEN** se intenta remover `roles:gestionar` o `usuarios:asignar_roles` del rol base `DIRECCION`
- **THEN** el sistema rechaza la operación con error de regla de negocio en español

#### Scenario: Consulta de roles permitida para asignar roles a usuarios
- **WHEN** un usuario autenticado con `usuarios:asignar_roles` (sin `roles:gestionar`) consulta `GET /api/v1/roles`
- **THEN** el sistema responde `200 OK` con el listado de roles disponibles
