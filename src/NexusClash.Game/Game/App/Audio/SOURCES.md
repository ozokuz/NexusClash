# Sound effect sources

`audio_cues.tres` maps each cue to its sound. Shoot, Defeat and Error are `AudioStreamRandomizer`
sub-resources that pick a random take each time (never the same take twice in a row).

## Kenney (CC0)

By Kenney (www.kenney.nl), released under
[Creative Commons Zero (CC0)](https://creativecommons.org/publicdomain/zero/1.0/). Used unmodified.

| File | Pack | Original file |
| --- | --- | --- |
| `build.ogg` | Impact Sounds | `impactPlate_heavy_000.ogg` |
| `gather.ogg` | Interface Sounds | `drop_002.ogg` |

## ElevenLabs

Generated with ElevenLabs Sound Effects v3 (`eleven_text_to_sound_v3`, prompt influence 0.3), then
trimmed, faded, converted to mono and peak-normalised (−1 dBFS; Alert −3 dBFS; Shoot and Hit
−6.6 dBFS because they fire often). Licence terms for the output depend on the ElevenLabs plan of the
account that generated them.

| File | Prompt |
| --- | --- |
| `ui_click.ogg` | Short crisp UI button click, soft plastic tick, clean, close-mic |
| `shoot_1.ogg` – `shoot_4.ogg` | Single short sci-fi blaster shot from a small robot, sharp zappy laser pew, dry |
| `hit.ogg` | Stylized arcade game hit sound, short punchy electronic thunk with a quick zap, cartoon robot taking damage, dry |
| `victory.ogg` | Short satisfying success sting, warm rising synth shimmer resolving to a soft bright chord, gentle sparkle, no brass, no drums |
| `defeat_1.ogg`, `defeat_2.ogg` | Short sad defeat jingle, slow descending synth notes ending on a low minor chord, video game lose sting |
| `error_1.ogg` – `error_4.ogg` | Short low electronic error buzz, UI denied action, dull double beep |
| `alert.ogg` | Soft warm two-note alert chime, gentle descending marimba and synth pad tones, round and full, mellow attack, short |

## Made by `tools/build_sounds.py`

Added up from sine waves by our own script, so they carry no licence. Change them there and run it again:
`sale.wav`, `share_bought.wav`, `bell.wav`, `buyout.wav`, `scheme.wav`, `exposed.wav`,
`gavel.wav`, `outbid.wav`, `forecast.wav`, `squeak.wav`,
`storm_bell.wav`, `all_clear.wav`, `omen.wav`, `storm_breaks.wav`, `thunder.wav`, `wind_loop.wav`, `rain_loop.wav`,
`flare_clicks_loop.wav`, `flare_loop.wav`, `flare_breaks.wav`, `dust_breaks.wav`, `tier_grown.wav`, `rival_tier.wav`, `ground_strike.wav`,
`test_bang.wav`, `event_call.wav`, `event_over.wav`, `rumour.wav`, `glade_opens.wav`, `glade_wakes.wav`, `forbidden_opens.wav`, `neighbours.wav`, `relic_rings.wav`, `wreck_falls.wav`, `wreck_lands.wav`.
