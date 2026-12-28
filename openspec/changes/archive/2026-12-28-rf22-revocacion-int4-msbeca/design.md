## Contexto

La revocación admite becas otorgadas, activas o suspendidas. Requiere rol y alcance autorizados, segundo factor, justificación y una autorización OTP vinculada a la operación.

## Decisiones

1. Bloquear la beca y guardar la intención con la identidad original antes del consumo. El código OTP no se almacena.
2. Si el resultado es incierto, consultar MS-PLT por clave sin reenviar el código. Un estado terminal de expiración o bloqueo solo permite descartar el intento si coincide la vinculación y no hubo consumo.
3. Si se perdió la respuesta financiera, consultar el movimiento en MS-PRG. Solo repetir el registro ante ausencia confirmada, con la misma clave y contenido.
4. Tras validar el acuse, guardar la revocación, las cuotas canceladas, el historial y el Outbox en una transacción. Eliminar la intención en esa transacción.

## Verificación

La prueba de pérdida de respuestas y la reentrega de mensajes se ejecutaron en bases aisladas. Los casos con pagos parciales se verificaron también en pruebas de persistencia.
