---
name: implementar-hu-ascenso
description: >-
  Flujo completo por compuertas para analizar, especificar con OpenSpec,
  implementar de corrido los 4 grupos (Dominio, Aplicación, Infraestructura, API+CI),
  ejecutar auditoría anti-alucinaciones y cerrar Historias de Usuario en el
  repositorio Ascenso. Usar cuando el usuario pida evaluar, planificar, implementar,
  auditar o cerrar una Historia de Usuario en cualquier microservicio del proyecto.
---

# Flujo de Implementación de HU — Proyecto Ascenso

## Reglas transversales obligatorias
- **Idioma:** español en documentación, artefactos OpenSpec, entidades/agregados de Dominio y mensajes de commit.
- **Alcance estricto:** modificar únicamente el microservicio asignado en `Apps/services/<microservicio>/` y `openspec/`. Nunca tocar otros microservicios ni `deploy/keycloak/ascenso-realm.json` salvo instrucción explícita.
- **Calidad y pruebas:** seguir `docs/est_ndar_de_testing_net_ddd_hexagonal .md` (pirámide estricta: Domain puro, Application con Fakes/Stubs/Spies, Integration contra PostgreSQL 17 real, `WireMock.Net` y `MassTransit.Testing`), relojes deterministas (`RelojFijo`/`FakeTimeProvider`, cero `DateTimeOffset.UtcNow` o `DateTime.Now`), encapsulamiento estricto sin setters públicos en `Domain`.
- **Git / PRs:** crear siempre ramas desde la última versión de `origin/develop`, proponer siempre el mensaje de commit (título + viñetas detalladas) antes de ejecutar `git commit`, y generar siempre enlaces de PR apuntando a `develop` (`/compare/develop...<rama>?expand=1`, nunca `/pull/new/...`).
- **PowerShell 5.1 (Windows):** no usar `&&` ni `||`; encadenar con `;` validando `$LASTEXITCODE`. Para commits multilínea usar archivo temporal UTF-8 sin BOM con `git commit -F`.

---

## Fase 1 — Análisis, Rama y OpenSpec (interactiva)

1. Ejecutar `git fetch origin develop`.
2. Leer la documentación maestra aplicable:
   - `openspec/config.yaml`
   - `docs/Enunciado/PRD Desarrollo.md`
   - `docs/Explicacion_del_DDD_V7.md`
   - `docs/est_ndar_de_permisos_y_realm.md`
   - `docs/est_ndar_de_testing_net_ddd_hexagonal .md`
   - `openspec/roadmaps/por_integrante.md` y `openspec/roadmaps/por_microservicio.md`
3. Contrastar la HU contra PRD, DDD y el estado real del repositorio (revisión crítica proactiva):
   - **Cuestionar el enfoque antes de construir:** no asumir a ciegas el microservicio, agregado ni diseño sugerido en la HU. Evaluar explícitamente si existe una alternativa mejor o más limpia en términos de:
     - **Dueño de agregado / ubicación de microservicio** (cohesión DDD, menor acoplamiento entre servicios y lo que ya existe en `origin/develop`).
     - **Simplicidad y mantenibilidad** (evitar duplicar datos, sobre-ingeniería o contratos innecesarios; comparar REST síncrono vs. eventos asíncronos o reutilización de piezas existentes).
     - **Reutilización y consistencia con lo ya existente:** inspeccionar patrones, políticas de seguridad/PBAC, validaciones de alcance (`programa_ids`, titularidad), excepciones y helpers ya existentes en el microservicio antes de diseñar uno nuevo, para evitar brechas entre endpoints hermanos del mismo controlador.
     - **Diseño preventivo de ciclos de vida (Máquina de Estados):** si el agregado maneja 3 o más estados o transiciones auditables, proyectar desde `design.md` una **máquina de estados declarativa (`MaquinaEstados<Agregado>`)** + un **único método privado `TransicionarEstado(...)`** que acople de forma indivisible: (1) validación de transición, (2) registro en historial de estados, (3) emisión de eventos transversales del estado destino y (4) actualización de auditoría/`Version`.
     - **Impacto en HUs futuras** (si una decisión hoy complica o facilita la siguiente HU del roadmap).
   - Si existe una mejor alternativa o un riesgo arquitectónico, **advertirlo claramente aquí con pros/contras y recomendación** — nunca dejarlo para después de implementar.
   - Reportar también cualquier incongruencia, ambigüedad o punto de alineación con PRD/DDD.
   - Proponer nombre de rama (`feature/hu-<num>-<ms>-<slug>` desde `origin/develop`), ID del cambio OpenSpec (`rf<num>-int1-<ms>`) y plan en 4 grupos (Dominio, Aplicación, Infraestructura, API+CI).
