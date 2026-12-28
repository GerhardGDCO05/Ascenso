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

`0` significa que el programa no habilita pausas en ese periodo. En
`PoliticaPausaProgramaClient` conserva el `codigo` del `ProblemDetails` de
`MS-PRG` y lo expone como un error `422` diferenciable: `PROGRAMA_BECA_NO_ENCONTRADO`,
`PROGRAMA_BECA_INACTIVO` o `POLITICA_PAUSA_NO_ENCONTRADA`. Un cuerpo vacío usa
`POLITICA_PAUSA_NO_ENCONTRADA` como código seguro. Un cuerpo vacío, campos
omitidos, identificadores distintos, duración negativa o estado distinto de
`ACTIVO` bloquean la operación antes de escribir datos locales (`422`), y una
caída o error remoto de `MS-PRG` produce `503`. Del lado proveedor (`MS-PRG`),
la ruta, el esquema y la validación de vigencia del período quedan publicados y
cubiertos por pruebas de aplicación e integración; la activación del cliente en
`MS-BEC` depende únicamente de su configuración y pruebas E2E en ese servicio.
El adaptador queda en fallo cerrado mientras
`Clientes:Programas:PoliticaPausaContratoConfirmado=false` (valor por defecto).
