# Política de pausas consumida por MS-BEC

El DDD asigna a `MS-PRG` la configuración oficial del programa, que incluye
`duracionMaximaPausaPeriodos`. `MS-BEC` consulta esa duración al solicitar y
al aprobar una pausa; no mantiene una tabla espejo. Los requisitos de
reactivación provienen de la regla del DDD: nuevo `ReporteAcademico` aprobado
con `EvaluacionPermanencia.cumpleCondiciones == true`.

## Contrato interno propuesto a MS-PRG

La ruta aún **no está publicada por MS-PRG**. El cliente de MS-BEC queda
preparado para `GET /internal/v1/programas/{programaBecaId}/politica-pausa?periodoId={periodoAcademicoId}`
con token de servicio y `X-Correlation-ID`.

Respuesta esperada (`200`):

```json
{
  "programaBecaId": "019abcde-0000-7000-8000-000000000001",
  "periodoAcademicoId": "019abcde-0000-7000-8000-000000000002",
  "duracionMaximaPausaPeriodos": 2,
  "estado": "ACTIVO"
}
```

`0` significa que el programa no habilita pausas en ese periodo. Un `404`,
un cuerpo vacío, campos omitidos, identificadores distintos, duración negativa
o estado no activo bloquean la operación antes de escribir datos locales.
Una caída de MS-PRG produce `503`; la ausencia de configuración produce `422`.
MS-PRG debe confirmar la ruta, el esquema y la semántica de vigencia antes de
considerar completa la integración 20.4.