4. **Detenerse y esperar aprobación del usuario.**
5. Tras aprobación:
   - Crear la rama desde `origin/develop`.
   - Ejecutar `openspec new change <cambio>` y redactar `proposal.md`, `design.md`, `specs/<ms>/<capacidad>/spec.md` y `tasks.md` con tareas atómicas agrupadas del `1` al `4`.
   - Validar con `openspec validate <cambio> --strict` hasta obtener `is valid`.
6. **Detenerse** y avisar al usuario que los artefactos están validados (para que pueda cambiar el modelo en el selector si lo desea antes de decir `"implementa"` o `"implementa y audita seguido"`).

---

## Fase 2 — Implementación Continua por Compuertas (Grupos 1 → 4 sin pausas intermedias)

Leer `proposal.md`, `design.md`, `spec.md` y `tasks.md` del cambio activo en `openspec/changes/` e implementar secuencialmente **Grupo 1 (Dominio) → Grupo 2 (Aplicación) → Grupo 3 (Infraestructura) → Grupo 4 (API REST + OpenAPI + CI)** sin pedir confirmación entre grupos, aplicando esta compuerta obligatoria al cerrar cada grupo:

### Compuerta obligatoria por grupo
1. Implementar las tareas `[ ]` del grupo junto con sus pruebas correspondientes.
2. Ejecutar:
   - `dotnet format <sln> --no-restore`
   - `dotnet build <sln> -c Release --warnaserror --no-restore`
   - Pruebas del grupo + `ArchitectureTests` en `Release --no-build`.
   - `dotnet format <sln> --verify-no-changes --no-restore --verbosity minimal`
3. Si todo pasa con **0 errores y 0 advertencias**, marcar `[x]` las tareas del grupo en `tasks.md` y avanzar automáticamente al siguiente grupo.
4. **Límite de reintentos:** si una compilación, migración EF Core o prueba falla tras **2 intentos de corrección** dentro del mismo grupo (o si ocurre un bloqueo externo como Docker apagado o una ambigüedad de negocio no cubierta), **detenerse inmediatamente** y reportar el error exacto al usuario.

### Verificación obligatoria al cerrar el Grupo 4
1. **Auditoría de fábricas de pruebas:** revisar todos los usos de `WebApplicationFactory<Program>`, `IClassFixture`, `ConfigureTestServices` y `WithWebHostBuilder` en `IntegrationTests` del microservicio y registrar los dobles necesarios para cualquier nueva dependencia DI.
2. **Los 5 pasos exactos de `.github/workflows/ci-cd.yml`:**
   - `dotnet restore <sln> --locked-mode`
   - `dotnet build <sln> --no-restore --configuration Release --warnaserror`
   - `dotnet format <sln> --verify-no-changes --no-restore --verbosity minimal`
   - `dotnet test <sln> --no-build --no-restore --configuration Release --filter "FullyQualifiedName!~IntegrationTests"`
   - `dotnet test <IntegrationTests.csproj> --no-build --no-restore --configuration Release`
3. Ejecutar `git diff --check` y `openspec validate <cambio> --strict`.
4. **Pausa para cambio de modelo (salvo que el usuario haya pedido `"implementa y audita seguido"`):** reportar conteos exactos de pruebas y fábricas auditadas, y avisar que puede cambiar al modelo revisor antes de decir `"audita"`.

---

## Fase 3 — Auditoría Anti-Alucinaciones y Cierre

### 1. Auditoría crítica (línea por línea)
Revisar `git status`, `git diff` y todos los archivos nuevos/modificados contrastando la implementación real contra la HU, el PRD, el DDD y `spec.md`, buscando específicamente:
- **Alucinaciones:** métodos, endpoints, campos de base de datos, migraciones o dependencias inventadas que no estaban en la HU, `spec.md` ni `design.md`, o cambios fuera del alcance del microservicio.
- **Contradicciones:** reglas de negocio, validaciones, códigos HTTP o códigos de error que difieran de lo especificado.
- **Omisiones:** criterios de aceptación o casos borde (*edge cases*) que quedaron sin cubrir o sin pruebas reales.
- **Checks técnicos de Ascenso:**
  - Cero `DateTimeOffset.UtcNow`, `DateTime.UtcNow`, `DateTime.Now`, `TODO`, `FIXME` o `NotImplementedException`.
  - Orden transaccional seguro (persistir en BD dentro de la transacción antes de mutar servicios externos como Keycloak).
  - Diff incremental en colecciones EF Core (evitar `Clear()` + recrear instancias rastreadas con la misma PK).
  - **Impacto transversal en agregados existentes:** si la HU agrega o modifica historial, trazabilidad, eventos transversales o invariantes globales en un agregado existente, auditar todos los métodos previos que muten `Estado` o el campo relacionado (ej. introduciendo una **máquina de estados declarativa `MaquinaEstados<Agregado>` + un único método privado `TransicionarEstado(...)`** protegido con una prueba de arquitectura que prohíba asignaciones directas a `Estado`) y revisar aserciones obsoletas en pruebas anteriores.
  - Preservación de atributos y roles técnicos nativos en Keycloak (`default-roles-*`, `offline_access`, `uma_authorization`).
  - Seguridad PBAC (sin roles quemados en `[Authorize]`) y verificación 2FA cuando aplique.
