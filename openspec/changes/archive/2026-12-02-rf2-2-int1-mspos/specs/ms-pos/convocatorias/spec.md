## MODIFIED Requirements

### Requirement: Consulta pública de convocatorias abiertas

El sistema `MS-POS` SHALL exponer `GET /api/v1/convocatorias/abiertas` para usuarios autenticados, devolviendo únicamente las convocatorias obtenidas en tiempo real desde `MS-PRG` cuya ventana esté vigente según el reloj del servidor (`fechaApertura <= ahora <= fechaCierre`), incluyendo fechas, cupos, indicador de revisión previa, criterios de elegibilidad y documentos requeridos.

#### Scenario: Consulta exitosa de convocatorias abiertas

- **GIVEN** un usuario autenticado y convocatorias abiertas vigentes devueltas por `MS-PRG`
- **WHEN** envía `GET /api/v1/convocatorias/abiertas`
- **THEN** el sistema responde `200 OK` con el listado completo de convocatorias abiertas, sus criterios de elegibilidad y documentos requeridos.

#### Scenario: Exclusión síncrona de convocatorias fuera de ventana

- **GIVEN** un usuario autenticado y una convocatoria devuelta por `MS-PRG` cuya `fechaCierre` ya fue superada por el reloj del servidor
- **WHEN** envía `GET /api/v1/convocatorias/abiertas`
- **THEN** el sistema responde `200 OK` excluyendo las convocatorias fuera de su ventana vigente.

#### Scenario: Listado vacío cuando no hay convocatorias abiertas

- **GIVEN** un usuario autenticado y ninguna convocatoria abierta vigente
- **WHEN** envía `GET /api/v1/convocatorias/abiertas`
- **THEN** el sistema responde `200 OK` con un arreglo vacío `[]`.

#### Scenario: Rechazo sin autenticación válida

- **GIVEN** una solicitud sin token de acceso válido
- **WHEN** intenta consultar `GET /api/v1/convocatorias/abiertas`
- **THEN** el sistema responde `401 Unauthorized` y no consulta el servicio de programas.
