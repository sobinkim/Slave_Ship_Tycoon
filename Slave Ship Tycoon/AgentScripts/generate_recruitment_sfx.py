"""Original short UI sounds for the harbour recruitment reveal."""
import math
import random
import struct
import wave
from pathlib import Path

RATE = 44100
OUT = Path(__file__).resolve().parents[1] / "Assets/SB/UI/Recruitment/Audio"
OUT.mkdir(parents=True, exist_ok=True)
rng = random.Random(821)


def write(name, duration, synth):
    samples = []
    for i in range(int(duration * RATE)):
        t = i / RATE
        fade = min(1.0, t / .002, (duration - t) / .015)
        samples.append(synth(t) * max(0, fade))
    peak = max(abs(x) for x in samples) or 1
    scale = .62 / max(1, peak)
    with wave.open(str(OUT / (name + ".wav")), "wb") as f:
        f.setparams((1, 2, RATE, 0, "NONE", "not compressed"))
        f.writeframes(b"".join(struct.pack("<h", int(max(-1, min(1, x * scale)) * 32767)) for x in samples))


write("Recruit-Arrival", .115, lambda t:
      .6 * math.sin(2 * math.pi * (630 * t - 600 * t * t)) * math.exp(-t * 39)
      + .2 * math.sin(2 * math.pi * 145 * t) * math.exp(-t * 38)
      + .15 * rng.uniform(-1, 1) * math.exp(-t * 100))
write("Recruit-ChargeTick", .05, lambda t:
      .5 * math.sin(2 * math.pi * 920 * t) * math.exp(-t * 100)
      + .12 * rng.uniform(-1, 1) * math.exp(-t * 130))


def signal(t):
    tone = 0
    for delay, frequency in ((0, 660), (.055, 880), (.11, 1320)):
        u = t - delay
        if u >= 0:
            tone += .22 * math.sin(2 * math.pi * frequency * u) * math.exp(-u * 8) * min(1, u / .004)
    return tone + .5 * math.sin(2 * math.pi * 82 * t) * math.exp(-t * 30)


write("Recruit-Promotion", .6, signal)
write("Recruit-Fizzle", .19, lambda t:
      .24 * math.sin(2 * math.pi * (390 * t - 620 * t * t)) * math.exp(-t * 25)
      + .08 * rng.uniform(-1, 1) * math.exp(-t * 48))
print("Generated 4 original, mono UI clips in", OUT)
