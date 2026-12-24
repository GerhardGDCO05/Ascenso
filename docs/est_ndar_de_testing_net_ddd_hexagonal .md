# Estándar de Pruebas (.NET + DDD + Arquitectura Hexagonal)

Guía de referencia para diseñar, escribir y ejecutar pruebas automatizadas con `dotnet test` en los microservicios .NET del proyecto.

## 1. Pirámide y separación por pieza

* **Dominio (Value Objects, Entidades, Agregados por su raíz, Servicios de dominio y Eventos de dominio):** pruebas unitarias puras en memoria, sin base de datos, sin red ni infraestructura.

* **Casos de uso (`Application`):** pruebas unitarias usando dobles de los puertos (repositorios en memoria, stubs/espías de clientes externos y reloj fijo), sin tocar red ni base de datos.

* **Repositorios / Adaptadores (`Infrastructure`):** pruebas de integración contra la base de datos real (compartiendo el mismo contrato que el doble en memoria).

* **Sistema / E2E:** pocas pruebas, enfocadas solo en los caminos críticos completos.

## 2. El tiempo como dependencia inyectable

* Nunca usar `DateTime.UtcNow` ni `DateTimeOffset.UtcNow` directamente dentro del dominio o de los casos de uso.

* Recibir la hora mediante un puerto de reloj (por ejemplo, `IReloj` o `TimeProvider` de .NET) para poder inyectar un reloj fijo en las pruebas y validar bordes exactos (como `23:59:59 UTC-4` frente a `00:00:00` del día siguiente).

## 3. Diseño de casos, estilo y ejecución en .NET

* **Framework y ejecución:** Respetar el framework de pruebas que ya esté instalado en el `.csproj` del repositorio (xUnit, NUnit o MSTest) y verificar siempre que toda la suite pase ejecutando `dotnet test`.

* Seguir el patrón **AAA** (*Arrange, Act, Assert*).

* **Una sola regla por prueba:** Cada test debe validar un único comportamiento; nunca mezclar dos reglas en un mismo método de prueba.

* **Nomenclatura que documenta:** Usar el formato `Metodo_Escenario_ResultadoEsperado` (por ejemplo, `IniciarBorrador_ConBecaTotalActiva_LanzaDobleBeneficioException`). Prohibido usar nombres genéricos como `Test1`, `PruebaValidacion` o `Funciona`.

* Aplicar **particiones de equivalencia y valores límite**: probar justo antes del borde, en el borde y pasando el borde.

* Usar pruebas parametrizadas cuando una misma regla tenga múltiples casos (por ejemplo, `[Theory]`/`[InlineData]` en xUnit, `[TestCase]` en NUnit o `[DataRow]` en MSTest).

* En agregados, probar siempre a través de la **raíz del agregado** (nunca tocando colecciones internas) y verificar que se publiquen los eventos de dominio esperados con sus datos.

* Cada regla de negocio y cada excepción esperada debe tener su prueba dedicada, incluyendo la prioridad entre reglas cuando se violan varias a la vez.

## 4. Comportamiento observable y uso correcto de Dobles

* **Verificar el *qué* (observable), nunca el *cómo* (implementación):** Priorizar las aserciones en este orden: **1) Salida devuelta**, **2) Estado resultante** (en el agregado o repositorio en memoria), y **3) Comunicación externa**. No verificar el orden ni la cantidad de llamadas internas a consultas de repositorio.

* **Regla de oro de los Dobles ("Stub para lo que entra, Mock/Spy para lo que sale"):**

  * **Consultas entrantes (Stub / Fake):** Para puertos de lectura (`IReloj`, clientes HTTP de consulta, `ObtenerPorId`), usar stubs o fakes que devuelvan datos configurados. **Nunca** hacer `Verify` sobre una consulta.

  * **Comandos salientes (Spy / Mock):** Usar spies o mocks únicamente para efectos secundarios hacia afuera (envío de notificaciones, correos o publicación de eventos externos).

  * **Repositorios propios (Fake):** En pruebas de casos de uso, usar un repositorio en memoria (`Fake`) en lugar de mockear el repositorio; el repositorio real se valida en pruebas de integración.

> **[REVISAR / NUEVO] Uso de librerías de dobles (`Moq` / `NSubstitute`) vs. dobles manuales:**
> * **Consistencia con el repo:** Revisar primero el `.csproj` del proyecto de pruebas. Si ya usa `Moq` o `NSubstitute`, reutilizar esa misma librería para generar *stubs*, *dummies* y *spies* de puertos externos (clientes HTTP, notificadores) sin mezclar dos librerías ni instalar paquetes extra si no existen. Si no hay librería instalada, escribir dobles manuales ligeros.
> * **La librería no cambia el rol del doble:** Aunque `Mock<T>` o `Substitute.For<T>()` puedan generar cualquier tipo de doble, respetar siempre su papel: usar `.Setup()`/`.Returns()` solo para configurar consultas entrantes (sin `.Verify()`/`.Received()`), preferir un `Fake` en memoria real para repositorios propios, y reservar `.Verify()`/`.Received()` exclusivamente para comandos o efectos salientes.

## 5. Mantenibilidad y prevención de pruebas frágiles

* **Cero lógica ni fórmulas en el test:** No usar `if`, `for` ni `try/catch` dentro de las pruebas. El resultado esperado en el `Assert` debe escribirse como un **valor literal fijo** (sin recalcular la misma fórmula del código de producción).

* **Datos aislados por prueba:** Prohibido compartir estado mutable (`static`) entre tests; cada prueba crea sus propios datos para no depender del orden de ejecución.

