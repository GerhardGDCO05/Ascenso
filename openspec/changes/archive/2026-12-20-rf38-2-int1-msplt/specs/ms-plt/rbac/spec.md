## MODIFIED Requirements

### Requirement: Catálogo oficial de permisos atómicos y roles base protegidos

`MS-PLT` SHALL mantener un catálogo sembrado de permisos atómicos en formato `recurso:accion` (incluyendo `calendario:gestionar` y el permiso sensible `calendario:activar_periodo` asignado por defecto únicamente a `DIRECCION`) y los 9 roles base de sistema (`DIRECCION`, `COORDINADOR_PROGRAMA`, `MIEMBRO_COMITE`, `ADMIN_FINANCIERO`, `AUDITOR_INTERNO`, `AUDITOR_EXTERNO`, `ENLACE_UNIVERSIDAD`, `POSTULANTE`, `BECARIO`), prohibiendo eliminar roles de sistema (`409 ROL_SISTEMA_PROTEGIDO`) y excluyendo `rubricas:gestionar` de `ADMIN_FINANCIERO`.

#### Scenario: Protección de roles de sistema e invariantes de matriz inicial

- **GIVEN** el catálogo RBAC sembrado en `MS-PLT`
- **WHEN** se consulta la matriz inicial o se intenta eliminar un rol de sistema como `ADMIN_FINANCIERO`
- **THEN** `ADMIN_FINANCIERO` no posee `rubricas:gestionar`, `MIEMBRO_COMITE` posee únicamente evaluación propia, únicamente `DIRECCION` posee por defecto `calendario:activar_periodo` y la eliminación de cualquier rol de sistema es rechazada con `409 ROL_SISTEMA_PROTEGIDO`.
