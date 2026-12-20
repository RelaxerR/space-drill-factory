# Энцелад — тестовые скриншоты

Десять самостоятельных концепт-скриншотов будущей мобильной игры. Созданы тремя агентами GPT-6.3 Astra High со встроенным ImageGen. Все изображения в PNG, вертикального формата. Художественные решения, геометрия, детали HUD и числа иллюстративны. Они помогут выбрать внешний вид и механику до реализации прототипа.

| № | Этап | Изображение |
|---|---|---|
| 01 | Ручное бурение коловоротом | [01-hand-drill.png](01-hand-drill.png) |
| 02 | Сбор и продажа льда | [02-sell-ice.png](02-sell-ice.png) |
| 03 | Покупка первого автобура | [03-buy-auto-drill.png](03-buy-auto-drill.png) |
| 04 | Несколько действующих буров | [04-active-drills.png](04-active-drills.png) |
| 05 | Транспортировка по ленте | [05-conveyor.png](05-conveyor.png) |
| 06 | Роботы-пингвины курьеры | [06-penguin-couriers.png](06-penguin-couriers.png) |
| 07 | Эстафета пингвинов | [07-penguin-relay.png](07-penguin-relay.png) |
| 08 | Переработка, минералы и биопробы | [08-processing.png](08-processing.png) |
| 09 | Последняя скважина в кольце | [09-ring-99.png](09-ring-99.png) |
| 10 | Обрушение цилиндра | [10-collapse.png](10-collapse.png) |

Размер исходных изображений 941 × 1672 либо 948 × 1659 пикселей. В кадре 09 декоративные отверстия не соответствуют точно показанию 99/100, геометрию предстоит задать в игровом коде. Камера, окружение, масштаб объектов и некоторые модели оборудования различаются между отдельными кадрами. Для игровой сцены применяется [геометрическая схема кольца](../diagrams/ring-layout.svg), ровно 100 позиций с угловым шагом 3,6° и единая система размеров в Unity.

## Промпты 01–04

Общий блок для четырёх изображений:

```text
Use case: ui-mockup. Create one crisp FULL SCREEN gameplay screenshot of an original stylized 3D casual arcade-idle game on Enceladus, strict vertical portrait 9:16 (1008 × 1792). Edge-to-edge in-game Unity render. High FIXED overhead camera looking down at 55 degrees, orthographic isometric game view with 10–12 metres of playable ground in view, little character around one tenth of screen height. Chunky rounded, tactile stylized 3D meshes, matte faceted frosted turquoise-white ice, bright cool sunlight, soft blue ambient shadows, tiny scattered blue ice crystals and shallow cracks around the edges, flowing pale striations in the ice, clean uncluttered playable floor, charcoal navy and vivid safety orange equipment. A thin dark-blue star-speckled void beyond the edge of the icy platform across the top and a tiny distant pale golden Saturn with rings. Exactly ONE playable compact astronaut with an orange padded spacesuit, white round helmet, large midnight glass visor, small rectangular orange backpack, black boots and gloves. Small clean game HUD: two tiny navy pill counters top left and top right with white rounded bold numbers and simple colourful icons. A subtle translucent white virtual joystick at bottom left. NO text apart from the explicitly requested numbers. No titles or branding, no frame or phone, no hands, no labels, no poster, no collage, no large UI. Everything except HUD is sculpted in-engine 3D at consistent scale.
```

01 — без референса.

```text
The first moment of drilling by hand. Mid-screen the little astronaut faces right in three-quarter view, using BOTH gloved hands to turn the offset horizontal crank of a slim manual ice auger, with a bright orange spiral bit going vertically into a dark narrow hole. It is a HAND-CRANKED TOOL slightly shorter than the astronaut. A spray of frosty ice chips, three small distinct bright cyan cubic ice blocks freshly extracted beside their boots. A partially filled green circular progress stroke flush around the hole. This drilling point lies on a thin gently curving survey arc across the ground that continues off both sides of the screen, marking the edge of a HUGE circular formation: a handful of evenly spaced tiny flat dashed white target rings along the same arc indicating future sites, separated by two astronaut widths. Open quiet foreground and clear action silhouette, no machinery or buildings yet. Top left blue ice cube icon "3", top right gold coin "0".
```

02 — референс `01-hand-drill.png`.

