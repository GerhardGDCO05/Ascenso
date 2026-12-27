# Design

## Decisions

1. **Nombres sin datos personales.** `MS-AUD` solo devuelve identificadores; el portal resuelve nombres de donantes, programas, universidades y carreras con los catálogos de `MS-PRG`. Las categorías `OTROS` y `SIN_DATO` se muestran como «Otros (grupos pequeños)» y «Sin dato».
2. **Descarga binaria.** La exportación usa `fetch` al proxy BFF para leer el archivo y las cabeceras `X-Codigo-Verificacion` y `X-Hash-Sha256`, que se muestran al usuario.
3. **Donantes del becario.** Las opciones de donante salen de las asignaciones de fondo vigentes del programa de cada beca; el becario nunca escribe identificadores.
4. **Fallo cerrado por pestaña.** `/auditoria` exige `auditoria:leer` y `/auditoria/impacto-donantes` exige `reportes:leer_impacto_donante`; el menú enlaza a la primera pestaña autorizada.
