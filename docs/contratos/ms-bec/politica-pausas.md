# Política de pausas consumida por MS-BEC

El DDD asigna a `MS-PRG` la configuración oficial del programa, que incluye
`duracionMaximaPausaPeriodos`. `MS-BEC` consulta esa duración al solicitar y
al aprobar una pausa; no mantiene una tabla espejo. Los requisitos de
reactivación provienen de la regla del DDD: nuevo `ReporteAcademico` aprobado
con `EvaluacionPermanencia.cumpleCondiciones == true`.

## Contrato interno publicado por MS-PRG

La ruta ya está **publicada por `MS-PRG`** en `ProgramasInternosController`:

- **Endpoint:** `GET /internal/v1/programas/{programaBecaId:guid}/politica-pausa?periodoId={periodoAcademicoId}`
- **Autorización:** token de servicio de Keycloak con permiso PBAC `programas:leer` y cabecera `X-Correlation-ID`.
- **Validación de vigencia:** `MS-PRG` verifica que el programa exista, esté en estado `ACTIVO`, tenga `CondicionesPermanencia` configuradas (`duracionMaximaPausaPeriodos >= 0`) y posea un registro **activo** (`activo = true`) para `periodoId` en `programas.calendarios_academicos_programa`.

### Respuesta exitosa (`200 OK`)

```json
{
  "programaBecaId": "019abcde-0000-7000-8000-000000000001",
  "periodoAcademicoId": "019abcde-0000-7000-8000-000000000002",
  "duracionMaximaPausaPeriodos": 2,
  "estado": "ACTIVO"
}
```

### Códigos de error de MS-PRG (`ProblemDetails`)

| HTTP | `codigo` | Causa |
| :--- | :--- | :--- |
| `400 Bad Request` | `SOLICITUD_INVALIDA` | `programaBecaId` o `periodoId` ausente o `Guid.Empty`. |
| `404 Not Found` | `PROGRAMA_BECA_NO_ENCONTRADO` | El programa de becas no existe en `MS-PRG`. |
| `404 Not Found` | `PROGRAMA_BECA_INACTIVO` | El programa existe pero su estado es distinto de `ACTIVO`. |
| `404 Not Found` | `POLITICA_PAUSA_NO_ENCONTRADA` | El programa carece de `CondicionesPermanencia` válidas o no tiene calendario académico activo (`activo = true`) para el `periodoId` solicitado. |

### Semántica en el consumidor (`MS-BEC`)

`0` significa que el programa no habilita pausas en ese periodo.
`PoliticaPausaProgramaClient` conserva el `codigo` del `ProblemDetails` de
`MS-PRG` y lo expone como un error `422` diferenciable: `PROGRAMA_BECA_NO_ENCONTRADO`,
`PROGRAMA_BECA_INACTIVO` o `POLITICA_PAUSA_NO_ENCONTRADA`. Si el último código incluye la extensión `causa`, MS-BEC distingue `POLITICA_PAUSA_NO_CONFIGURADA` y `CALENDARIO_ACADEMICO_NO_ENCONTRADO`. Para un 404 sin causa reconocida conserva la respuesta genérica. No expone códigos arbitrarios del proveedor.

Una respuesta de éxito debe ser 200, con ambas identidades correctas, duración no negativa y estado activo. Una política mal formada produce 422 sin persistir y un fallo de transporte produce 503. La activación es explícita mediante `Clientes:Programas:PoliticaPausaContratoConfirmado`. El valor por defecto sigue en falso. Ver [contrato de MS-PRG](../ms-prg/politica-pausa.md) y [aceptación](evidencia-rf27.md).
