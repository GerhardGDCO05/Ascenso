# Design

## Decisions

1. **Validación igual al dominio.** El formulario exige nombre, al menos un periodo y al menos un contenido antes de enviar; una lista vacía de programas, donantes o universidades significa «todos».
2. **Selección sin identificadores.** Periodos, programas, donantes y universidades se eligen de los catálogos de `MS-PLT` y `MS-PRG` con casillas y búsqueda.
3. **Descarga binaria.** El ZIP se pide con `fetch` al proxy BFF para leer `X-Codigo-Verificacion`, `X-Hash-Sha256` y `X-Neto-Desembolsado`.
4. **Segundo factor.** Si el backend rechaza por falta de 2FA, el error se muestra con `ProblemAlert` sin romper la pantalla.
