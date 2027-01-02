# Estándar de cobertura de código

Este documento define cómo medir, validar y publicar la cobertura de pruebas de
los microservicios .NET y del frontend de Ascenso. El objetivo es que cada
componente tenga un resultado independiente y verificable en sus pull requests.

## 1. Alcance

La cobertura se calcula por microservicio y por cada una de estas capas:

- `Domain`
- `Application`
- `Infrastructure`
- `Api`
- `frontend`

En cada microservicio, el reporte debe mostrar el porcentaje de cada capa y el
porcentaje combinado del servicio. El frontend debe tener su propio porcentaje,
separado de los microservicios. Los resultados combinados se calculan a partir
de las líneas únicas cubiertas y no cubiertas; no se obtienen promediando los
porcentajes de capas o componentes.

La cobertura total de Ascenso debe presentar los resultados de cada
microservicio y del frontend, además de un combinado global calculado sobre las
líneas únicas de todos los reportes. El resultado global no sustituye los
porcentajes individuales ni permite que un componente por debajo del umbral
quede oculto.

## 2. Métrica y umbral

- La métrica obligatoria es **cobertura de líneas ejecutables**.
- El umbral objetivo es **al menos 80 %** en cada capa de cada microservicio y
  en el frontend. Un resultado de exactamente 80 % cumple.
- Los porcentajes combinados de cada microservicio y de Ascenso se informan
  como contexto, pero no compensan una capa o componente por debajo del umbral.
- La cobertura de ramas puede publicarse como dato informativo, pero no
  reemplaza el umbral de líneas.
- El cálculo debe contar cada línea fuente una sola vez, incluso si aparece en
  varios reportes de pruebas.

Se excluyen del denominador el código generado, archivos de migración, archivos
de pruebas, `bin/`, `obj/` y código de dependencias externas. Las exclusiones
deben ser explícitas, iguales para todos los microservicios y no deben ocultar
implementaciones escritas por el equipo.

## 3. Pruebas que alimentan la medición

Las pruebas deben corresponder a la responsabilidad de cada capa, de acuerdo
con el [estándar de pruebas .NET, DDD y arquitectura hexagonal](./est_ndar_de_testing_net_ddd_hexagonal%20.md):

- **Domain:** pruebas unitarias de reglas, agregados, objetos de valor y
  servicios de dominio.
- **Application:** pruebas unitarias de casos de uso y handlers, usando dobles
  para los puertos externos.
- **Infrastructure:** pruebas de integración de repositorios y adaptadores.
- **Api:** pruebas de integración de endpoints, middleware y composición de la
  API. Se debe medir el ensamblado de API, sin contar como cobertura API el
  código de otros ensamblados que la prueba invoque.
- **Frontend:** pruebas automatizadas de componentes y lógica de interfaz. Las
  pruebas E2E complementan la validación funcional, pero no sustituyen un
  reporte de líneas de cobertura del frontend.

Se combinan los reportes de pruebas unitarias e integración del mismo
microservicio. Las pruebas de arquitectura pueden ejecutarse en CI, pero no
sustituyen las pruebas de comportamiento ni deben inflar el resultado mediante
exclusiones artificiales.

## 4. Cálculo por microservicio

La implementación debe seguir este flujo:

1. CI identifica las soluciones y proyectos de prueba del microservicio.
2. Cada ejecución de pruebas que cubra código de producción genera un reporte
   Cobertura en formato Cobertura (`coverage.cobertura.xml`).
3. CI recoge los reportes unitarios y de integración del mismo microservicio.
4. Para .NET, un verificador común filtra las clases de `Domain`,
   `Application`, `Infrastructure` y `Api`, clasifica sus líneas por capa y
   deduplica cada línea por proyecto, archivo y número de línea. Para el
   frontend, el runner y el recolector de cobertura generan el reporte de sus
   pruebas.
5. El verificador calcula por capa y por frontend:

   `porcentaje = líneas cubiertas / líneas ejecutables totales * 100`

6. Si falta un reporte requerido, una capa no contiene líneas medibles o una
   capa o el frontend obtiene menos de 80 %, el job de cobertura falla con un
   mensaje que identifique el microservicio o componente, la capa y el
   resultado.

