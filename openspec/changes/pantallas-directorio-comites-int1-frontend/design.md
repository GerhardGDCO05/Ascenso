## Context
Las cuentas pueden existir solo en Keycloak. La cédula pertenece a Persona en Plataforma.

## Decisions
MS-PLT autoriza con comites:gestionar, segundo factor y alcance del programa. Consulta roles de Keycloak y descarta cuentas deshabilitadas o inactivas. Permite coincidencia exacta del documento registrado sin devolverlo ni incluirlo en la URL. La interfaz conserva el sujeto separado del texto. MS-POS sigue validando la incorporación.

## Contrato de consulta
`POST /api/v1/directorio-comite/consultar` recibe `programaId` y, opcionalmente, `documento` en el cuerpo JSON. Devuelve una lista de `subjectId`, `nombre`, `usuario`, `correo` y `esEvaluador`. Solo se consultan MIEMBRO_COMITE y COORDINADOR_PROGRAMA con el programa asignado. Se excluyen cuentas locales inactivas. La búsqueda por documento exige un vínculo con Persona. Para agregar una persona evaluadora se requiere que sea miembro del rol MIEMBRO_COMITE y que aún no integre el comité. La jefatura puede elegir su propia cuenta sin depender de esta lectura.

## Evidencia
Pasaron cuatro casos HTTP de permiso, 2FA y programa en el host de pruebas y un caso de PostgreSQL con Keycloak simulado para coincidencia exacta, cuenta sin ficha local, deduplicación y exclusiones. En Keycloak local se comprobó por separado la pertenencia de las cuentas al programa mediante la consulta de roles. En el portal local, el coordinador incorporó a `miembro-comite.local`. El directorio respondió 200 y MS-POS respondió 201. Una consulta de solo lectura confirmó la membresía activa como EVALUADOR INTERNO en el comité de CONV-2026-1-01.
