## ADDED Requirements

### Requirement: Buscador con Autocompletado en Vivo del Sistema de Diseño
El sistema SHALL proveer un buscador reutilizable de campo único con lista desplegable flotante que se abre al enfocar o escribir, filtra en vivo las opciones disponibles, soporta navegación por teclado, ofrece un botón para limpiar y se cierra al hacer clic fuera, sin incorporar paquetes de interfaz externos.

#### Scenario: Apertura, filtrado y selección con ratón
- **GIVEN** un buscador con opciones disponibles y el campo vacío
- **WHEN** el usuario enfoca el campo y luego escribe parte del nombre o del código de una opción
- **THEN** la lista flotante se abre mostrando las opciones y se reduce en vivo a las coincidencias sin distinguir mayúsculas ni tildes
- **AND** al elegir una opción con el ratón, el campo muestra su nombre legible, la lista se cierra y el valor elegido queda disponible para el formulario.

#### Scenario: Navegación y cierre por teclado
- **GIVEN** la lista desplegable abierta con varias coincidencias
- **WHEN** el usuario pulsa `ArrowDown` o `ArrowUp`, luego `Enter`, o pulsa `Escape`
- **THEN** la opción resaltada cambia con cada flecha, `Enter` elige la opción resaltada sin enviar el formulario contenedor, y `Escape` cierra la lista conservando el texto escrito
- **AND** el campo expone roles y atributos de accesibilidad de lista desplegable con opción activa anunciada.

#### Scenario: Limpieza, clic fuera y estados vacíos o de carga
- **GIVEN** un buscador con una opción elegida o texto escrito
- **WHEN** el usuario pulsa el botón de limpiar, hace clic fuera del componente, o no existen coincidencias, o las opciones aún se están cargando
- **THEN** limpiar borra la selección y el texto y devuelve el foco al campo, hacer clic fuera cierra la lista, y la lista muestra un mensaje breve de "Sin coincidencias" o "Buscando…" según el caso.

### Requirement: Topbar de Escritorio sin Recorte con Menú Más
El sistema SHALL mostrar en la barra superior de escritorio todos los ítems de navegación a los que el usuario tiene acceso, agrupando los que no caben en un menú desplegable **Más** accesible por teclado y ratón, en lugar de ocultarlos por desbordamiento.

#### Scenario: Usuario con muchos permisos ve todos los módulos
- **GIVEN** un usuario interno con permisos suficientes para ver todos los módulos del portal (por ejemplo un Coordinador con 12 permisos) en un viewport de escritorio
- **WHEN** la suma de los ítems excede el ancho disponible
- **THEN** los ítems que no caben se agrupan bajo el menú **Más**, ningún ítem queda recortado en silencio y el ítem activo permanece visible o resaltado dentro del menú.

#### Scenario: Interacción accesible con el menú Más
- **GIVEN** el menú **Más** cerrado en el Topbar de escritorio
- **WHEN** el usuario lo abre con clic, `Enter` o `Espacio`, navega entre sus ítems con el teclado, elige uno, pulsa `Escape` o hace clic fuera
- **THEN** el menú expone su estado expandido a tecnologías de apoyo, se cierra al navegar, al pulsar `Escape` o al hacer clic fuera, y devuelve el foco al botón **Más** cuando se cierra con `Escape`.

#### Scenario: Sin regresiones en móvil ni en el portal del Postulante
- **GIVEN** un viewport móvil o un usuario con sesión exclusiva de Postulante
- **WHEN** se renderiza el Topbar
- **THEN** se conservan el menú móvil colapsable existente, las rutas y etiquetas actuales y la navegación propia del portal del Postulante sin mostrar el menú **Más**.

### Requirement: Visibilidad de Evaluación y Comité según Permisos del Usuario
El sistema SHALL mostrar el ítem **Evaluación y Comité** en el Topbar únicamente a usuarios cuyos permisos incluyan alguno de los permisos del módulo (`rubricas:gestionar`, `comites:gestionar`, `asignaciones:autorizar_excepcion`, `evaluaciones:calificar`, `conflictos_interes:gestionar`) cuando la sesión declara permisos.

#### Scenario: Usuario interno sin permisos de evaluación
- **GIVEN** un usuario interno autenticado con permisos distintos a los del módulo de evaluación
- **WHEN** se renderiza el Topbar
- **THEN** el ítem **Evaluación y Comité** no se muestra ni en el menú de escritorio ni en el móvil, sin afectar los demás ítems.

#### Scenario: Usuario con al menos un permiso del módulo
- **GIVEN** un usuario con alguno de los cinco permisos del módulo
- **WHEN** selecciona **Evaluación y Comité**
- **THEN** el enlace resuelve a la primera pantalla permitida (`/rubricas`, `/comites`, `/evaluaciones` o `/conflictos-interes`) y el ítem se marca como activo en cualquiera de las cuatro rutas.

#### Scenario: Sesión sin permisos declarados
- **GIVEN** una sesión cuyo arreglo de permisos está vacío
- **WHEN** se renderiza el Topbar
- **THEN** se conserva el comportamiento actual para no ocultar módulos por una sesión incompleta, y la protección de rutas sigue a cargo del middleware y de cada pantalla.
