"""Rebuild Redoubt's audio library from the CC0 sources in tonquellen.csv.

Optional authoring tool only. Run with Python, numpy, scipy and soundfile.
The Godot build uses the finished files and does not access the network.
"""
import argparse
import csv
from functools import lru_cache
import hashlib
from pathlib import Path
from urllib.request import urlopen

import numpy as np
from scipy import signal
import soundfile as sf

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "Game/Workshop/Ton"
SOURCE = ROOT / "build/klang"
RATE = 44100


def verify(download):
    SOURCE.mkdir(parents=True, exist_ok=True)
    with Path(__file__).with_name("tonquellen.csv").open() as f:
        for name, digest, url in csv.reader(f):
            path = SOURCE / name
            if not path.exists() and download:
                with urlopen(url, timeout=180) as response:
                    data = response.read()
                if hashlib.sha256(data).hexdigest() != digest:
                    raise ValueError(f"Changed recording at {url}")
                path.write_bytes(data)
            if hashlib.sha256(path.read_bytes()).hexdigest() != digest:
                raise ValueError(f"Incorrect source {name}")


def samples(t):
    return round(RATE*t)


@lru_cache(maxsize=12)
def load(name):
    x, rate = sf.read(SOURCE / (name + (".wav" if name.startswith("s") else ".mp3")), always_2d=True)
    return signal.resample_poly(x, RATE, rate, axis=0) if rate != RATE else x


def clip(name, t=0, duration=5, speed=1, high=35, low=16500, stereo=False, fade=.05):
    x = load(name)[samples(t):samples(t+duration)]
    if not stereo:
        x = x.mean(axis=1)
    if speed != 1:
        x = signal.resample_poly(x, 1000, round(speed*1000), axis=0)
    x = signal.sosfilt(signal.butter(2, [high, low], "band", fs=RATE, output="sos"), x, axis=0)
    for count, reverse in [(samples(.001), False), (samples(fade), True)]:
        region = (x[::-1] if reverse else x)[:count]
        ramp = np.sin(np.linspace(0, np.pi/2, len(region)))**2
        region *= ramp if x.ndim == 1 else ramp[:, None]
    return x / np.abs(x).max()


def mix(*layers):
    size = max(samples(t)+len(x) for t, x in layers)
    y = np.zeros((size, *layers[0][1].shape[1:]))
    for t, x in layers:
        y[samples(t):samples(t)+len(x)] += x
    return y


def save(name, i, x, peak, rms=None):
    x = x / np.abs(x).max() * peak
    if rms:
        x *= min(1., rms / np.sqrt(np.mean(x*x)))
    stereo = x.ndim == 2
    path = OUT / f"{name}{i+1}.{'ogg' if stereo else 'wav'}"
    sf.write(path, x, RATE, subtype="VORBIS" if stereo else "PCM_16")


def movement():
    for bank, source, times, duration in [
        ("Grass", "boots", [.065, .76, 1.47, 2.22, 3.01, 3.74], .52),
        ("Path", "dirt", [.283, 1.212, 2.23, 3.256, 4.27, 5.18], .56),
        ("Mud", "mud", [.84, 1.56, 2.35, 3.03, 3.81, 4.56], .52)
    ]:
        for i, t in enumerate(times):
            save(bank, i, clip(source, t, duration, high=61, fade=.105), .60, .094)
    for i, t in enumerate([.69, 1.19, 1.74, 2.32, 2.95, 3.50]):
        cloth = clip("coat", t, .45, high=110, fade=.095)
        bag = clip("canvas", [.084, .78, 1.37][i%3], .53, high=100, low=10500)
        save("Gear", i, mix((0, cloth), (.034+i*.009, (.75 if i < 3 else .45)*bag)), .41, .059)


