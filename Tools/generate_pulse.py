"""Render the original 20-second Pulse exercise with the Python standard library."""
from array import array
from math import exp, pi, sin, tanh
from pathlib import Path
import random
import sys
import wave

out = Path(__file__).resolve().parents[1] / 'Assets/WashingVR/Resources/WashingVR'
rate = 48000
song = array('d', [0]) * (20 * rate)
rng = random.Random(808)
bars = [
    '1 . 3 . 5 . 7 .', '8 . 6 . 4 . 2 .',
    '1 . 2 3 4 . 6 .', '7 . 8 . 1/5 . 3 .',
    '2 . 4 . 6 7 8 .', '1/5 . 2 . 3/7 . 4 .',
    '5 6 7 . 8 . 1 .', '2/6 . 3 . 4 . 1/5 .'
]
chords = [(50, 57, 65, 76), (46, 53, 62, 69), (48, 55, 64, 74), (43, 50, 58, 69),
          (50, 57, 65, 72), (46, 53, 62, 72), (48, 55, 64, 76), (50, 57, 65, 74)]

def mix(when, length, make):
    start = round(when * rate)
    for i in range(min(round(length * rate), len(song) - start)):
        t = i / rate
        song[start + i] += make(t) * min(1, t * 1000, (length - t) * 120)

def bell(at, midi, gain, length):
    w = 2 * pi * 440 * 2 ** ((midi - 69) / 12)
    mix(at, length, lambda t: gain * exp(-4*t/length) *
        (sin(w*t) + .31*sin(2.003*w*t) + .12*sin(3*w*t)*exp(-21*t)))

for beat in range(36):
    at = beat * .5
    mix(at, .33, lambda t: .52 * exp(-13*t) * sin(2*pi*(47*t + 2.7*(1-exp(-40*t)))))
    if beat < 4:
        bell(at, 74 if beat == 3 else 69, .19, .24)
    else:
        mix(at+.25, .07, lambda t: .105 * rng.uniform(-1, 1) * exp(-68*t))
        if beat % 2:
            mix(at, .14, lambda t: .17 * rng.uniform(-1, 1) * exp(-30*t))

chart = ['(120){8},,,,,,,,']
for i, (bar, chord) in enumerate(zip(bars, chords)):
    start = 2 + 2*i
    cells = bar.replace('.', '').split(' ')
    assert len(cells) == 8
    chart.append(','.join(cells) + ',')
    for pitch in chord:
        bell(start, pitch, .088, 1.92)
    for j, cell in enumerate(cells):
        if cell:
            for zone in cell.split('/'):
                pitch = chord[(int(zone) - 1) % 4] + (12 if int(zone) < 5 else 0)
                bell(start + j*.25, pitch, .22, .45)
for pitch in chords[-1]:
    bell(18, pitch, .14, 1.88)
chart.append('E')
(out / 'PulseChart.txt').write_text('\n'.join(chart) + '\n', encoding='utf-8')
pcm = array('h', (round(29500*tanh(1.4*x)) for x in song))
if sys.byteorder != 'little':
    pcm.byteswap()
with wave.open(str(out / 'Pulse.wav'), 'wb') as track:
    track.setparams((1, 2, rate, len(pcm), 'NONE', 'NONE'))
    track.writeframes(pcm.tobytes())
