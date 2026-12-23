# Makes the pour sound's loop (resources/sounds/pour.wav) out of a recording of seed being poured. Run with Blender,
# which can read mp3 (nothing else to install):
#   blender -b --factory-startup --python tools/make_pour_loop.py -- <recording.mp3> resources/sounds/pour.wav [plain|light|medium|strong]
# It takes the steady part, removes the rumble, evens out the swells, blends the end into the start so the loop has no
# seam, and sets the level to match the pour made in code (PourSynth). SeedSounds plays it whenever the file exists.
# Then it makes the seed sound projected instead of real (HOLOGRAM below), in one of three strengths. None of it adds a
# steady note: the owner had the old pour's ringing shimmer taken out (5.63.0).
# The recording: "Pouring grain or seeds" by freesound_community, from Pixabay (id 37507).
import sys, wave
import numpy as np
import aud

START, END = 2.5, 5.75      # seconds: the steady part of the recording
BLEND = 0.45                # seconds the end is blended into the start
RUMBLE = 150                # Hz: anything lower is taken out
EVEN = 0.35                 # seconds: swells slower than this are evened out, the rattle itself is kept
LEVEL = 0.055               # loudness (RMS) of the loop
PEAK = 0.9                  # nothing goes over this

# HOLOGRAM, per strength: thin (how far the body and the very highs are turned down, 0 to 1), sweep (level of a copy a
# few ms late whose delay drifts, a slow airy whoosh), glass (level of a copy moved up by SHIFT Hz, which turns husk
# into something thinner and unreal), air (level of short scattered echoes, the cube around it), flicker (depth of a
# fast unsteady flutter, like the picture's scanlines)
SHIFT = 1150
STRENGTHS = {
    "plain":  dict(thin=0.0, sweep=0.0, glass=0.0, air=0.0, flicker=0.0),
    "light":  dict(thin=0.5, sweep=0.45, glass=0.25, air=0.2, flicker=0.0),
    "medium": dict(thin=0.8, sweep=0.65, glass=0.55, air=0.4, flicker=0.25),
    "strong": dict(thin=1.0, sweep=0.8, glass=1.0, air=0.6, flicker=0.55),
}

# MUFFLE (owner, 2026-12-23), on every strength but plain: a compressor holds the loud knocks down to the rest, then the
# top is rolled off softly, as if heard through the glass
SQUEEZE_OVER = 0.8          # knocks louder than this many times the average get held down...
SQUEEZE = 4                 # ...to this fraction (4 means a quarter) of what they go over by, in decibels
SQUEEZE_IN, SQUEEZE_OUT = 0.002, 0.06    # seconds to clamp down, and to let go
MUFFLE = 4800               # Hz where the top starts to go; lower is more muffled

given = sys.argv[sys.argv.index("--") + 1:]
source, target = given[:2]
strength = STRENGTHS[given[2] if len(given) > 2 else "medium"]
sound = aud.Sound(source)
rate = int(sound.specs[0])
x = sound.data().mean(axis=1).astype(np.float64)

# Rumble out, with a soft edge, on the whole recording so the cut has no edges of its own
spectrum = np.fft.rfft(x)
hz = np.fft.rfftfreq(len(x), 1 / rate)
x = np.fft.irfft(spectrum * np.clip((hz - RUMBLE / 2) / (RUMBLE / 2), 0, 1), len(x))

# Evened out by its own slow loudness
kernel = np.hanning(int(EVEN * 2 * rate)); kernel /= kernel.sum()
x = x / np.sqrt(np.convolve(x * x, kernel, "same") + 1e-9)
x = x[int(START * rate):int(END * rate)]

# The last BLEND seconds fade out over the first ones fading in (equal power, as the two are unrelated)
n = int(BLEND * rate)
t = np.linspace(0, np.pi / 2, n)
loop = x[:-n].copy()
loop[:n] = loop[:n] * np.sin(t) + x[-n:] * np.cos(t)

