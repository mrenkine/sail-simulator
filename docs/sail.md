# **Proyecto sail — Documento de Diseño (GDD)**

Documento vivo de especificación técnica y de diseño. Este archivo centraliza la evolución continua del proyecto sin control de versiones disperso.

# **1\. Visión General y Plataforma**

* **Objetivo:** Simulador de navegación a vela de alto realismo, enfocado en la fidelidad física, hidrodinámica y aerodinámica rigurosa del comportamiento de las embarcaciones.  
* **Plataforma destino:** Xbox (mediante Modo Desarrollador ejecutando paquete UWP), con desarrollo en portátil Linux y compilación/empaquetado UWP automatizado en la nube mediante GitHub Actions (windows-latest).  
* **Estado actual:** En desarrollo. Los hitos 0 a 4 están en el juego; del hito 5 faltan las pruebas largas en consola (ver Sección 4.2).

# **2\. Requisitos Iniciales Confirmados**

* **Selección de veleros:**  
  * Catálogo de embarcaciones configurables individualmente.  
  * Modelado fiel de especificaciones técnicas: diagramas de polares de velocidad, dimensiones, desplazamiento, calado, configuración de quilla/timón y tipo de aparejo.  
* **Gestión de velas y equipamiento:**  
  * La configuración y selección del velamen y equipamiento se realiza previamente en puerto (pre-navegación), antes de zarpar, y no a bordo durante la travesía.  
  * En navegación: arriado/izado de las velas embarcadas, sistema de trimado dinámico y toma de rizos progresivos según las condiciones meteorológicas.  
  * **Equipamiento seleccionable en puerto (Confirmado):** Mayor (con 1, 2 y 3 rizos), foque, génova, gennaker/spinnaker, tormentín, motor intraborda y ancla.  
* **Escenarios y Ubicaciones:**  
  * **Zona inicial (MVP):** Port de Torredembarra y puertos cercanos de la zona (Costa Daurada / Tarragona).  
  * **Puerto:** Pantalanes, muelles, espigones, calles y edificios reales, con barcos amarrados. Los espigones resguardan del oleaje.  
  * **Atraque:** Se sale amarrado y con las velas abajo, se sueltan amarras y se puede volver a amarrar. Los pantalanes, los otros barcos y la costa detienen el casco.  
  * **Cartografía y batimetría:** Cartografía náutica real con profundidad/batimetría para control de calado, balizamiento (boyas, faros) y línea de costa fiel al mapa real. No se requiere actualización en tiempo real de la batimetría inicialmente; los datos de profundidad de canales y modificaciones se podrán actualizar en una fase posterior mediante un mecanismo de actualización dedicado.  
* **Meteorología y Entorno:**  
  * **Modo tiempo real:** Consulta e integración de condiciones meteorológicas reales del enclave geográfico seleccionado (intensidad y dirección del viento, estado de la mar/olas, visibilidad, nubosidad y ciclo horario local).  
  * **Modo manual / forzado:** Herramienta de anulación de parámetros ambientales para definir libremente viento, estado del mar, oleaje, precipitaciones y franja horaria.  
  * **Rachas y roles:** El viento sube hasta la racha prevista, afloja y rola unos grados.  
  * **Barcos reales:** Los que navegan de verdad por la zona según sus señales AIS (aisstream.io), con su nombre al pasar cerca y en la carta. Necesita una clave gratuita de cada jugador.
  * **Bitácora:** Cada salida, de soltar amarras a volver a amarrar, con sus millas a vela y a motor. Se guarda en la consola y se abre desde el menú de puerto.  
  * **Piloto automático:** Mantiene el rumbo o el ángulo al viento aparente. Se apaga al girar la rueda, fondear o amarrar, y avisa si no puede mantener el rumbo.  
  * **Exceso de vela:** Con demasiada vela para el viento el barco escora de más y se frena, y el HUD aconseja tomar un rizo. Rizado a tiempo, mantiene su velocidad.
  * **Mar:** Mar de fondo cruzada con olas cortas de viento, borreguillos, estela y nubes que se mueven.  
  * **Tripulación y cabos:** El capitán lleva el timón y el motor y da las órdenes; el tripulante contesta y va al cabo que se maniobra: escotas, drizas, enrollador o ancla. Con el piloto automático, el capitán se sienta y vigila.  
  * **Día y noche:** Sol, crepúsculo, luna y estrellas según la hora, que avanza al navegar: parada, en tiempo real, o una hora cada cinco minutos (por defecto) o cada minuto. El barco lleva encendidas sus luces de navegación (o la de fondeo) entre la puesta y la salida del sol.  