* **Preparación encapsulada:** Centralizar la creación de entidades de prueba en métodos fábrica privados con nombres expresivos (por ejemplo, `CrearConvocatoriaPublicada(...)`) que reciban como parámetro solo el dato relevante para ese caso.

* **Validar excepciones por tipo, no por texto:** Verificar el tipo de excepción o código de error de dominio, nunca el texto literal del mensaje.

## 6. Qué evitar (MAL) vs. Qué hacer (BIEN)

### Tiempo acoplado

* **MAL:** Llamar a `DateTime.UtcNow` / `DateTimeOffset.UtcNow` dentro del dominio o caso de uso (hace que los tests no sean deterministas).

* **BIEN:** Inyectar un puerto de reloj (`IReloj` / `TimeProvider`) y usar un reloj fijo en las pruebas.

### Probar detalles internos (pruebas frágiles)

* **MAL:** Verificar con mocks cuántas veces o en qué orden se llamó a `ObtenerPorId` o a un cliente HTTP de consulta.

* **BIEN:** Usar un Stub/Fake para las consultas y verificar el resultado devuelto o el estado final guardado.

### Nombres genéricos y varias reglas juntas

* **MAL:** Llamar a una prueba `Test1` o validar dos excepciones distintas con `try/catch` dentro del mismo método.

* **BIEN:** Una regla por prueba con un nombre que cuente la especificación (`Metodo_Escenario_ResultadoEsperado`).

### Repetir la fórmula en el Assert o usar datos compartidos

* **MAL:** `Assert.Equal(hoy.AddDays(7), vence)` o usar un `private static readonly` mutable compartido entre varios tests.

* **BIEN:** Escribir el valor literal esperado (`new DateTime(2026, 11, 16)`) y crear datos limpios dentro de cada test mediante métodos fábrica.

### Probar solo el camino feliz

* **MAL:** Probar únicamente el caso normal (una fecha cualquiera en el medio o `0` elementos), lo que no detecta errores de operadores como `>=` vs `>`.

* **BIEN:** Probar particiones y bordes exactos (antes del límite, en el límite y pasando el límite; cambios de mes/año, años bisiestos y cierres `23:59:59` vs `00:00:00`).

### Romper el encapsulamiento del agregado

* **MAL:** Probar propiedades/getters uno por uno o manipular colecciones internas para armar el estado.

* **BIEN:** Probar comportamiento, cambios de estado e invariantes siempre a través de la raíz del agregado (incluyendo qué regla gana cuando se violan dos al mismo tiempo).

### Mezclar eventos de dominio con efectos secundarios

* **MAL:** Probar el envío de correos o llamadas externas dentro del test unitario del dominio.

* **BIEN:** Verificar únicamente que la raíz del agregado publicó el evento de dominio correcto con sus datos; el manejador o efecto secundario se prueba aparte.

### Obsesión por tipos primitivos

* **MAL:** Dejar reglas de negocio críticas sueltas sobre tipos primitivos (`decimal`, `string`) sin encapsular.

* **BIEN:** Usar Value Objects cuando haya invariantes y probar igualdad por valor, rechazo de valores inválidos e inmutabilidad.

### Evolución de agregados sin revisión transversal

* **MAL:** Conectar una nueva colección de trazabilidad (`HistorialEstados`), auditoría o invariante únicamente en los métodos de la HU actual, dejando métodos previos cambiando `Estado = ...` por su cuenta.

* **BIEN:** Centralizar toda transición de estado en un único método privado del agregado y revisar todos los métodos existentes que muten ese campo (actualizando también cualquier aserción antigua que haya quedado obsoleta).

---

## 7. Invariantes transversales y evolución de agregados

Cuando un agregado evoluciona a lo largo de varias Historias de Usuario, las pruebas por caso de uso aislado no bastan para detectar omisiones transversales (por ejemplo, una transición antigua que cambia `Estado` sin registrar historial). Para prevenirlo, se aplican estas tres reglas obligatorias:

1. **Transiciones centralizadas en el Agregado (Diseño DDD):** evitar asignar `Estado = ...` directamente en múltiples métodos públicos. Encapsular el cambio en un único método privado (por ejemplo, `TransicionarEstado(nuevoEstado, motivo, actorId, fecha)`) que actualice `Estado`, agregue la entrada al historial y actualice la auditoría (`Version` y `FechaUltimaModificacion`) en un solo lugar.
2. **Revisión de impacto transversal al introducir conceptos nuevos:** cada vez que una HU añada historial, auditoría, un evento de dominio transversal o una invariante global a un agregado existente:
   * Buscar todas las asignaciones previas relacionadas dentro del agregado (por ejemplo, `Estado =`).
   * Alinear esos métodos con la nueva regla transversal.
   * Revisar los tests existentes para reemplazar aserciones obsoletas (como esperar un historial vacío tras una transición que ahora sí debe registrarse).
3. **Prueba transversal de ciclo de vida completo en `Domain.Tests`:** por cada agregado con máquina de estados o historial auditable, mantener al menos una prueba que recorra su ciclo de vida paso a paso verificando que:
   * Cada transición incremente `HistorialEstados.Count` en `+1`.
   * La cadena de estados sea continua (`historial[i].EstadoAnterior == historial[i - 1].EstadoNuevo`).
   * El último `EstadoNuevo` coincida con el `Estado` actual del agregado.
   * Cada transición actualice `Version` y `FechaUltimaModificacion` de forma determinista.