- **Auditoría End-to-End de Casos de Uso (Integridad Funcional):** recorrer cada comando y consulta tocado o adyacente verificando 6 ejes obligatorios:
  1. **Transiciones de estado seguras y centralizadas:** todo cambio de estado pasa por la máquina de estados / `TransicionarEstado(...)`; respaldarlo con una prueba de arquitectura que impida asignaciones directas a `Estado =` fuera del constructor y del método centralizado.
  2. **Consistencia de registros derivados e historial (incluidos estados intermedios/reabiertos):** comprobar que cada mutación actualice coherentemente tablas de historial, causas/justificaciones, banderas de congelamiento y contadores en DTOs de resumen/bandeja (ej. una prórroga reabierta y vigente no debe seguir contándose como plazo vencido).
  3. **Simetría de eventos de dominio y auditoría:** si una transición hacia un estado destino (ej. `EN_EVALUACION`, `PUBLICADA`, `APROBADA`) emite un evento de integración por un camino, verificar que **todos los demás caminos** que alcanzan ese mismo estado también lo emitan y publiquen.
  4. **Límites temporales y de negocio validados en backend (`422`):** toda cota heredada de una entidad padre (fechas límite de convocatoria, cupos del programa, periodo vigente) debe validarse en el handler/dominio, nunca confiarse solo al frontend.
  5. **Simetría de seguridad y alcance entre endpoints hermanos:** revisar todos los endpoints del controlador afectado para confirmar que PBAC, alcance de datos (`programa_ids`, titularidad), conflicto de interés, concurrencia optimista (`version`/`409`) y 2FA se apliquen de forma uniforme en lecturas y escrituras relacionadas.
  6. **Pruebas de escenario real encadenado:** además de reglas aisladas, verificar pruebas de ciclo de vida completo (incluyendo doble ejecución / reintentos en el estado resultante, estados reabiertos y rechazos `403` fuera de alcance).
- **Auditoría contra el estándar de pruebas (`docs/est_ndar_de_testing_net_ddd_hexagonal .md`):**
  - Respeto estricto a la pirámide (Dominio puro en memoria por la raíz del agregado, Aplicación con Fakes/Stubs entrantes sin `Verify` en consultas y Spies solo en comandos salientes, Infraestructura/API contra BD real/WireMock/bus).
  - Una sola regla por prueba con nomenclatura descriptiva (`Metodo_Escenario_ResultadoEsperado` o `Debe_..._Cuando_...`), sin `if`/`for`/`try/catch` ni estado `static` mutable compartido.
  - Cobertura explícita de valores límite exactos (antes del borde, **en el borde exacto** y pasando el borde) y de **prioridad entre reglas** cuando se violan varias a la vez.
  - **Prueba transversal de ciclo de vida / invariantes en `Domain.Tests`:** cuando un agregado maneje máquina de estados o historial auditable, verificar que exista al menos una prueba que recorra las transiciones principales validando continuidad del historial (`EstadoAnterior == EstadoNuevo` previo), coincidencia con el `Estado` final y actualización de `Version` / `FechaUltimaModificacion`.
  - Aserciones con valores literales fijos (sin recalcular fórmulas como `.AddMinutes(...)` en el `Assert`) y validación de excepciones por tipo/código HTTP o de dominio (nunca por texto literal del mensaje).

### 2. Resolución de hallazgos
- Si se encuentran discrepancias o bugs de robustez:
  1. Agregar una sección `## Correcciones de Auditoría` al final de `tasks.md` listando cada hallazgo.
  2. Aplicar las correcciones, reforzar pruebas si aplica y marcar `[x]` en `tasks.md`.
  3. Re-ejecutar los 5 pasos exactos de CI hasta confirmar 0 errores, 0 advertencias y 100% de pruebas en verde.

### 3. Propuesta de cierre y ejecución tras aprobación
1. Presentar el reporte final de auditoría, fábricas revisadas, conteo exacto de pruebas y **proponer el mensaje de commit** (título + viñetas detalladas). **Esperar aprobación antes de commitear.**
2. Tras la aprobación del usuario:
   - Crear bitácora `openspec/changes/<cambio>/log-YYYY-MM-DD-<cambio>.md`.
   - Actualizar `openspec/roadmaps/por_integrante.md` y `openspec/roadmaps/por_microservicio.md`.
   - Ejecutar `openspec archive <cambio> --yes`.
   - Ejecutar `git add -A`, `git commit -F <temp-utf8-no-bom>` y `git push -u origin <rama>`.
   - Entregar el enlace de Pull Request apuntando siempre a `develop`:
     `https://github.com/GerhardGDCO05/Ascenso/compare/develop...<rama>?expand=1`
