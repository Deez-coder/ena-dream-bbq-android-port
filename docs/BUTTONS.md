# Touch buttons: pictures to draw

PNG, 512x512, transparent background. Put them in the app's folder `files/buttons/<name>.png`. Missing ones show as plain text. The launcher's layout editor shows them too; players can move and resize every button. No pressed version needed, the app shrinks a held button.
From the game's own list of actions and every place its code reads input (JoelG.ENA4, checked 2026-12-27).

| File | Game action | Does | State |
|---|---|---|---|
| ring, knob | 0, 1 move | move stick; also moves in the witch puzzle `?` | works |
| use | 31 | main action of the tool; confirms in the tool wheel | shown, tools not tested |
| use2 | 32 | second action of the tool; leaves the tool wheel | shown, tools not tested |
| interact | 5 | talk, doors, calls, quick tapping | works |
| jump | 2 | jump | works |
| sprint | 12 | run: one press on, next one off; stays lit while running | works |
| crouch | 14 | crouch | shown, not tested |
| focus | 13 | zoom | shown, not tested |
| tools | 33 | tool wheel, picked by dragging | shown, not tested |
| inventory | 15 | bag | shown, not tested |
| skip | 7, then hold 43 | skip a cutscene, only where the game allows it | not tested |
| pause | 7, in menus also 37 | menu and back | works |
| phone | ours | opens and closes the number pad; only where the game lets you dial | placeholder |
| digit | keys 0-9 | one blank key of the pad, the number is written on it | placeholder |
| freelook | 42 held | look around without turning the body | placeholder |

No picture: look (drag, 10/11), next line (tap, 5 + 36), menus, answers and tabs (tap them), next/previous tool (16/17, the wheel does it), bag tabs (38/39, they take taps).
Left out: console (6, 8, 9), item keys 18-27 (direct pick of a tool, `PlayerEquipment`; the wheel does the same), mini profiler (F8, F9).

## Still to do in code
- **Dialing** goes round Rewired (`PlayerPhoneDial.Update` reads the keyboard), so our pad calls `InputNumber`, `PlayDialAudio` and `SubmitInput` itself. The first seven numbers only open the line, then numbers of the phone book count. The launcher's editor moves CALL, not the pad.
- **Turning an item in the bag** reads the mouse directly (`InventoryOverlayPreview`): check that a finger drag does it.
- Special 1 and 2 (40/41: Reset Mode, Save Changes, Revert Changes) are buttons on the screen that react to a press (`SpecialFunctionButton`); they show TAP now.
- Hints: done for build 6 (`Prompts.cs`, stage 5f). They use `files/buttons/<name>.png` when it is there, so draw the pictures to be readable at 48x48 too; otherwise a dark disc with the button's name. Extra names only for hints: `look` (DRAG), `tap` (TAP).