```text
Reference image 1 is the visual style, astronaut, joystick and HUD reference. Show a DIFFERENT playable area in the same game. Increase camera height so the hero appears about 25% smaller. Show the sale of ice. NO auger in hands. Astronaut at centre-left, walking toward upper right with a tall stack of neatly bundled luminous cyan ice cubes rising from a cargo tray on their back. A few bootprints trail behind. He steps onto a rounded white outlined square sale pad painted on the icy floor with one simple flat gold coin symbol inside. Touching the back of the sale pad at upper right, a small rectangular open-topped orange and navy industrial ice receiving hopper with a small green status light. Show the exact action: three ice cubes moving in a short arc from backpack into hopper, two shiny gold coins flying back as payment. Small vivid sparkles. In the quieter lower right of the frame the edge of the huge circular survey arc with white dashed empty target rings and one previously drilled bore enters from offscreen. Top left blue ice cube icon "6", top right coin "45". No other numbers.
```

03 — референс `01-hand-drill.png`.

```text
Reference image 1 is the exact visual style, astronaut, joystick and HUD reference. Recompose into a NEW view of the first automatic drill purchase. Camera slightly more overhead and zoomed out than reference so the astronaut is smaller. No hand crank or loose ice. The huge white dashed survey arc with empty dashed white target circles enters from upper left and curves across the screen and off the right edge midway. Center left ON that curved line, a squat orange and charcoal cylindrical motor with a tiny bright green pilot lamp, two mechanical silver legs, dark support frame, and a thick visible vertical orange helical auger positioned directly over a bore. Small yellow unlock sparkles surround this freshly built one-person-tall automatic drill. Centre-right below that drill is a prominent flat dark turquoise rounded square purchase pad painted straight on ice, white outline partly filling green, styled as a diegetic floor marking. Inside the square near its front edge print a sharply legible little gold coin symbol followed by the exact bold white price "50". The little orange astronaut stands ON the back-right part of this purchase square with empty hands, facing the machine. Feet must NOT obscure the cost. Two gold coins in flight on a short luminous arc from pad to drill. Top left ice icon "0", top right coin "65". This image clearly communicates paying for a machine via a floor pad. No other numbers, shops, people or machinery.
```

04 — референс `03-buy-auto-drill.png`.

```text
Reference image 1 gives the exact automatic drill machine, HUD, astronaut and ice style. Make a different game screenshot AFTER automation. Remove the purchase pad and floating coins completely. Zoom out and frame a long curved section of the survey ring running from just outside the screen near upper right, then down through mid-left and around down to the bottom right edge. The centre of the huge circle lies far outside the screen on the right. Place THREE separate identical copies of the reference drill, spaced apart along that arc on three consecutive boreholes; each has an orange motor, green lamp, silver legs and exposed vertical orange auger drilling into the ice. They should be working independently, little sprays of ice chips just at each bit, a few glowing cyan cubes heaped next to each machine, incomplete white and green circular progress rings directly on the ground around the bits. White dashed path passes through each machine's borehole and connects it to the next. Two empty dashed circular survey sites further along the arc at both ends. The single tiny astronaut in orange and white has both hands free and is running towards the lower right on the clear ice on the inside of the arc, leaving a few bootprints. No conveyor, no transport devices, no monetary effects, no other structures. Varied playful silhouettes, open walkable ice between rigs. Top left ice icon "12", top right coin "90". No other numbers.
```

## Промпты 05–07

Общее начало:

```text
One full-bleed strictly vertical 9:16 mobile gameplay screenshot mockup of an original arcade idle game on Enceladus. Believable playable Unity scene, fixed 55 degree overhead orthographic camera, chunky rounded stylized 3D meshes, crisp geometry with charming miniature proportions, soft directional shadows, matte pale turquoise-white icy shelf with sparse faceted blue crystals, narrow dark blue space beyond the distant top rim with tiny ringed Saturn. A wide arc of evenly spaced dark cylindrical boreholes cut into an intact flat ice field around a huge circular core, part of the 100-hole circle visible. Central gameplay focus: an orange and charcoal automatic auger on the arc at upper left, actively ejecting blue ice cubes, and a compact matching receiving hopper at lower right. One small orange-suited player astronaut, white round helmet and glossy dark visor, walking separately near the next uncut spot on the arc.
```

05

```text
A single short, black segmented motorized conveyor with orange rails physically connects the drill outlet directly to the hopper diagonally through the centre. Four separate vivid translucent blue ice cubes evenly spaced riding on the belt. Small chevrons on belt surface show direction. No robots, no other machinery.
```

06

```text
Exactly TWO adorable small mechanical penguin couriers walking independently on the ice along a short diagonal route between the drill and the receiver. Each robot clearly carries one big bright translucent blue ice cube in its own flippers in front of its white belly. Black curved backs, LED cyan eyes, orange beaks, orange mechanical feet in different walking poses, distinct small footprints. One near the source, the other near the destination, ample space between them. Three subtle ground chevrons show route. No conveyor or rails.
```

