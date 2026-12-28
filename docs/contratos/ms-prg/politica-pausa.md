# Política de pausa de un programa · HTTP interno v1

`GET /internal/v1/programas/{programaBecaId}/politica-pausa?periodoId={periodoAcademicoId}` exige el permiso `programas:leer`. La consulta no reserva cupos ni crea calendarios. Devuelve `200` con ambos identificadores, `estado: ACTIVO` y `duracionMaximaPausaPeriodos` entera no negativa. Cero deshabilita las pausas.

Los identificadores vacíos o la omisión del periodo producen `400 SOLICITUD_INVALIDA`. El programa inexistente o inactivo produce `404 PROGRAMA_BECA_NO_ENCONTRADO` o `404 PROGRAMA_BECA_INACTIVO`. Los demás rechazos conservan el código v1 `404 POLITICA_PAUSA_NO_ENCONTRADA` y añaden una extensión de ProblemDetails.

| causa | Condición |
| --- | --- |
| `POLITICA_PAUSA_NO_CONFIGURADA` | No existen condiciones válidas de permanencia. Se comprueba antes del calendario. |
| `CALENDARIO_ACADEMICO_NO_ENCONTRADO` | El periodo solicitado no tiene calendario activo para el programa. No presupone que el periodo global no exista en MS-PLT. |

[Consumidor y política de errores](../ms-bec/politica-pausas.md) · [Pruebas y aceptación delegada](../ms-bec/evidencia-rf27.md).
