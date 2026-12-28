# RF-20 — Cuenta de destino institucional

El [contrato de MS-PRG](../ms-prg/cuenta-institucional.md) fue aprobado por su equipo el 28 de diciembre de 2026. La [evidencia de integración](evidencia-rf.md#destino-rf20) documenta la prueba con los servicios locales.

## Consulta interna

`GET /internal/v1/programas/{programaBecaId}/periodos/{periodoAcademicoId}/cuenta-institucional?costoMatriculaReferenciaId={id}`

MS-BEC toma las tres referencias de la beca bloqueada, incluida la referencia
de matrícula congelada para el periodo. Envía el token S2S y la correlación.
El operador puede omitir `cuentaDestinoCifrada`. El valor que envíe se ignora.

MS-PRG debe verificar la pertenencia de la matrícula al programa y periodo,
resolver una única universidad autorizada con convenio y cuenta vigentes y
autorizar al cliente de servicio. Si el vínculo es ambiguo no debe devolver
una cuenta. La respuesta HTTP 200 contiene estos campos JSON.

| Campo | Condición |
| --- | --- |
| `programaBecaId`, `periodoAcademicoId`, `costoMatriculaReferenciaId` | UUID coincidentes con la consulta |
| `universidadAliadaId` | UUID no vacío de la universidad que MS-PRG resolvió para esa matrícula |
| `vigente` | Booleano verdadero |
| `numeroCuentaCifrado` | Formato de snapshot de MS-BEC, `v1:nonce:etiqueta:cifrado` con segmentos Base64, nonce de 12 bytes y etiqueta de 16 bytes |

El cliente comprueba el formato del cifrado. La autenticidad del contenido,
el formato interoperable, la custodia de claves y el permiso S2S deben
acordarse con el propietario antes de habilitarlo. No se deben compartir
claves ni guardar números en claro en la evidencia.

## Habilitación y aceptación

`Clientes:Programas:CuentaInstitucionalContratoConfirmado` permanece en
`false`. La integración exige además `Clientes:Programas:UsaServiceToken=true`.
Una compuerta cerrada, error HTTP, timeout, identidad inconsistente o formato
inválido produce `503 DEPENDENCIA_NO_DISPONIBLE` sin registrar ejecución.

La validación local usó una clave efímera y una cuenta de prueba. Antes de activar el contrato en otro entorno, verificar el permiso S2S, la interoperabilidad del cifrado y la custodia de claves de ese entorno.
