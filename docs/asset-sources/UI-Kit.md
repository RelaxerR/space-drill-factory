# Space Drill Factory — UI Kit

UI artwork for [Issue #42 (S-10, ICO01–ICO07)](https://github.com/RelaxerR/space-drill-factory/issues/42). Visual reference is the owner's [selected Space Drill Factory UI concept](../marketing-reference/ui-selected.png): navy illustrated cards with a blue rim, faceted resource icons, large orange action buttons, pale icy tiles and circular state indicators. This collection is under `Assets/SpaceDrillFactory/Art/2D/UI/`.

[Visual overview and small-size examples](UI-Kit-Preview.jpg).

## Assets and Unity use

All 71 PNG files import as Single sprites, Full Rect, 100 pixels per unit, centered pivot, bilinear filtering, clamp, without mipmaps or texture compression. The 8 resource, 7 equipment, 2 robot and 34 status sprites are 256×256 transparent PNGs. The 18 UI components use native dimensions and the two card illustrations are 1024×512 opaque PNGs.

| Folder | Contents |
|---|---|
| `Components` | Primary and secondary button in normal, pressed and disabled states; navy/light/outline cards and counters; HUD outline; progress track and two fills; joystick base and two handles. |
| `CardArt` | Separate drilling and research illustrations for card headers. Preserve 2:1 aspect ratio. |
| `Icons/Resources` | Ice, coin, iron ore, copper ore, bio sample, iron ingot, copper ingot and research result. Ingot icons represent the two metal recipe outputs from the test content. |
| `Icons/Equipment` | Manual drill, stationary automatic drill, receiver, storage, cleaner, mineral processor, laboratory. |
| `Icons/Robots` | Relay penguin and filtering penguin. |
| `Icons/Bore` | Empty, active, paused and completed bore badges; radial track and fill; scientist marker and overview. |
| `Icons/Routing` | Arrow, A/B exits, selected-type filter, empty slot, broken link and cycle badges. |
| `Icons/Purchases` | Price, deposit, insufficient funds, confirm, sale, automatic drill/relay robot/filter robot speed and buffer upgrade. |
| `Icons/Inventory` | Backpack, empty cell, queue, head item, overflow and stop badges. |
| `Icons/Common` | Lock, close, add and information. |
| `Fonts` | Static Nunito Bold TTF and its OFL license. Numbers and Cyrillic glyphs are available. |

Use `Image.Type.Sliced` for the 15 components with nonzero Sprite Editor borders. Each button's three states share the same borders, size and pivot. Put a separate text or icon child over the button. The button art is raised in the normal state; align the content to the face and shift it down about 4–5 source pixels on press if desired. Set `fillCenter` on for solid cards and off on outline cards. Use `Image.Type.Simple` with Preserve Aspect for symbols, resource icons, illustrations and joystick parts. The base and handles are separate so input can move the handle; its nominal diameter is about 55% of the base. Set the image's pixels-per-unit multiplier or UI scale so that fixed border corners fit the target rectangle. The selected graphic has no baked prices, counters or localized captions. Use text components with `Nunito-Bold.ttf`; H/100, price, remaining contribution and resource values must come from the game state. For horizontal progress, use the sliced track and sliced fill at the same height, resize or clip the fill from the left and hide it at zero. For circular depth, overlay the `depth-ring-fill` sprite on `depth-ring-track`, use `Image.Type.Filled`, `Radial360`, with the live fraction. States differ by shape in addition to color. Card illustrations are optional decorative child images, with actual machine/recipe state supplied by the UI.

The kit provides sprite assets. Final screen layouts, input behavior, binding to the simulation, on-device accessibility and atlas packing are integration/UX work (ICO10/UX12 and related tasks).

## Source and rights

- Original ImageGen raster artwork generated for Space Drill Factory on 2026-12-21: resources, equipment, robots and the two illustrations. The selected project UI concept and project character/equipment concepts served as style and shape references. Resource and equipment sheets were separated into individual icons with transparent margins. No external stock sprites or branding identified.
- Original procedural artwork created for the project on 2026-12-21: components and status/routing/purchase/inventory indicators. The geometry, strokes and shading were designed for the chosen UI visual language. Borders are specified in the corresponding Unity `.meta` files.
- The original generated/procedural non-code artwork is subject to the repository's [licensing terms](../../README.md#лицензия-и-права-на-материалы), distinct from third-party assets. Third-party game screenshots were visual inspiration in the moodboard and are not included in this kit.
- **Nunito Bold 3.601** by the Nunito Project Authors, static font from the Google Fonts repository revision [`57661967c8617c151bfbb804945cf64b21d5dad6`](https://github.com/google/fonts/tree/57661967c8617c151bfbb804945cf64b21d5dad6/ofl/nunito). The included font is unmodified and licensed under the SIL Open Font License 1.1 ([license text](../../Assets/SpaceDrillFactory/Art/2D/UI/Fonts/Nunito-OFL.txt)). The font may be used, embedded and distributed under the OFL terms; retain the copyright and license text with the font redistribution. Verified 2026-12-21.

## Verification

- Unity 6000.5.1f1 imported all 71 PNGs as Sprites with stable GUIDs/local IDs. A temporary Editor audit generated `UnityEngine.UI.Image` meshes at native and triple dimensions for each sprite, including all 15 sliced components. Radial360 depth fill generated a mesh at 37%. Nunito Bold imported as a Unity Font and provided `0–9`, `/` and example Cyrillic characters.
- Local Unity EditMode 10/10 and PlayMode 1/1 passed on the final asset set. The temporary audit script was removed after verification.
- Visual review includes the cards, button states, resource and equipment marks at 48 and 32 px on two backgrounds, plus bore states without color in [the preview](UI-Kit-Preview.jpg). Actual mobile layout, touch targets and on-device readability remain part of integration and UX acceptance.
