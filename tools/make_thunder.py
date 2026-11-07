# Synthesizes placeholder thunder for Birb Cube: far rolls (thunder_far_N.wav) and close cracks (thunder_near_N.wav).
# Plain Python, no numpy, so it runs anywhere: py tools/make_thunder.py resources/sounds
# Replace the files with real recordings any time; Sounds.cs plays however many thunder_far_N / thunder_near_N it finds.
import math, random, struct, sys, os, wave

RATE = 22050    # thunder is all low end; half rate keeps the files small
OUT = sys.argv[1] if len(sys.argv) > 1 else "."


def lowpass(x, hz, passes=1):
    # One-pole low-pass, run several times for a steeper roll-off.
    a = 1.0 - math.exp(-2.0 * math.pi * hz / RATE)
    for _ in range(passes):
        y, out = 0.0, []
        for v in x:
            y += a * (v - y)
            out.append(y)
        x = out
    return x


def highpass(x, hz):
    low = lowpass(x, hz)
    return [v - l for v, l in zip(x, low)]


def envelope(n, bumps, rng):
    # A rumble's loudness over time: several overlapping swells, each rising fast and dying slowly.
    env = [0.0] * n
    for start, height, rise, fall in bumps:
        s = int(start * RATE)
        for i in range(s, n):
            t = (i - s) / RATE
            v = height * (1.0 - math.exp(-t / rise)) * math.exp(-t / fall)
            env[i] += v
    # a slow, uneven flutter, like a roll bouncing between clouds
    phase = rng.uniform(0, 6.28)
    return [e * (0.8 + 0.2 * math.sin(phase + i / RATE * 9.0 + 2.0 * math.sin(i / RATE * 2.3))) for i, e in enumerate(env)]


def rumble(seconds, cutoff, bumps, rng):
    n = int(seconds * RATE)
    noise = [rng.gauss(0, 1) for _ in range(n)]
    body = lowpass(noise, cutoff, passes=3)
    env = envelope(n, bumps, rng)
    return [b * e for b, e in zip(body, env)]


def fade_out(x, seconds):
    n = int(seconds * RATE)
    for i in range(max(0, len(x) - n), len(x)):
        x[i] *= (len(x) - i) / n
    return x


def far_roll(seed):
    rng = random.Random(seed)
    seconds = rng.uniform(5.5, 7.5)
    bumps = [(0.0, 1.0, 0.35, 1.6)]
    for _ in range(rng.randint(2, 4)):
        bumps.append((rng.uniform(0.6, 3.5), rng.uniform(0.4, 0.9), rng.uniform(0.15, 0.4), rng.uniform(0.8, 1.8)))
    return fade_out(rumble(seconds, rng.uniform(90, 140), bumps, rng), 1.0)


def near_crack(seed):
    rng = random.Random(seed)
    seconds = rng.uniform(5.0, 6.5)
    n = int(seconds * RATE)
    # the crack: a short bright tearing burst
    crack_n = int(0.35 * RATE)
    tear = highpass([rng.gauss(0, 1) for _ in range(crack_n)], 700)
    tear = lowpass(tear, 5000)
    crack = [v * math.exp(-i / RATE / 0.07) * (0.6 + 0.4 * rng.random()) for i, v in enumerate(tear)]
    # then the heavy roll after it
    bumps = [(0.02, 1.0, 0.05, 1.2), (rng.uniform(0.3, 0.8), 0.7, 0.1, 1.4), (rng.uniform(1.2, 2.5), 0.45, 0.25, 1.2)]
    body = rumble(seconds, rng.uniform(220, 300), bumps, rng)
    peak_body = max(abs(v) for v in body) or 1.0
    peak_crack = max(abs(v) for v in crack) or 1.0
    out = [v / peak_body for v in body]
    for i, v in enumerate(crack):
        out[i] += 0.9 * v / peak_crack
    return fade_out(out, 1.0)


def save(name, x, peak):
    top = max(abs(v) for v in x) or 1.0
    frames = b"".join(struct.pack("<h", int(max(-1.0, min(1.0, v / top * peak)) * 32767)) for v in x)
    with wave.open(os.path.join(OUT, name), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(frames)


for i, seed in enumerate([11, 23, 37], start=1):
    save(f"thunder_far_{i}.wav", far_roll(seed), 0.8)
for i, seed in enumerate([41, 53], start=1):
    save(f"thunder_near_{i}.wav", near_crack(seed), 0.9)
print("thunder written to", OUT)
