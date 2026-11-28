# Ashgrove (Village) — source generators

These files produced the assets of `Assets/Scenes/Village.unity`. They live outside `Assets/`, so Unity does not import them.

| Folder | What | How to run |
|---|---|---|
| `Blender/` | Production models: the Drowned (rigged, `Idle` + `Chase` clips), the porcelain doll, the skeleton key, the rotary telephone, the keypad panel and keycap. Every model is shaped in code, gets a smart UV unwrap, and has its procedural materials and AO baked into one atlas. Painted faces, eyes and alpha hair cards use their own textures. | `python gen_faces.py <out>/tex` (needs Pillow), then `blender -b --python gen_models.py -- <out>/out drowned doll key phone keypad` (Blender 4.3) |
| `Textures/` | Low-res PS1 environment textures (64–128 px, quantised palettes) and the handwritten diary page. `keyart_post.py`: PS1 grading/dither/scanlines for the main-menu key art (`T_MenuBackground.png`), which `Step8.RenderKeyArt` renders from the scene at 320×180 | `python gen_textures.py <Assets dir> <out dir>`; `python keyart_post.py <raw 320x180 png> <out png>` |
| `Audio/` | `gen_audio.py`: ElevenLabs sound effects and the voice-design take for Mira (key read from the `ELEVENLABS_API_KEY` environment variable, never stored). `process_*.py`: line cutting, phone/ghost voice processing and loudness normalisation. `gen_sounds.py`: the synthesized line static. | see each file's docstring |
| `UnityBuildSteps/` | Reference only: the editor scripts that assembled the scene (terrain, houses, props, triggers/mechanics, NavMesh) and the main-menu title, key art and options layout (`step8_menu.cs`). They were run through the Unity CLI Pipeline package and are kept to document how the scene is wired. | — |

The scene itself is the source of truth now. Edit it directly in the Editor. Re-running the build steps would rebuild `Village.unity` from scratch.