# The hologram. Everything wraps around the loop's end, and every sweep runs a whole number of turns, so no seam comes back
def hologram(dry, thin, sweep, glass, air, flicker):
    size = len(dry)
    f = np.fft.rfftfreq(size, 1 / rate)
    turn = np.arange(size) / size * 2 * np.pi

    # Thinner: less body below 700 Hz and less above 8 kHz, as from a small bright source
    shape = 1 - thin * (0.85 / (1 + (f / 700) ** 4) + 0.6 / (1 + (8000 / np.maximum(f, 1)) ** 6))
    out = np.fft.irfft(np.fft.rfft(dry) * shape, size)

    # Glass: the whole sound moved up by SHIFT Hz (not multiplied, so nothing lines up into a note)
    whole = np.fft.fft(out)
    whole[size // 2 + 1:] = 0
    whole[1:size // 2] *= 2
    cycles = round(SHIFT * size / rate)
    out = out + glass * np.real(np.fft.ifft(whole) * np.exp(1j * cycles * turn))

    # Sweep: a late copy whose delay drifts between 1 and 5 ms, once around the loop
    late = (3 + 2 * np.sin(turn)) * rate / 1000
    at = np.arange(size) - late
    low = np.floor(at).astype(int)
    out = out + sweep * (out[low % size] * (1 - at + low) + out[(low + 1) % size] * (at - low))

    # Air: scattered echoes, each fainter, at spacings that don't repeat
    echoes = sum(np.roll(out, int(ms * rate / 1000)) * 0.75 ** k * (-1) ** k for k, ms in enumerate((17, 31, 47, 71, 97, 131)))
    out = out + air * echoes * 0.6

    # Flicker: the level flutters around 24 times a second, unevenly
    turns = round(24 * size / rate)
    return out * (1 - flicker * (0.5 + 0.5 * np.sin(turns * turn + 2.5 * np.sin(3 * turn))))

# Compressor, then the roll-off. Run twice around and the second lap kept, so the loop's start knows how its end was.
def muffle(dry):
    level = np.abs(np.tile(dry, 2)) / np.sqrt((dry ** 2).mean())
    rise, fall = np.exp(-1 / (SQUEEZE_IN * rate)), np.exp(-1 / (SQUEEZE_OUT * rate))
    heard, now = np.empty(len(level)), 0.0
    for i, v in enumerate(level):
        keep = rise if v > now else fall
        now = v + (now - v) * keep
        heard[i] = now
    out = dry * np.maximum(heard[len(dry):] / SQUEEZE_OVER, 1) ** (1 / SQUEEZE - 1)
    f = np.fft.rfftfreq(len(out), 1 / rate)
    return np.fft.irfft(np.fft.rfft(out) / np.sqrt(1 + (f / MUFFLE) ** 4), len(out))

loop = hologram(loop, **strength)
if strength is not STRENGTHS["plain"]: loop = muffle(loop)

# Level, with the loudest knocks rounded off instead of clipped
loop *= LEVEL / np.sqrt((loop ** 2).mean())
loop = PEAK * np.tanh(loop / PEAK)

with wave.open(target, "wb") as f:
    f.setnchannels(1); f.setsampwidth(2); f.setframerate(rate)
    f.writeframes((loop * 32767).astype("<i2").tobytes())

parts = [np.sqrt((p ** 2).mean()) for p in np.array_split(loop, 12)]
print(f"loop {len(loop) / rate:.2f} s at {rate} Hz, rms {np.sqrt((loop ** 2).mean()):.4f}, peak {abs(loop).max():.2f}")
print(f"loudness along it: quietest part {min(parts) / np.mean(parts):.2f}, loudest {max(parts) / np.mean(parts):.2f} of the average")
print(f"seam: step {abs(loop[0] - loop[-1]):.4f}, the usual step between samples is {np.sqrt((np.diff(loop) ** 2).mean()):.4f}")
