# Assets para el hito «estética» (personajes animados + efectos)

Fecha: 2026-11-25. Investigación solo web + lectura del repo. Nada descargado ni instalado.

## Punto de partida (verificado en el repo)
- Pipeline: **Built-in** (`GraphicsSettings.m_CustomRenderPipeline: {fileID: 0}`; sin URP/HDRP en `Packages/manifest.json`).
- Espacio de color: `m_ActiveColorSpace: 0` = **Gamma** (considerar pasar a Linear antes de iluminar en 3D).
- Sin glTFast en el manifest; sí `com.unity.modules.animation` y `particlesystem`.

## Veredicto de licencias
Todo lo recomendado es **CC0 1.0** (dominio público: uso comercial, juego publicado y vídeos monetizados, sin atribución). Excepción: **Mixamo** (no CC0, ver abajo).

## 1. Personajes y animaciones

| Pack | Licencia (fuente) | Formatos | Rig / retarget | Cubre (de lo que necesitamos) | Estilo | Tinte por asiento | Tamaño | Descarga oficial |
|---|---|---|---|---|---|---|---|---|
| **KayKit Adventurers 2.0** (Kay Lousberg) | CC0, comercial sin atribución ([página](https://kaylousberg.itch.io/kaykit-adventurers)) | FBX, glTF (+ .blend en Source de pago) | Rigged; diseñados para el pack de animaciones KayKit | Personajes: Knight, Barbarian, Rogue, Mage, Ranger (gratis). Animaciones: las del pack siguiente | Low-poly «toy», muy limpio | **Un material, atlas de gradiente 1024²** (se puede bajar a 128²). Tinte por color: complicado en el cuerpo; mejor aro/base/capa en color de asiento. Hay 3 texturas alternativas por personaje solo en Extra (7,95 $) | Free 12 MB | https://kaylousberg.itch.io/kaykit-adventurers |
| **KayKit Character Animations 1.1** | CC0 ([página](https://kaylousberg.itch.io/kaykit-character-animations)) | FBX, glTF | **Rig_Medium** (100+ clips) y **Rig_Large** (25+); 161 anims, 150+ en la versión gratis. «Funciona con todos los personajes KayKit»; otros humanoides vía retarget del motor | idle ✔, hit ✔, death ✔ (General); walk/run ✔ (Movement); melee ligero/pesado y **block** ✔ (Melee: 1 mano, 2 manos, desarmado, dual, bloqueo); **arco** ✔ y **hechizo** ✔ (Ranged); **beber ✘** (la propia página dice que comer/beber es futuro) | — | — | Free 14 MB | https://kaylousberg.itch.io/kaykit-character-animations |
| **KayKit Skeletons 1.1** | CC0 ([página](https://kaylousberg.itch.io/kaykit-skeletons)) | FBX, glTF | Mismo ecosistema; usa las anims KayKit (hay variantes «Skeleton» de idle/walk/hit/die) | 4 esqueletos gratis (8 tintes posibles de silueta distinta) | Igual | Igual (atlas) | Free 7,7 MB | https://kaylousberg.itch.io/kaykit-skeletons |
| **Quaternius Universal Animation Library (1)** | CC0 ([página](https://quaternius.com/packs/universalanimationlibrary.html)) | FBX, GLB, .blend (Source) | «Universal humanoid rig», pensado para retarget (Unity/Godot/Unreal) | Gratis: 45 anims; Pro (9,99 $): 120+ (locomoción, sprint, muerte, combate, armas de fuego, emotes). **No consta en la página** lista de arco/hechizo/bloqueo/beber | Es solo librería de animaciones, sin malla propia citada | Depende de la malla | Std 15 MB / Pro 41 MB | https://quaternius.com/packs/universalanimationlibrary.html |
| **Quaternius UAL 2** | CC0 ([itch](https://quaternius.itch.io/universal-animation-library-2)) | FBX/GLB/.blend | Igual rig universal | Gratis (42 anims): idles, **sword**, melee hook, knockback (≈hit), zombi, parkour. **Sin arco, hechizo, bloqueo, beber ni muerte nombrados** en la parte gratis | — | — | Std 17 MB | https://quaternius.itch.io/universal-animation-library-2 |
| **Kenney Mini Characters** | CC0 ([página](https://kenney.nl/assets/mini-characters)) | No indicados en la página | **No consta** rig ni lista de animaciones | No verificable | Muy simple | No verificado | No consta | https://kenney.nl/assets/mini-characters |
| **Mixamo** | **No CC0.** Adobe: uso royalty-free en juegos comerciales; restricción principal: **no redistribuir los ficheros** (DLC, tiendas de assets). Fuentes: [FAQ oficial](https://helpx.adobe.com/creative-cloud/faq/mixamo-faq.html) y [copia en foro Adobe](https://community.adobe.com/t5/mixamo-discussions/mixamo-faq-licensing-royalties-ownership-eula-and-tos/td-p/13234775) (no pude abrir la FAQ viva; el detalle sale de la copia del foro) | FBX | Rig humanoide estándar Mixamo (retarget fácil) | Catálogo enorme: casi todo, incluida «drink» | Realista, no low-poly | Texturas propias | — | https://www.mixamo.com (requiere cuenta Adobe) |
| Synty free samples | **No verificado** (no abrí su EULA; Synty usa licencia propia no CC0) | — | — | — | — | — | — | Descartado por no ser CC0 y no poder comprobarlo |

Notas:
- «Walk/run, hit, death, block, bow, spell» aparecen por **categoría** en la página de KayKit; los nombres exactos de clip no figuran en la web, hay que verlos al descargar.
- Mixamo con el repo: el proyecto vive en git; si el repo es público, subir FBX de Mixamo sería «redistribuir». Riesgo real; por eso no lo recomiendo como base.

## 2. Escenario y efectos

| Pack | Licencia | Contenido | Formatos | Tamaño | URL |
|---|---|---|---|---|---|
| **KayKit Dungeon Remastered 1.1** | CC0 ([página](https://kaylousberg.itch.io/kaykit-dungeon-remastered)) | ~200 piezas gratis: muros, suelos, escaleras, puertas, props (cofres, barriles, mesas); mismo atlas 1024² | FBX (incl. versión ajustada a Unity), glTF, OBJ | Free 31 MB | https://kaylousberg.itch.io/kaykit-dungeon-remastered |
| **KayKit Medieval Hexagon** | CC0 ([página](https://kaylousberg.itch.io/kaykit-medieval-hexagon)) | 200+ modelos hexagonales (no encajan en cuadrícula cuadrada; útil solo como decoración) | FBX, glTF, OBJ | Free 33 MB | https://kaylousberg.itch.io/kaykit-medieval-hexagon |
| **Kenney Particle Pack** | CC0 ([página](https://kenney.nl/assets/particle-pack)) | ~80 sprites 512² (chispas, humo, fuego, estrellas...) para el Particle System de Unity. **Sprites, no prefabs** | Formato no indicado en la página | No consta | https://kenney.nl/assets/particle-pack |
| Polygonal Low-Poly Particle Pack (Asset Store) | **Unity Asset Store EULA, no CC0** ([listado](https://assetstore.unity.com/packages/vfx/particles/polygonal-s-low-poly-particle-pack-118355)) | 90 prefabs; no vi bola de fuego ni curación | Prefabs | — | Solo si se acepta la EULA de la Store |

Hueco: **no encontré** un pack CC0 con prefabs listos de bola de fuego / flecha / curación / quemado para Unity. Hay que montar los efectos con Particle System + sprites Kenney + mallas simples (flecha = prop de KayKit).

## 3. Notas de importación Unity 6 (Built-in)
- **FBX**: nativo, sin paquetes. Usar FBX y evitar glTF reduce riesgo.
- **glTF**: requiere **glTFast** (`com.unity.cloud.gltfast`). Su doc ([manual](https://docs.unity3d.com/Packages/com.unity.cloud.gltfast@6.0/manual/index.html)) dice que funciona con Built-in, pero la importación en Editor con materiales Standard de Built-in figura como «no soportada aún». Otra razón para FBX.
- **Humanoid**: en el importador de cada FBX, *Animation Type = Humanoid*, *Avatar = Create From This Model*; en los clips, *Copy From Other Avatar* con el avatar del personaje para compartir animaciones. Rig_Medium vs Rig_Large son esqueletos distintos: no mezclar sin retarget (Humanoid lo resuelve si ambos mapean limpio). No verificado: que Adventurers use Rig_Medium (la página lo implica, confirmar al importar).
- **Atlas de gradiente**: filtro *Point* o bajar a 128² puede dar bandas limpias; si se tiñe por MaterialPropertyBlock con `_Color` se multiplica todo el atlas (piel incluida). Opciones: (a) tintar solo un elemento (anillo/base bajo el personaje, banner), (b) shader pequeño con máscara, (c) texturas alternativas (Extra). Para 8 colores fijos, (a) es lo más barato y se ve bien en vídeo 16:9.
- Espacio de color Gamma ahora; cambiar a Linear afectará a los colores de asiento y HUD.
- Clips: marcar *Loop Time* en idle/walk/run; ataques one-shot con Animator + transiciones por trigger; sin root motion.

## Recomendación: combo KayKit (+ Kenney para VFX)
1. **Personajes**: KayKit Adventurers (+ Skeletons como enemigos/variación) con **KayKit Character Animations** (CC0, Rig_Medium, mismo autor = retarget garantizado).
2. **Escenario**: KayKit Dungeon Remastered (mismo atlas y estilo) para suelo, muros y props.
3. **Efectos**: Kenney Particle Pack (CC0) + Particle System propio.

Razones: todo CC0 (cero riesgo en vídeos monetizados y juego publicado), una sola estética, un solo atlas, FBX nativo en Built-in, y las animaciones cubren 8 de 9 necesidades (idle, walk/run, melee ligero y pesado, block, arco, hechizo, hit, muerte).

Lo que NO cubre:
- **Beber/curar**: no hay clip. Alternativa: reusar una anim «interact»/«cheer» del General/Simulation, o animación propia mínima + VFX de curación.
- **Prefabs de VFX listos**: hay que construirlos (trabajo de hito).
- **Tinte por asiento**: no es trivial con atlas único (ver arriba); hay que decidir entre anillo/base o shader.
- Solo 5 clases de personaje gratis (8 jugadores repiten modelo; se distinguen por color de asiento/nombre).
- Mapa hexagonal de Medieval Hexagon no sirve para rejilla cuadrada.

## Riesgos de licencia
- KayKit/Kenney/Quaternius: CC0, sin riesgo; piden no revender los packs sin modificar (no aplica a un juego).
- Mixamo: permitido en juego comercial, **prohibido redistribuir los ficheros**; evitar si el repo es público.
- Las tiers de pago (Extra/Source) también son CC0, según las páginas.
- Synty y Asset Store: no CC0; no usados.
