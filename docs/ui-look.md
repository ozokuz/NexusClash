# The look of the UI

Status: agreed with the user on 2026-12-29. The whole UI has Brass (#314, #315) and Slate (#316); Glass follows in #317.

The UI comes in three looks that the player picks from in Settings: **Glass**, **Slate** and **Brass**. New players start with **Brass**. All three share the same layout, sizes, lettering and icons, so only colours, frames and textures change.

The UI is the same for every Faction. A Faction emblem and a line in the Faction's colour were tried and turned down.

The wiki uses the same three looks.

This document covers the look only. What a screen holds, and how panels open, close, pin and minimise, is settled elsewhere.

## Pictures

These are HTML mockups over real captures of the game. Each shows Glass, Slate and Brass from top to bottom.

- [Crowded economy screen](images/ui-look/economy.webp)
- [Dialog in a match](images/ui-look/dialog.webp): list, search field, filter chips, Unit panel
- [Settings](images/ui-look/settings.webp): tabs, sliders, switches, choices, dropdown, key labels
- [Full Market](images/ui-look/market.webp): table with a selected row

## Shared by all three

- **Lettering:** Zilla Slab Bold for titles, Cabin for everything else (500 for text, 700 for buttons, tabs, numbers and key labels). Both replace Exo 2 and are under the Open Font License.
- **Sizes in the mockups** (screen 960 wide): dialog title 32, panel title 15.5, text and buttons 14, build tabs 13, costs 12.5, key labels 12. Judge them again at real window sizes.
- **Shape:** square corners everywhere, square icons, panels 16 from the screen edge.
- **Light from above:** a very slight gradient on panels and buttons, lighter at the top and darker at the bottom.
- **Build bar:** one panel made like the windows, with no gap or padding between cards. Cards are only a slight darkening of the panel, split by thin lines: a dark one down the left edge of each card and a light one beside it, each 2 wide on a 1920 screen, from rim to rim and with no gradient or bevel. Pictures take 60 to 70% of a card's width, with a soft shadow. Under the mouse a card gets slightly lighter. While its building is placed it has a thin border and a faint tint in the accent colour. What can't be built has a dim picture and a grey price; what is too dear only has a red price.
- **Digits** are all equally wide, so a clock or a price doesn't move what is beside it. `tools/build_ui_font.py` makes such a Cabin for the game.
- **A pinned panel** has its pin in the accent colour, on no plate.
- **One accent colour** per look marks what is selected and the main button of a dialog. Nothing else uses it, except the borders in Brass.
- **Timers, attention dots and stars:** pale yellow `#f3e7a4`, so they stand apart from the brass.
- **Costs the Side can't pay:** `#f59b8c`.
- **HUD icons** have no border.
- **Side colours** (Cyan, Orange, Lime, Magenta) say who owns something. No look uses them for decoration.

## Colours

| Part | Glass | Slate | Brass |
| --- | --- | --- | --- |
| Panel | `#2b2e33`, 88% solid | `#262a33` over slate | `#25292c` over slate |
| Border | 1, `#80868d` at 55% | bottom edge 3, `#4a4e57` | 2, brass `#b49a63` with a sheen |
| Text | `#fbf3e2` | `#efe7d4` | `#efe9da` |
| Muted text | `#c1bcb1` | `#b9b4a6` | `#a9aaa2` |
| Accent (selected, main button) | `#b4473c` | `#b4473c` | `#b49a63` |
| Text on the accent | `#fbf3e2` | `#fbf3e2` | `#15181a` |
| Other buttons | `#40444b`, text `#efe9dc` | `#cdc4b0`, text `#262a33` | `#495053`, text `#efe9da` |
| Fields and dropdowns | `#191b1f` | `#4a4e57` | fields `#15181a`, dropdowns as buttons |
| Selected list row | `#40444b` | `#e6ddc8`, text `#262a33` | `#363c40` with a brass left edge of 4 |
| Selected table row | `#b4473c` | `#b4473c` | `#c4a96e`, text `#22211c` |
| Key label | `#191b1f` | `#14161b` | `#15181a` |
| Build card darkening | black at 12% | black at 22% | black at 19% |
| Good, rising | `#8fae78` | `#8fae78` | `#a3c88c`, bars `#8fb48c` |

## What makes each look

**Glass** is flat and see-through.
- The map behind a panel is blurred (radius about 9), so its text doesn't show through.
- Thin corner marks sit inside the top left and bottom right of each panel, smaller on the build bar.
- The selected tab has an accent underline of 2. In the build bar, where tabs are stacked, it has an accent bar of 3 on its left and a slightly lighter background instead.
- Sliders are a thin line with a diamond handle.
- Key numbers on the build bar have no plate.

**Slate** is dark rock with brushed steel.
- Title bars are brushed steel, `#4a4e57`. The top bar and HUD buttons are the same metal in `#262a33`. Keep the light at their top edge weak.
- The build bar has a strip of the same steel, 12 high, along its top.
- The selected tab is filled with the accent.
- Buttons have a light top edge and a dark bottom edge. Slider handles are small steel blocks.
- What the user decided about the form of controls in Brass holds here too, in Slate's materials, and replaces what the mockups show: tabs that aren't selected sit on closed dark plates, a dropdown is a bone button with its arrow in a part of its own, a switch lies in a hole with a steel edge, and HUD buttons have the dark outline and steel bottom edge of the panels.
- Buttons with icons of Goods and Units on them, such as those that queue a Unit, are dark steel instead of bone: the colours of those icons, and the red of a cost the Side can't pay, can't be read on bone.
- A pinned panel has its pin in a light red, `#ff9583`, as the accent can't be seen on steel.
- Demolish and warnings have a darker red than the accent, the same as in Brass.
- On the selected row of a table, numbers in Side colours are in the colour of the text.

**Brass** is calmer rock in a brass rim.
- The rim runs round every panel and the top bar, and shifts between lighter and darker brass. HUD buttons have the same rim. One that is switched on is filled with brass, across which a soft light falls slantwise.
- Tabs that aren't selected sit on dark plates (black at 33%) with nearly full-strength text, 2 to 3 apart.
- Notices have a brass left edge instead of a rim.
- A tab has a dark line all the way round, so that its shape is closed.
- Buttons and slider handles are made as in Slate.
- Dropdowns are buttons like any other, with a brass arrow in a part of its own at the right, behind a dark and a light line. While the list is open the button stays pressed in, and its arrow points up and is brighter. The open list has the rim of a panel and small brass marks. This and the next two points replace what the mockups show.
- A switch lies in a hole with a brass edge, dark at the top and light at the bottom, into which a soft shadow falls. Its metal knob has a light top edge, a dark bottom edge and a small shadow. Off, the hole is nearly black and the knob dull and at the left; on, its ground is brass and the knob bright and at the right.
- What you type in and the track of a slider are dark wells with a fainter brass edge.

## Textures

Both are made for this project and can be tiled or redrawn at a higher size.

- [Slate](images/ui-look/texture-slate.webp), drawn 1000 by 700 behind panels. In Slate the panel colour covers it at 88% and black at 22% on top. In Brass it is covered at about 94%, with black at 10%.
- [Brushed metal](images/ui-look/texture-brushed-metal.webp), drawn 512 by 128 under a gradient of the bar's colour.

## Notes for building it

- `theme.tres`, its StyleBoxes and the names in `UiStyles` already carry nearly all of the styling, so each look can be a theme with the same type variations. Switching should work without a restart.
- Some UI code sets colours itself, for example in `ShelfBar`, `RivalRow`, `ShareBox`, `TechnologyCard`, `GladeBar`, `UiDot` and the Minimap. Those that aren't Side colours need to follow the look.
- The blur in Glass needs a shader that reads the screen. Measure what it costs on the crowded economy screen.
- The mockups don't show hover, pressed, disabled or keyboard focus. In the kit a surface is lighter under the mouse, darker with its light and dark edges swapped while pressed, and faded into the panel when disabled. A look sets how much, or gives a surface a paint of its own for a state. Keyboard focus is a near-white outline of 2 with a dark line inside it, so it never looks like "selected", which is the accent.
- `theme.tres` holds what the looks share. A look is one `UiLook` in `src/NexusClash.Game/Game/Ui/Kit/Looks/`: its named colours, its textures and how it draws each surface. What looks have in common is in `Looks/Shared/shared.tres`, which each names as its `Base`; a look can also draw one surface as another (`Alike`) or not at all (`Bare`). `UiLook.Names` lists the looks Settings offers, each with a small sample drawn from its own Resource. A test fails when one look lacks a colour, icon or surface that another has. Add `--look=slate` to see another look than Brass: `uv run tools/capture_parity.py --shots=ui_states --size=1920x1080 --ui-scale=1.5` shows every control in each state.
- Check every new screen in all three looks.