El verificador .NET debe ser compartido y recibir el microservicio y la
ubicación de los reportes como argumentos o configuración. La cobertura del
frontend se integra como un job independiente con su herramienta de pruebas.
No se deben codificar namespaces, umbrales ni rutas exclusivamente para
MS-BEC.

## 5. Ejecución en CI

El workflow `.github/workflows/ci-cd.yml` debe conservar la ejecución por
microservicio:

- En un push o pull request, ejecutar build y pruebas para cada microservicio
  afectado.
- Generar y verificar cobertura para cada microservicio afectado.
- Ejecutar y verificar la cobertura del frontend cuando cambie el frontend o
  una configuración compartida que lo afecte.
- Si un cambio compartido afecta a todos los microservicios, ejecutar la
  medición para todos ellos.
- En una ejecución manual o programada de verificación integral, permitir medir
  todos los microservicios, no solo los modificados.
- Mantener la compilación y las pruebas separadas por microservicio para que un
  fallo sea atribuible al equipo responsable.

Los reportes intermedios pueden publicarse como artefactos separados de entrada
por servicio y tipo de pruebas. Después de combinarlos y validarlos, CI debe
publicar un artefacto final por componente con nombre estable, por ejemplo
`coverage-ms-becas`, `coverage-ms-postulaciones`, `coverage-ms-prg`,
`coverage-ms-plt`, `coverage-ms-aud` y `coverage-frontend`.

## 6. Resultado visible en GitHub

Para cada pull request, el check de cobertura debe:

- Mostrar en el resumen del job el porcentaje y el resultado de `Domain`,
  `Application`, `Infrastructure`, `Api` y el combinado del microservicio;
  mostrar el porcentaje del frontend por separado.
- Publicar un comentario resumido en el pull request con los mismos datos.
  Si hay varios componentes afectados, incluir una fila por cada uno y
  actualizar el comentario existente en vez de crear comentarios repetidos.
- Subir como artefacto de la ejecución el reporte Cobertura y, si se genera,
  un reporte HTML legible. El artefacto se descarga desde la sección
  **Artifacts** de la ejecución de GitHub Actions asociada al pull request.
- Fallar el check cuando no se cumpla el umbral o no se pueda calcular un
  resultado válido.

El comentario del pull request requiere conceder únicamente el permiso de
escritura de pull requests al workflow que lo publique. Los reportes no deben
enviarse a servicios externos salvo que el equipo lo acuerde por separado.

## 7. Incorporación gradual del umbral

Antes de activar el bloqueo del 80 % para todos los servicios, se debe
ejecutar una medición inicial y publicar una línea base por capa. Si una capa
existente está por debajo del objetivo:

1. Mantener visible su porcentaje real en cada pull request.
2. No permitir que el cambio reduzca la cobertura existente de esa capa.
3. Aumentar la cobertura con pruebas enfocadas en comportamiento faltante.
4. Activar el bloqueo del 80 % para esa capa o componente cuando alcance el
   objetivo.

La transición es temporal: no se debe presentar una capa por debajo del umbral
como si cumpliera el estándar.

## 8. Estado actual del repositorio

Estado tras implementar la cobertura de MS-BEC:

- `.github/workflows/ci-cd.yml` descubre microservicios y ejecuta sus pruebas
  según los cambios detectados. La medición de cobertura está implementada
  únicamente para MS-BEC.
- Para MS-BEC, el job de cobertura combina los reportes unitarios y de
  integración y verifica `Domain`, `Application`, `Infrastructure` y `Api`,
  con un mínimo de 80 % por capa.
- `Apps/services/ms-becas/scripts/verify_coverage.py` recibe el prefijo de
  namespace y el nombre del componente para clasificar las capas; el workflow
  todavía no aplica el verificador a los demás microservicios.
- El workflow no configura cobertura del frontend. El `package.json` del
  frontend tampoco define actualmente un script de pruebas automatizadas.

La medición completa por capa está implementada para MS-BEC, pero la cobertura
del resto de microservicios y del frontend sigue pendiente.
