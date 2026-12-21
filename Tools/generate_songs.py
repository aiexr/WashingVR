"""Render the two companion tracks and their tap charts without external samples."""
from array import array
from math import exp, pi, sin, tanh
from pathlib import Path
import random
import sys
import wave

OUT = Path(__file__).resolve().parents[1] / 'Assets/WashingVR/Resources/WashingVR'
RATE = 48000


def render(name, bpm, roots, bars, melody):
    beat = 60 / bpm
    fast = name == 'Redline'
    samples = array('d', [0]) * round(40 * beat * RATE)
    randomizer = random.Random(bpm)

    def voice(at, duration, sound):
        start = round(at * RATE)
        count = min(round(duration * RATE), len(samples) - start)
        for i in range(count):
            t = i / RATE
            samples[start + i] += sound(t) * min(1, t * 500, (count - i) / 600)

    def note(at, pitch, length, level, bright=False):
        w = 2 * pi * 440 * 2 ** ((pitch - 69) / 12)
        if bright:
            voice(at, length, lambda t: level * exp(-3.4*t/length) *
                  (sin(w*t + .85*exp(-15*t)*sin(2*w*t)) + .27*sin(3*w*t) + .15*sin(5*w*t)))
        else:
            voice(at, length, lambda t: level * exp(-2.1*t/length) *
                  (sin(w*t) + .24*sin(2.004*w*t) + .16*sin(.995*w*t)))

    for i in range(4):
        note(i*beat, 76 if i == 3 else 69, beat*.48, .27, True)
    chart = ['(%d){8},,,,,,,,' % bpm]
    for bar, (root, pattern) in enumerate(zip(roots, bars)):
        cells = pattern.replace('.', '').split(' ')
        assert len(cells) == 8
        chart.append(','.join(cells) + ',')
        start = beat * (4 + 4 * bar)
        for pitch in (root+12, root+19, root+26):
            note(start, pitch, beat*4, .06)
        for i in range(8):
            t = start + i*beat/2
            if i % 2 == 0:
                voice(t, .27, lambda x: .55*exp(-14*x)*sin(2*pi*(49*x+2*(1-exp(-47*x)))))
            if fast or i in (0, 3, 5):
                note(t, root + (12 if i in (3, 7) else 0), beat*.63, .23, fast)
            if i % 4 == 2:
                voice(t, .14, lambda x: .2*randomizer.uniform(-1, 1)*exp(-27*x))
            if i % 2:
                voice(t, .07, lambda x: .11*randomizer.uniform(-1, 1)*exp(-60*x))
            if cells[i]:
                pitch = root + melody[(i + 2 * bar) % len(melody)]
                note(t, pitch, beat * (.72 if fast else 1.5), .22, fast)
                note(t + beat*.75, pitch, beat*.61, .05, fast)
                if '/' in cells[i]:
                    note(t, pitch+7, beat*.69, .13, True)
    for offset in (0, 12, 19, 24, 31):
        note(36*beat, roots[-1]+offset, beat*3.9, .13)
    chart.append('E')
    (OUT / (name+'Chart.txt')).write_text('\n'.join(chart)+'\n', encoding='utf-8')
    pcm = array('h', (round(29500*tanh(1.4*x)) for x in samples))
    if sys.byteorder != 'little':
        pcm.byteswap()
    with wave.open(str(OUT / (name+'.wav')), 'wb') as track:
        track.setparams((1, 2, RATE, len(pcm), 'NONE', 'NONE'))
        track.writeframes(pcm.tobytes())


if __name__ == '__main__':
    render('Drift', 100, [41, 43, 45, 40, 41, 43, 38, 41], [
        '1 . . . 5 . . .', 'B2 . C . B4 . . .', '8h[4:2] . . . 6 . 5 .', 'Ch[4:1] . . . 4 . 5 .',
        '6-2[4:2] . . . . . . .', '2 . . . E3 . D4 .', '5^8[4:1] . . . . . 8b .', '1/5 . . . 3/7 . . .'
    ], [24, 26, 31, 33, 38, 36, 33, 31])
    render('Redline', 150, [42, 38, 45, 40, 42, 38, 40, 42], [
        '1 2 3 4 5 6 7 8', '1/5 . 2 3 4/8 . 5 .', '8 7 6 5 4 3 2 1', '3/7 . 4/8 . 1 2 3 .',
        '1/5 . 6 7 8 1 2 3', '4/8 . 3 2 1 8 7 6', '5 6 7 8 1 2 3 4', '1/5 . 2/6 . 3/7 . 4/8 .'
    ], [24, 31, 27, 34, 36, 31, 39, 34])