07

```text
Crucial: exactly THREE clearly separate adorable mechanical penguins stationed side by side forming a short relay chain directly from drill outlet to receiver. Each penguin has rounded black metal casing, white belly, cyan LED eyes, orange beak and feet. They pass brilliant blue ice blocks sideways flipper to flipper like a bucket brigade. Show a single blue ice cube shared BETWEEN the first and second robot held with their extended flippers; third robot tips another cube into hopper. Three extra cubes waiting in small buffer tray at drill. Make the central relay large and instantly legible. No walking robots, no conveyor belt or rail under their feet.
```

Общее окончание:

```text
Tiny readable HUD at top in rounded navy pills: ice cube icon and “24”, borehole icon and “36/100”, gold coin icon and “150”. Subtle translucent thumbstick at bottom left. No other text, no title, no logos, no frame, no menus, no arrows floating in the sky, no collage.
```

## Промпты 08–10

Общее начало:

```text
Generate ONE original raster game screen, portrait 9:16 full-bleed 1080 x 1920 composition. Convincing live mobile Unity arcade idle game in play, bright chunky rounded toy-like stylized 3D with soft contact shadows, medium detail, crisp orthographic geometry from a locked high overhead 55-degree camera. Enceladus polar ice plain, pale turquoise and snow white matte frosted ice with faint veins, dark navy starry space beyond the platform top edge, a tiny distant warm ringed Saturn near upper right. Small playable astronaut in orange spacesuit with a white spherical helmet, glossy dark visor, grey backpack and black boots. Compact tangerine industrial equipment with graphite trim. Cute little black and white penguin courier robots with orange feet and yellow beaks. Keep all actions and characters grounded, mobile-readable silhouettes, plenty of walkable ground. Minimal HUD: one small dark navy rounded counter with icon and bold white digits, centered at the top inside safe area. A subtle translucent virtual joystick low left. No other text, no headings, no real-world phone or hand, no framing, no watermark, no collage, no cutaways, no cinematic poster, no closeups.
```

08

```text
This gameplay moment shows OPTIONAL ICE REFINING. Center a compact orange refining unit with a transparent cylindrical process chamber and two physically distinct outlet trays. Two bright translucent cubic chunks of turquoise ice on the intake ramp to its left; a robot penguin is delivering the next cube. One tray has a chunky violet faceted mineral crystal, the neighboring separate tray has a single small glass vial of glowing lime-green sample. Player stands just beside it, visible at full length, inside the fine white dashed interaction square. A clearly separate yellow selling pad lower right on open ice, with a raised gold coin icon and a few stored ice cubes. A background orange automatic auger and a few narrow drilled boreholes on the far ice. Counter with an ice cube icon and "24". Distinguish input and the two different outputs, keep the layout simple.
```

09

```text
Nearly finished! WIDE camera, the ENTIRE full ring visible. Flat, enormous round disk of still unbroken pale ice FLUSH with the surrounding ground, outlined by a single circle of about ONE HUNDRED SMALL identical deep dark drilled holes packed closely and evenly together like a perforation line, dense dot after dot after dot around the whole circumference. The circle spans 89% of the image width, center of scene, same solid flat icy surface on both sides of the perforations. ONLY ONE short intact gap remains at six o'clock: a little golden glowing dashed target outline pinpoints the missing hole. The player stands immediately OUTSIDE the ring at the bottom, handling a small hand-crank auger at this final point. Behind the player and around the outside only, two small robot penguins carry ice, an orange drill and small base sit far back. The top counter has a white auger icon and the exact numerals "99/100". The disk has not moved yet; no large pit, no buildings or obstacles in the middle.
```

10

```text
Landmark gameplay moment: the ice cylinder is FALLING INTO A DEEP SHAFT. WIDE game camera, entire circular opening occupies 89% of screen width and is centered. A perfectly round massive plug of solid white ice has broken away intact and dropped vertically many meters BELOW the surrounding ice surface. Look down inside the newly opened cylindrical well: clearly see the much lower, smaller-looking flat circular white top of the sunken massive plug in the blue depth, edged with scalloped bore marks. Tall vertical turquoise ice cliffs with horizontal luminous deep blue glacial strata around it, bright cyan light and deep shadow in the gap between plug and walls. Dozens of small tight regularly spaced scallops made by drilled holes along the outer rim. Broken chips and small frost puffs fly upward around rim. Convey the enormous vertical step with shadows. No floating island, no raised central platform. Player in orange suit at six o'clock and two robot penguins safe OUTSIDE the rim on intact ground, parked orange auger and storage base in the background. The top counter has a white auger icon and exact digits "100/100".
```
