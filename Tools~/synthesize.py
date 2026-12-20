"""Reproduce the original chime included with First Sound. Python 3, no dependencies."""
from pathlib import Path
import math, struct, wave

target = Path(__file__).resolve().parents[1] / 'Samples~/FirstSound/Glass Pulse.wav'
with wave.open(str(target), 'wb') as sound:
    sound.setparams((1,2,44100,0,'NONE','not compressed'))
    data = bytearray()
    for i in range(66150):
        t=i/44100
        x=0
        for start,freq in [(0,392),(.155,587.33),(.315,784),(.5,987.77)]:
            s=t-start
            if s>=0:
                a=math.tau*freq*s
                x+=(math.sin(a)+.21*math.sin(2.003*a)+.14*math.sin(3.12*a))*math.exp(-6*s)*min(1,s*250)
        data+=struct.pack('<h', int(x*14700*min(1,(1.5-t)*100)))
    sound.writeframes(data)