* **Catálogo inicial y físicas (Confirmado):**  
  * **Tipo de embarcación inicial (MVP):** Velero monocasco.  
  * **Realismo físico:** Simulación completa de todas las variables físicas (diagramas de polares de velocidad, escora, deriva, viento aparente vs. viento real, riesgo de trasluchada involuntaria y calado).  
  * **Primer velero monocasco (MVP):** Crucero de \~34 pies / \~10,3 m (ej. Beneteau Oceanis 34.1 o similar estándar del Mediterráneo, apto para titulación PER, con desplazamiento, calado y polares reales).  
* **Controles y Cámaras (Confirmado):**  
  * **Cámara principal:** Tercera persona.  
  * **Controles con mando Xbox:** Control directo y manual asignando botones dedicados a cada elemento de maniobra (ej. escota, driza, etc.).  
  * **Mapeo base del mando Xbox (Confirmado):**  
    * **Stick izquierdo:** Gira la rueda del timón (babor / estribor). Se queda donde se deja; pulsando el stick vuelve a la vía.  
    * **Vista (View):** Hace firme la vela activa donde está, también contra el viento, o la suelta.  
    * **Stick derecho:** Cámara orbital en tercera persona. Pulsándolo, piloto automático: a rumbo, a viento aparente o apagado. Al girar la rueda se toma el mando.  
    * **Gatillos (LT / RT):** Cazar / lascar la escota activa (mayor o proa). Manteniendo LT más allá del centro, la vela se acuartela a barlovento; al soltar, el viento la devuelve a sotavento (en popa se queda, a orejas de burro). Con el motor seleccionado: menos / más gas, con parada en punto muerto.  
    * **LB / RB:** Cambiar qué escota o maniobra estás controlando (velas a bordo y, con el motor en marcha, el gas).  
    * **Cruceta (D-Pad):** Izado/arriado de drizas, o desenrollar/enrollar la génova (arriba/abajo) y toma de rizos (izq./der.).  
    * **Menú (Menu):** Amarra el barco al pantalán que tiene al costado, o suelta amarras.
    * **Botones (A/B/X/Y):** Motor auxiliar, ancla, alternar vista/zoom y menú de meteo/puerto.  
* **Modos de Juego (Confirmado):**  
  * **Modo principal:** Navegación libre.  
  * **Pruebas de condiciones:** Aprovechar el modo manual/forzado de meteorología para probar libremente escenarios específicos como tormentas, rachas fuertes o distintas condiciones de mar sin necesidad de modos de regata o misiones rígidas.  
