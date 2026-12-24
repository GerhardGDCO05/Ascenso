# Spec Delta

## ADDED Requirements

### Requirement: Bloqueo de 2FA en roles protegidos, validación de permisos obligatorios, refresco desde servidor y errores humanizados
La vista `/administracion/roles` SHALL bloquear la desactivación del requisito de 2FA en los 6 roles sistema protegidos, validar que todo rol conserve al menos un permiso antes de guardar, pedir confirmación al revocar permisos o 2FA, refrescar la lista desde servidor tras actualizar, usar `noValidate`, y presentar todos los errores mediante `humanizarErrorServidor` y `ProblemAlert` con `ocultarMetadatosTecnicos`.

#### Scenario: Intento de desactivar 2FA en un rol sistema protegido
- **WHEN** el administrador abre la edición de uno de los 6 roles sistema protegidos
- **THEN** el selector de verificación en dos pasos permanece bloqueado con una explicación clara de negocio

#### Scenario: Guardado de rol sin permisos o tras error de servidor
- **WHEN** el usuario intenta guardar un rol sin permisos seleccionados o el servidor devuelve un error de negocio
- **THEN** el formulario valida y explica en español el problema sin mostrar códigos internos, UUIDs ni metadatos técnicos