def impacts():
    # Distinct transients, early reflections and natural low-frequency tails.
    for i, name in enumerate(["pop", "pop2", "tail", "pop3"]):
        hit = clip(name, 0, 1.7, [.94, .9, 1, .84][i], high=72, low=7900, fade=.18)
        echo = clip("low", 2.32, 1.12, .98, low=1850, fade=.42)
        save("Distance", i, mix((0, hit), (.026+i*.009, .20*echo)), .72)
    for i, (name, body, t, speed) in enumerate([
        ("pop", "close", .754, .90), ("tail", "crack", 1.135, .94),
        ("pop3", "roll", .55, .81), ("pop2", "crack2", .971, .89),
        ("low", "rumble", 3.78, .85), ("boom", "close", 1.64, .97)
    ]):
        lead = clip(name, {"low": 2.34, "boom": 2.92}.get(name, 0), 2.6, .82, low=11500, fade=.32)
        roll = clip(body, t, 3.55, speed, high=30, low=4800, fade=1.38)
        field = clip("low" if i%2 else "boom", 2.32 if i%2 else 2.92, 3, low=2800, fade=.78)
        layered = mix((0, .86*lead), (.014+i*.007, .84*roll), (.045+i*.009, .6*field))
        save("Blast", i, np.tanh(layered*1.6), .91, .126)


def cues():
    for i, number in enumerate([10, 12, 1, 11]):
        save("Order", i, clip(f"s{number}", high=86, low=13000), .68, .148)
    for i, (t, duration) in enumerate([(.73, .77), (3.53, 1.17), (6.74, .83), (9.34, .70)]):
        tone = clip("whistle", t, duration, .91, high=500, low=5400)
        save("Warning", i, mix((0, tone), (.104, .131*tone), (.216, .071*tone)), .29, .080)
    for i, (a, b) in enumerate([(1.147, 5.65), (14.21, 18.77), (35.14, 44.01)]):
        first = clip("bell", a, 2.16, .83, high=90, fade=.8)
        second = clip("bell", b, 2.31, 1.035, high=90, fade=.87)
        save("Capture", i, mix((0, first), (.43+i*.045, second*.87)), .39, .074)
        save("Loss", i, mix((0, second*.81), (.61+i*.035, first)), .39, .074)


def piano():
    # Three variations for upright piano. The last chords decay into the next cue.
    roots = {45: "a2", 52: "e3", 60: "c4", 76: "e5"}
    for i, (bass, melody) in enumerate([
        ([45, 41, 48, 43, 45, 41, 38, 40], [64, 62, 60, 55, 57, 60, 62, 59]),
        ([41, 48, 43, 45, 41, 38, 40, 45], [60, 55, 59, 64, 65, 62, 59, 57]),
        ([38, 45, 41, 48, 43, 41, 40, 45], [62, 64, 60, 55, 59, 57, 56, 57])
    ]):
        notes = []
        for j, (base, top) in enumerate(zip(bass, melody)):
            def play(offset, note, velocity):
                source = min(roots, key=lambda n: abs(n-note))
                key = clip(roots[source], duration=5, speed=2**((note-source)/12),
                           high=43, stereo=True, fade=.83)
                notes.append((j*(3.25 + .16*i) + offset, velocity*key))
            play(.05, base, .58)
            play(.43+.035*(j%3), top, .73 if j%2 == 0 else .57)
            if j < 7:
                play(1.38, base+7, .27)
                if (i+j)%3:
                    play(2.14+.025*j, top+(-5 if i != 1 else 7), .32)
        save("Music", i, mix(*notes), .61, .075)


def weather():
    for i, t in enumerate([.3, 21.8, 43.5]):
        save("Wind", i, clip("wind", t, 21, high=69, stereo=True), .55, .077)
        rain = clip("porch", [4, 97, 225][i], 21, high=92, stereo=True)
        leaves = clip("rain2", t, 21, high=114, stereo=True)
        save("Rain", i, rain + [.10, .45, .29][i]*leaves, .61, .089)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--fetch", action="store_true", help="Download missing CC0 originals")
    verify(parser.parse_args().fetch)
    OUT.mkdir(parents=True, exist_ok=True)
    movement()
    impacts()
    cues()
    piano()
    weather()
