# Spec Delta

## ADDED Requirements

### Requirement: Guarda anti-auto-desactivación por identidad federada, máquina de estados, evento de activación y seguridad transaccional
El sistema `MS-PLT` SHALL impedir la auto-desactivación comparando tanto `Usuario.Id` como `KeycloakSubjectId` contra el actor autenticado, centralizar las transiciones del agregado `Usuario` en `MaquinaEstadosUsuario` + `TransicionarEstado(...)` (con prueba de arquitectura), emitir el evento simétrico `UsuarioInternoActivado` al reactivar, y aplicar compensación explícita cuando falle la persistencia tras invocar al proveedor de identidad.

#### Scenario: Bloqueo de auto-desactivación cuando el token identifica al usuario por `KeycloakSubjectId`
- **WHEN** el actor autenticado intenta desactivar su propia cuenta identificada por `KeycloakSubjectId` aunque difiera del `Usuario.Id` interno
- **THEN** el sistema rechaza la operación indicando que no puede desactivar su propia cuenta

#### Scenario: Reactivación emite evento simétrico y pasa por máquina de estados
- **WHEN** se reactiva un usuario interno `INACTIVO`
- **THEN** la transición ocurre mediante `TransicionarEstado(...)` validada por `MaquinaEstadosUsuario` y emite el evento `UsuarioInternoActivado`

#### Scenario: Fallo de persistencia tras crear o modificar cuenta en proveedor de identidad
- **WHEN** la llamada externa al proveedor de identidad tiene éxito pero el commit en PostgreSQL falla
- **THEN** el manejador ejecuta la compensación correspondiente y registra el resultado estructurado sin dejar la base inconsistente
