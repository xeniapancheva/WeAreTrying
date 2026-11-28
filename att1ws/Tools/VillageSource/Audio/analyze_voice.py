"""Split each voice preview into lines by silence and score it (expect 7 lines, breathy = high spectral flatness)."""
import sys, os, json, glob
import numpy as np
import soundfile as sf

d = sys.argv[1]
EXPECT = [1.0, 1.4, 3.0, 2.6, 2.4, 0.8, 2.6]  # rough relative line lengths
res = []
for f in sorted(glob.glob(os.path.join(d, "mira_*.mp3"))):
    x, sr = sf.read(f, always_2d=True); x = x.mean(axis=1)
    hop = int(sr * 0.01); n = len(x) // hop
    rms = np.array([np.sqrt(np.mean(x[i * hop:(i + 1) * hop] ** 2)) for i in range(n)])
    db = 20 * np.log10(rms + 1e-9)
    thr = np.percentile(db, 95) - 32
    voiced = db > thr
    # segments separated by >= 0.45 s of silence
    segs = []; start = None; quiet = 0
    for i, v in enumerate(voiced):
        if v:
            if start is None: start = i
            quiet = 0; last = i
        elif start is not None:
            quiet += 1
            if quiet >= 45:
                segs.append((start, last)); start = None
    if start is not None: segs.append((start, last))
    segs = [(a, b) for a, b in segs if (b - a) >= 20]
    # spectral flatness (breathiness) on voiced frames
    flat = []
    for a, b in segs:
        seg = x[a * hop:(b + 1) * hop]
        for k in range(0, len(seg) - 2048, 2048):
            S = np.abs(np.fft.rfft(seg[k:k + 2048] * np.hanning(2048))) + 1e-9
            flat.append(np.exp(np.mean(np.log(S))) / np.mean(S))
    durs = [round((b - a) * 0.01, 2) for a, b in segs]
    res.append({"file": os.path.basename(f), "n": len(segs), "durs": durs, "flatness": round(float(np.mean(flat)) if flat else 0, 4),
                "segs": [(round(a * 0.01, 2), round(b * 0.01 + 0.01, 2)) for a, b in segs], "sr": sr, "len": round(len(x) / sr, 2)})
for r in res:
    print(r["file"], "lines=", r["n"], "flat=", r["flatness"], "durs=", r["durs"])
json.dump(res, open(os.path.join(d, "analysis.json"), "w"), indent=1)