* **Idiomas (Confirmado):** Español e inglés, seleccionables en el menú de puerto, con terminología náutica propia en cada idioma (cazar/lascar, tomar/largar rizos, fondear/garrear, abatimiento).  
* **Arquitectura Técnica (Confirmado):**  
  * **Motor gráfico:** Unity (C\#), plan gratuito Unity Personal, con compilación a paquete UWP para Xbox (Modo Desarrollador).  
  * **Fuentes de datos meteorológicos (Confirmado):** API marina gratuita Open-Meteo (sin registro) para viento, rachas, altura/periodo de ola, nubosidad y hora, con caché local para uso offline o congelar una meteo real concreta; arquitectura abstracta preparada para integrar Copernicus o NOAA en el futuro.  
  * **Formato de cartografía y batimetría local (Confirmado):** Datos de Port de Torredembarra y alrededores almacenados en archivos locales editables (GeoJSON/JSON o malla de profundidades) para permitir actualizar fácilmente calados de canales y bocanas en fases posteriores.  
  * **Entorno de desarrollo y CI/CD (Confirmado):** Desarrollo nativo en Unity bajo Linux, repositorio en GitHub y flujos de GitHub Actions (windows-latest) para compilar y generar automáticamente el paquete .msix/.appx UWP listo para instalar en Xbox Dev Mode desde el navegador.

# **3\. Estado de Decisiones (Bloques 1, 2 y 3 Completados)**

Las decisiones de diseño correspondientes a los Bloques 1, 2 y 3 se encuentran completadas y confirmadas. La tabla recoge esos acuerdos; el desarrollo sigue la hoja de ruta de la Sección 4.

| Área de Decisión | Alternativas / Enfoque en Evaluación | Puntos Críticos a Resolver |
| :---- | :---- | :---- |
| **Motor Gráfico** | Definido: Unity (C\#) — Plan gratuito Unity Personal, exportación nativa UWP para Xbox Dev Mode (ver Sección 2\) | Soporte de renderizado de agua realista, facilidad de exportación UWP para Xbox Dev Mode, soporte de cálculo físico multihilo. |
| **Realismo Físico y Controles** | Definido: Tercera persona y control manual por botón (escota, driza, etc.) en mando Xbox (ver Sección 2\) | Complejidad de control sin teclado; ergonomía en mandos; definición de cámaras (1ª persona en cubierta, 3ª persona orbital, cenital de apoyo). |
| **Catálogo Inicial (MVP)** | Definido: Velero monocasco con todas las variables físicas reales (ver Sección 2\) | Balance entre representatividad y coste de modelado físico individual para el prototipo inicial. |
| **Entornos y Cartografía** | Definido: Port de Torredembarra y alrededores con cartografía y batimetría almacenadas en archivos locales editables (GeoJSON/JSON o malla de profundidades) para facilitar actualizaciones posteriores de calados y canales (ver Sección 2\) | Rendimiento en consola, fuentes de datos batimétricos libres y escala de las áreas navegables. |
| **Fuentes de Datos Meteorológicos** | Definido: Open-Meteo con caché local offline y capa abstracta para Copernicus/NOAA (ver Sección 2\) | Costes por peticiones, refresco de datos marinos en tiempo real y comportamiento ante falta de conectividad (offline). |
| **Modos de Juego / Objetivos** | Definido: Navegación libre combinada con ajuste manual de condiciones para probar tormentas y otros escenarios (ver Sección 2\) | Definición del bucle principal de experiencia y alcance funcional requerido para el MVP. |

# **4\. Hoja de Ruta del MVP y Arquitectura Técnica en Unity**

## **4.1 Arquitectura de Módulos (C\# en Unity)**

* **Core / PhysicsEngine:** Cálculo de viento real vs. aparente, polares de velocidad (interpolación bilineal), escora, deriva, flotabilidad básica y riesgo de trasluchada involuntaria.  
* **Boat & Rigging:** Modelo del crucero monocasco (\~34 pies), gestión de velamen embarcado en puerto, izado/arriado de drizas, trimado dinámico de escotas y toma de rizos (1, 2 y 3).  
* **Input & Camera:** Integración con Unity Input System para mando de Xbox (timón en stick izquierdo, cámara orbital en stick derecho, gatillos para escota activa, LB/RB para selector, cruceta para drizas/rizos, A/B/X/Y para motor, ancla, vista y menú).  
* **Environment & Weather:** Integración con Open-Meteo Marine API, sistema de caché local offline y panel de anulación manual (viento, rachas, ola, nubosidad, hora) para pruebas de condiciones extremas.  
* **World & Bathymetry:** Cargador de datos locales editables (GeoJSON/JSON o malla de profundidades) para Port de Torredembarra y alrededores, balizamiento y control de calado.  
* **UI & HUD:** Instrumentación básica en pantalla (rumbo, velocidad SOG/STW, viento real/aparente, escora, ángulo del timón, piloto automático, hora, sonda/calado, estado de velas/rizos), carta con los barcos reales, bocadillos de la tripulación y menú pre-navegación en puerto.

## **4.2 Hoja de Ruta por Hitos (MVP)**

* **Hito 0 — Entorno y Pipeline a Xbox:** Configurar Unity (plan Personal) en Linux, crear repositorio en GitHub con los workflows de GitHub Actions para compilar UWP en windows-latest, y probar el despliegue de un paquete .msix vacío en Xbox Dev Mode.  
* **Hito 1 — Prototipo de Físicas y Agua:** Escena base en Unity con agua/oleaje sencillo, el casco de \~34 pies flotando, motor auxiliar y respuesta básica al viento (polares, escora y deriva) usando el mando de Xbox.  
* **Hito 2 — Gestión de Velas y Menú de Puerto:** Pantalla previa para elegir velas y equipamiento (mayor con 1/2/3 rizos, foque, génova, gennaker/spinnaker, tormentín, motor y ancla), más control manual de drizas, escotas y rizos en navegación.  
* **Hito 3 — Escenario Port de Torredembarra:** Importar línea de costa, bocana, boyas/faros y malla de batimetría local editable para validar el control de calado y navegación libre en la zona.  
* **Hito 4 — Meteorología Real y Modo Manual:** Conectar Open-Meteo con caché local offline e implementar el panel para forzar tormentas, rachas fuertes, altura de ola y hora del día.  
* **Hito 5 — Pulido y Validación en Xbox:** Ajustes de ergonomía del mando, HUD definitivo, optimización de rendimiento y compilación UWP final para pruebas largas en consola.