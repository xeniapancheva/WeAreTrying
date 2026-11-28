import sys, os, numpy as np
from scipy.io import wavfile
OUT = sys.argv[1]; SR = 22050
rng = np.random.default_rng(5)
def write(name, x, peak=0.85):
    x = x / (np.max(np.abs(x)) + 1e-9) * peak
    wavfile.write(os.path.join(OUT, name + '.wav'), SR, (x * 32767).astype(np.int16))
t = lambda d: np.arange(int(SR * d)) / SR

# Old bell telephone: 2s ring (20 Hz striker modulation on bell partials) + 2s silence = 4s loop
ring_t = t(2.0)
strike = (np.sign(np.sin(2 * np.pi * 20 * ring_t)) + 1) / 2
bell = sum(a * np.sin(2 * np.pi * f * ring_t) for f, a in [(940, 1.0), (1250, 0.6), (2090, 0.35), (3100, 0.2)])
env = np.minimum(1, ring_t * 40) * np.minimum(1, (2.0 - ring_t) * 25)
ring = bell * (0.35 + 0.65 * strike) * env
ring += 0.05 * rng.standard_normal(len(ring)) * env
write('PhoneRing', np.concatenate([ring, np.zeros(int(SR * 2.0))]), 0.7)

# Line static: crackly noise, loopable 4s
n = rng.standard_normal(int(SR * 4))
from scipy.signal import butter, lfilter
b, a = butter(2, [300 / (SR / 2), 3400 / (SR / 2)], 'band')
st = lfilter(b, a, n) * 0.6
crack = (rng.random(len(n)) < 0.0015) * rng.standard_normal(len(n)) * 8
st += lfilter(b, a, crack)
hum = 0.15 * np.sin(2 * np.pi * 50 * t(4)) + 0.08 * np.sin(2 * np.pi * 150 * t(4))
st = st + hum
fade = np.minimum(1, np.minimum(t(4) * 20, (4 - t(4)) * 20))
write('PhoneStatic', st * (0.6 + 0.4 * fade), 0.5)

# Distant church bell toll, 6s
bt = t(6.0)
partials = [(0.5, 1.0, 4.5), (1.0, 0.8, 3.2), (1.19, 0.6, 2.6), (1.5, 0.45, 2.0), (2.0, 0.4, 1.6), (2.51, 0.25, 1.2), (2.66, 0.2, 1.1), (3.01, 0.15, 0.9)]
f0 = 210
bell = sum(a * np.exp(-bt / d) * np.sin(2 * np.pi * f0 * r * bt + rng.random() * 6) for r, a, d in partials)
bell *= np.minimum(1, bt * 200)
b, a = butter(2, 2500 / (SR / 2), 'low')  # distance
bell = lfilter(b, a, bell)
# simple echo for distance
echo = np.zeros_like(bell); dly = int(0.23 * SR); echo[dly:] = bell[:-dly] * 0.35
write('BellToll', bell + echo, 0.6)

# Low heartbeat/drone sting for reveal, 3s
ht = t(3.0)
drone = np.sin(2 * np.pi * 55 * ht) * 0.6 + np.sin(2 * np.pi * 58.3 * ht) * 0.5 + 0.3 * lfilter(*butter(2, 200 / (SR / 2), 'low'), rng.standard_normal(len(ht)))
env = np.minimum(1, ht * 3) * np.exp(-np.maximum(0, ht - 1.5) * 2)
write('DroneSting', drone * env, 0.8)
print(sorted(os.listdir(OUT)))
