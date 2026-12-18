# SPDX-FileCopyrightText: 2026 dr-dimitri
# SPDX-License-Identifier: MIT

"""Generate eight illustrative, mono gun reports. No sampled recordings."""
from array import array
from math import exp, sin, tanh, tau
from pathlib import Path
from random import Random
import sys
import wave

RATE = 44100
OUT = Path(__file__).resolve().parents[1] / "Game" / "Workshop" / "Ton"


def report(name, seed, bass, decay, crack, mg):
    rng = Random(seed)
    # A volley is a single sound event. The spacing matches the four
    # flashes in the shader. The simulation still resolves one attack.
    samples = [0.] * int(RATE*(.71 if mg else 1.32))
    for j in range(4 if mg else 1):
        onset = round(j*RATE/9)
        low = mid = 0.
        weight = rng.uniform(.87,1)
        for i in range(len(samples)-onset):
            t = i/RATE
            noise = rng.uniform(-1,1)
            low += .027*(noise-low)
            mid += .31*(noise-mid)
            pressure = sin(tau*(bass*t+1.6*(1-exp(-t*53))))*.54 + low*3.3
            air = (mid+crack*(noise-mid))*exp(-t*118)
            ring = sin(tau*(870+seed*3)*t)*exp(-t*71)
            shot = pressure*exp(-t/decay)+air*2+.18*ring
            if t>.032:
                shot += (.24*mid+.075*sin(tau*433*t))*exp(-92*(t-.032))
            samples[onset+i] += weight*shot*(1-exp(-t*3800))

    # Early reflections, followed by a low, diffuse tail.
    mix = samples.copy()
    for seconds,gain in [(.047,.23),(.089,.17),(.151,.14),(.241,.09),(.31,.06)]:
        offset = round(seconds*RATE)
        filtered = 0.
        for i in range(offset,len(mix)):
            filtered += .085*(samples[i-offset]-filtered)
            mix[i] += filtered*gain
    data = array('h',(round(21700*tanh(x)*min(1,(len(mix)-i)/1200)) for i,x in enumerate(mix)))
    if sys.byteorder!='little':
        data.byteswap()
    with wave.open(str(OUT/(name+".wav")),"wb") as stream:
        stream.setparams((1,2,RATE,0,'NONE','not compressed'))
        stream.writeframes(data.tobytes())


if __name__ == '__main__':
    for i,(name,bass,decay,crack) in enumerate([
        ('NestBlue',159,.032,.88), ('NestGold',131,.037,.66),
        ('LightBlue',94,.108,.54), ('LightGold',106,.098,.72),
        ('FieldBlue',73,.157,.44), ('FieldGold',81,.135,.53),
        ('HeavyBlue',46,.235,.31), ('HeavyGold',53,.212,.37)
    ]):
        report(name,1916+i,bass,decay,crack,name.startswith('Nest'))
