import sys, os
import numpy as np, soundfile as sf

src, sfx_out, music_out, synth_dir = sys.argv[1:5]
os.makedirs(sfx_out, exist_ok=True); os.makedirs(music_out, exist_ok=True)
picks = {  # id: (take, target, mode, out name, keep stereo)
    "bell_toll": ("t1", -1.0, "peak", "SFX_BellToll", False),
    "breathing_door": ("t1", -2.0, "peak", "SFX_BreathingDoor", False),
    "car_escape": ("t1", -1.0, "peak", "SFX_CarEscape", False),
    "drone_sting": ("t2", -1.0, "peak", "SFX_DroneSting", False),
    "gate_creak": ("t1", -2.0, "peak", "SFX_GateCreak", False),
    "ghost_whispers": ("t1", -16.0, "rms", "SFX_GhostWhispers", False),
    "jumpscare_hit": ("t2", -0.5, "peak", "SFX_JumpscareHit", False),
    "lamp_flicker": ("t2", -3.0, "peak", "SFX_LampFlicker", False),
    "phone_ring": ("t1", -1.5, "peak", "SFX_PhoneRing", False),
    "shutter_slam": ("t1", -1.0, "peak", "SFX_ShutterSlam", False),
    "tv_static_freeze": ("t1", -1.0, "peak", "SFX_TvStatic", False),
    "night_ambience": ("t1", -24.0, "rms", "Village_NightAmbience", True),
    "chase_music": ("t1", -14.0, "rms", "Village_Chase", True),
}
for sid, (take, target, mode, name, stereo) in picks.items():
    x, sr = sf.read(os.path.join(src, f"{sid}__{take}.mp3"), always_2d=True)
    if not stereo: x = x.mean(axis=1, keepdims=True)
    if mode == "peak":
        g = 10 ** (target / 20) / (np.max(np.abs(x)) + 1e-9)
    else:
        g = 10 ** (target / 20) / (np.sqrt(np.mean(x ** 2)) + 1e-9)
    y = x * g
    pk = np.max(np.abs(y))
    if pk > 0.97: y = np.tanh(y / pk * 1.5) / np.tanh(1.5) * 0.97  # soft-limit loud loops
    dst = music_out if name.startswith("Village_") else sfx_out
    sf.write(os.path.join(dst, name + ".wav"), y if stereo else y[:, 0], sr, subtype='PCM_16')
    print(name, round(len(y) / sr, 2), "s gain", round(20 * np.log10(g), 1), "dB")
# line static: the generated takes were unusable -> use the synthesized one
x, sr = sf.read(os.path.join(synth_dir, "PhoneStatic.wav"))
sf.write(os.path.join(sfx_out, "SFX_LineStatic.wav"), x / (np.max(np.abs(x)) + 1e-9) * 0.6, sr, subtype='PCM_16')
print("SFX_LineStatic (synth)")
