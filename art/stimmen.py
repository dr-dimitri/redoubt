"""Edit the German voice takes. See Game/Tonquellen.txt for credits and licences."""

from io import BytesIO
from subprocess import check_output

import numpy as np
from scipy import signal
import soundfile as sf

RATE = 44100


def fade(x, start, end):
    for seconds, region in [(start, x), (end, x[::-1])]:
        n = round(seconds*RATE)
        region[:n] *= np.sin(np.linspace(0, np.pi/2, n))**2
    return x


def take(path, start, end, tempo=1, tail=.025):
    data, rate = sf.read(path, always_2d=True)
    if rate != RATE:
        raise ValueError(f"Unexpected sample rate in {path}")
    x = data[round(RATE*start):round(RATE*end)].mean(axis=1)
    fade(x, .003, tail)
    if tempo != 1:
        # Prepare the individual syllables at their audition tempo. Pad the
        # input so ffmpeg's last analysis window includes the final consonant.
        raw = check_output(["ffmpeg", "-v", "error", "-f", "f32le", "-ar", str(RATE),
                            "-ac", "1", "-i", "-", "-af", f"atempo={tempo}", "-f", "f32le", "-"],
                           input=np.pad(x, (0, RATE//10)).astype("<f4").tobytes())
        x = np.frombuffer(raw, "<f4").astype(float)
        stop = np.flatnonzero(abs(x) > abs(x).max()*.003)[-1] + int(.007*RATE)
        x = fade(x[:stop], .003, .014)
    return x / abs(x).max()


def level(x):
    def band(lo, hi, data):
        return signal.sosfilt(signal.butter(2, [lo, hi], "band", fs=RATE, output="sos"), data)

    x = band(85, 13300, x)
    x += .20*band(1900, 3800, x)
    x = np.tanh(1.42*(x/abs(x).max()))
    x *= min(.85/abs(x).max(), .18/np.sqrt(np.mean(x*x)))
    return np.pad(fade(x, .003, .022), (1250, 2500))


def faster(x):
    """Match the 130% audition using waveform similarity overlap-add (WSOLA)."""
    # Match the 16-bit intermediate master. Do not resample or change pitch.
    with BytesIO() as master:
        sf.write(master, x, RATE, format="WAV", subtype="PCM_16")
        master.seek(0)
        x, _ = sf.read(master)
    tempo = 1.30
    size = round(len(x)/tempo)
    overlap, step, radius = (round(t*RATE) for t in (.012, .025, .008))
    x = np.pad(x, (0, overlap+radius+step))
    y = np.empty(size)
    w = (1-np.cos(np.linspace(0, np.pi, overlap)))/2
    offset = 0
    pos = 0
    for start in range(step, size-overlap, step):
        y[pos:start] = x[pos+offset:start+offset]
        target = round((start+overlap/2)*(tempo-1))
        lo, hi = max(offset+60, target-radius), target+radius
        a = x[start+offset:start+offset+overlap]
        b = x[start+lo:start+hi+overlap]
        # Align similar waveforms near the required time, then crossfade
        # with compensation for uncorrelated sounds (e.g. sibilants).
        energy = np.r_[0, np.cumsum(b*b)]
        corr = 2*signal.correlate(b, a, mode="valid", method="fft")
        corr /= a@a + energy[overlap:] - energy[:-overlap] + 1e-14
        best = np.argmax(corr - .26*((np.arange(lo, hi+1)-target)/radius)**2)
        offset = lo+best
        norm = np.sqrt(1-2*w*(1-w)*(1-np.clip(corr[best], 0, 1)))
        pos = start+overlap
        y[start:pos] = (w*b[best:best+overlap] + (1-w)*a)/norm
    y[pos:] = x[pos+offset:size+offset]
    return y


def voices(source, out):
    orders = [
        take(source/"jawohl.ogg", .442, 1.48, 1.64),
        take(source/"verstanden.ogg", .42, 1.765, 1.62),
        np.concatenate([.77*take(source/"zu-recht.ogg", .463, .727, 1.31, .029),
                        np.zeros(round(RATE*.035)),
                        .76*take(source/"bestaetigt.ogg", .466, .58, 1.22, .009),
                        take(source/"befehl.ogg", .285, .95, 1.43)]),
        take(source/"bestaetigt.ogg", .465, 1.525, 1.41),
        take(source/"ausgefuehrt.ogg", .365, 1.42, 1.34)
    ]
    for i, x in enumerate(orders, 1):
        sf.write(out/f"Order{i}.wav", faster(level(x)), RATE, subtype="PCM_16")

    # The movement calls are three distinct takes of each line at natural speed.
    for i, (name, start, end) in enumerate([
        ("los", 2.75, 3.75), ("schnell", .005, .712),
        ("los", 4.16, 5.25), ("schnell", 1.035, 1.84),
        ("los", 1.34, 2.50), ("schnell", 2.15, 3.02)
    ], 1):
        sf.write(out/f"Move{i}.wav", level(take(source/f"{name}.mp3", start, end)), RATE, subtype="PCM_16")
