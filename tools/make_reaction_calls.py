# Makes the short calls that go with a bird's reactions (Bird.Acts.cs) into resources/sounds:
#   greet_<species>_1.wav     two notes, when a regular comes back
#   alarm_<species>_1.wav     one sharp note, at the hawk's shadow or a close thunderclap
#   delight_<species>_1.wav   a short rising chirp, at the first bite of its favorite seed
# Each is in its species' own voice, near the pitch of its calls (tools/make_sounds.py). Sounds.cs loads every number it
# finds, so a recording can replace any of these or add a second. Needs numpy only. Run:  py tools/make_reaction_calls.py
import os
import sys
import wave
import numpy as np

RATE = 44100
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "resources", "sounds")


# One whistled note sliding from a to b Hz. curve above 1 keeps the slide for the end. vibrato: a share of the pitch.
def note(length, a, b, attack=0.012, release=0.04, harmonic=0.1, curve=1.0, vibrato=0.0):
    t = np.arange(int(RATE * length)) / RATE
    f = (a + (b - a) * (t / length) ** curve) * (1 + vibrato * np.sin(2 * np.pi * 30 * t))
    phase = 2 * np.pi * np.cumsum(f) / RATE
    env = np.clip(np.minimum(t / attack, (length - t) / release), 0, 1)
    env = env * env * (3 - 2 * env)    # rounded at both ends, so nothing clicks
    return (np.sin(phase) + harmonic * np.sin(2 * phase)) * env


# A glassy ring that outlasts the note (the Frostcrest's voice).
def ring(freq, length=0.2):
    t = np.arange(int(RATE * length)) / RATE
    x = sum(amp * np.sin(2 * np.pi * freq * r * t) * np.exp(-rate * t) for r, amp, rate in [(1.003, 0.3, 16), (1.502, 0.15, 22)])
    return x * np.minimum(1, t / 0.004) * np.minimum(1, (length - t) / 0.03)


# Sounds laid out in time: (start in seconds, samples).
def sequence(*parts, tail=0.03):
    out = np.zeros(int(RATE * (max(at + len(s) / RATE for at, s in parts) + tail)))
    for at, s in parts:
        start = int(RATE * at)
        out[start:start + len(s)] += s
    return out


def save(name, x, peak):
    x = x / np.max(np.abs(x)) * peak
    with wave.open(os.path.join(OUT, name + "_1.wav"), "wb") as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(RATE)
        f.writeframes((x * 32767).astype("<i2").tobytes())
    print(f"{name}_1.wav  {len(x) / RATE:.2f} s")


# Emberwing: clear slurs
save("greet_emberwing", sequence((0, note(0.15, 2100, 3000)), (0.21, note(0.2, 3300, 2500, release=0.07))), 0.55)
save("alarm_emberwing", note(0.09, 4300, 3700, attack=0.005, release=0.03, harmonic=0.16), 0.6)
save("delight_emberwing", note(0.17, 2200, 3700, curve=1.5), 0.5)

# Dusk Dove: low and soft; its alarm is a quick, high coo
save("greet_duskdove", sequence((0, note(0.2, 520, 600, 0.04, 0.07, 0.25)), (0.28, note(0.32, 640, 540, 0.05, 0.14, 0.25))), 0.55)
save("alarm_duskdove", note(0.12, 760, 980, attack=0.008, release=0.04, harmonic=0.35), 0.6)
save("delight_duskdove", note(0.24, 540, 760, 0.03, 0.08, 0.25, curve=1.4), 0.5)

# Gildfinch: small bright chips
save("greet_gildfinch", sequence((0, note(0.08, 4300, 5200, 0.008, 0.025, 0.05)), (0.12, note(0.12, 5500, 4500, 0.008, 0.05, 0.05))), 0.5)
save("alarm_gildfinch", note(0.07, 6000, 5200, attack=0.004, release=0.025, harmonic=0.08), 0.5)
save("delight_gildfinch", note(0.13, 4200, 5900, 0.008, 0.04, 0.05, curve=1.3, vibrato=0.02), 0.45)

# Frostcrest: glassy notes with a ring
save("greet_frostcrest", sequence((0, note(0.1, 4600, 4700, harmonic=0)), (0, ring(4650)), (0.17, note(0.14, 5600, 5400, release=0.06, harmonic=0)), (0.17, ring(5500, 0.28))), 0.5)
save("alarm_frostcrest", sequence((0, note(0.08, 6200, 5700, 0.004, 0.03, 0)), (0, ring(5900, 0.12))), 0.5)
save("delight_frostcrest", sequence((0, note(0.15, 4700, 6000, harmonic=0, curve=1.4)), (0.1, ring(5900))), 0.45)
