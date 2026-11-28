"""Cut Mira's take into lines and process them: phone lines (band-limited, driven, with line hiss) and
ghost lines (detuned double + long dark reverb)."""
import sys, os, json
import numpy as np
import soundfile as sf
from scipy.signal import butter, sosfilt, resample, fftconvolve

src, analysis, out = sys.argv[1], sys.argv[2], sys.argv[3]
os.makedirs(out, exist_ok=True)
x, sr = sf.read(src, always_2d=True); x = x.mean(axis=1)
info = next(r for r in json.load(open(analysis)) if r["file"] == os.path.basename(src))
segs = info["segs"]
groups = {"01_YouCameBack": (0, 0), "02_YouAlwaysComeBack": (1, 1), "03_HeTookMyDoll": (2, 3), "04_Code0413": (4, 7),
          "05_BringItBack": (8, 9), "06_ThankYou": (10, 10), "07_StayWithMe": (11, 12)}
rng = np.random.default_rng(1)


def cut(a, b):
    s = max(0.0, segs[a][0] - 0.12); e = min(len(x) / sr, segs[b][1] + 0.3)
    y = x[int(s * sr):int(e * sr)].copy()
    f = int(0.02 * sr); y[:f] *= np.linspace(0, 1, f); y[-f:] *= np.linspace(1, 0, f)
    return y


def norm(y, peak=0.89):
    return y / (np.max(np.abs(y)) + 1e-9) * peak


def phone(y):
    sos = butter(4, [320, 3300], 'bandpass', fs=sr, output='sos')
    z = sosfilt(sos, y)
    z = np.tanh(norm(z) * 2.2) * 0.8
    hiss = sosfilt(butter(2, [800, 6000], 'bandpass', fs=sr, output='sos'), rng.standard_normal(len(z))) * 0.035
    crackle = (rng.random(len(z)) < 0.0008) * rng.standard_normal(len(z)) * 0.25
    hum = 0.02 * np.sin(2 * np.pi * 50 * np.arange(len(z)) / sr)
    return norm(z + hiss + crackle + hum, 0.85)


def ghost(y):
    low = resample(y, int(len(y) * 1.07))  # slower and lower double
    n = max(len(y), len(low)) + int(sr * 2.2)
    dry = np.zeros(n); dry[:len(y)] += y; dry[:len(low)] += low * 0.45
    t = np.arange(int(sr * 2.0)) / sr
    ir = rng.standard_normal(len(t)) * np.exp(-t / 0.55)
    ir = sosfilt(butter(2, 3500, 'low', fs=sr, output='sos'), ir)
    wet = fftconvolve(dry, ir)[:n]
    mix = norm(dry) * 0.75 + norm(wet) * 0.55
    return norm(sosfilt(butter(2, 90, 'high', fs=sr, output='sos'), mix), 0.9)


for name, (a, b) in groups.items():
    y = cut(a, b)
    if name in ("06_ThankYou", "07_StayWithMe"):
        sf.write(os.path.join(out, f"Mira_Ghost_{name}.wav"), ghost(y), sr, subtype='PCM_16')
    else:
        sf.write(os.path.join(out, f"Mira_Phone_{name}.wav"), phone(y), sr, subtype='PCM_16')
    if name == "01_YouCameBack":
        sf.write(os.path.join(out, "Mira_Ghost_01_YouCameBack.wav"), ghost(y), sr, subtype='PCM_16')
print(sorted(os.listdir(out)))
