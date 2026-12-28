## Contexto

MS-BEC registra fecha, monto, método y destinatario de la ejecución. Un intento fallido o devuelto requiere resolver la incidencia antes del reintento. La confirmación exige segundo factor de sesión y una autorización de la operación.

## Decisiones verificadas

- Para el becario se usa su cuenta activa. Para la institución se consulta a MS-PRG por programa, periodo y matrícula. Se conserva el destino cifrado oficial. El valor enviado por el operador se ignora y puede omitirse.
- MS-BEC guarda la intención antes de consumir el OTP. Si el resultado es ambiguo consulta por clave sin reenviar el código. Un rechazo definitivo vinculado permite una autorización nueva.
- La confirmación requiere un acuse financiero válido. La clave estable permite conciliar el movimiento y repetir la petición sin duplicar el pago.

## Trazabilidad

[API de desembolsos](../../../../docs/contratos/ms-bec/desembolsos-api.md) · [Cuenta institucional](../../../../docs/contratos/ms-prg/cuenta-institucional.md) · [Movimientos](../../../../docs/contratos/ms-prg/movimientos-presupuesto.md) · [OTP](../../../../docs/contratos/ms-plt/otp-consumo.md).
