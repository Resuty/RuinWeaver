"""Original Runecaster Foley and score accents. Python 3, NumPy. No samples."""
import argparse
from pathlib import Path
import wave
import numpy as np


RATE = 48000
TAU = 2 * np.pi
ROOT = Path(__file__).resolve().parents[2] / "Assets/Runecaster/Production/Audio"

def synth(name, seconds, build, out):
    t = np.arange(round(seconds * RATE)) / RATE
    rng = np.random.default_rng(1909 + sum((i+1)*ord(c) for i,c in enumerate(name)))

    def ring(hz, decay, ratios=(1, 2.73, 5.11), weights=(1, .35, .13)):
        return sum(w*np.sin(TAU*hz*r*t)*np.exp(-t*(1+.18*i)/decay)
                   for i,(r,w) in enumerate(zip(ratios,weights)))

    def hiss(low, high, decay):
        freq = np.fft.rfftfreq(len(t), 1/RATE)
        gain = (freq/low)**2 / (1+(freq/low)**2) / (1+(freq/high)**4)
        noise = np.fft.irfft(np.fft.rfft(rng.normal(size=len(t)))*gain, n=len(t))
        return noise*np.exp(-t/decay)

    def sweep(start, end, glide, decay):
        phase = end*t + (start-end)*glide*(-np.expm1(-t/glide))
        return np.sin(TAU*phase)*np.exp(-t/decay)

    def at(sound, delay):
        n = min(len(t), round(delay*RATE))
        return np.pad(sound[:len(t)-n], (n,0))

    def chord(notes, spacing, decay):
        return sum(at(ring(523.251*2**(n/12),decay,(1,2,3),(1,.20,.06)),i*spacing)
                   for i,n in enumerate(notes)) / len(notes)**.55

    x = build(t, ring, hiss, sweep, at, chord)
    if name == "SanctuaryAir":
        # All components complete integer cycles for a seamless loop.
        x = x * .34
    else:
        x = (x + .085*at(x,.013) + .036*at(x,.027))
        x *= np.minimum(t/.00065,1)*np.clip((seconds-t)/.012,0,1)
        x *= .74 / max(.001,np.max(np.abs(x)))
    with wave.open(str(out / (name + ".wav")),"wb") as f:
        f.setparams((1,2,RATE,0,"NONE","not compressed"))
        f.writeframes(np.rint(np.clip(x,-1,1)*32767).astype("<i2").tobytes())

def generate(out):
    out.mkdir(parents=True,exist_ok=True)
    palette = {
        "Cast": (.14, lambda t,r,h,s,a,c: h(1800,8900,.027)*.55+s(6100,980,.031,.041)*.24+a(h(5200,13000,.014),.023)),
        "CardImpact": (.16, lambda t,r,h,s,a,c: s(242,89,.016,.043)+.52*r(719,.034)+h(1200,12500,.008)+a(.77*r(1235,.022)+.54*h(3200,11000,.005),.017)),
        "LinkTick": (.085, lambda t,r,h,s,a,c: r(1568,.015,(1,1.49,2.38),(1,.43,.18))+.4*h(5200,13200,.003)),
        "OrbGather": (.15, lambda t,r,h,s,a,c: s(340,960,.060,.11)*(.24+.76*np.sin(np.pi*t/.15)**2)+.19*r(783,.026)),
        "Seat": (.15, lambda t,r,h,s,a,c: .6*r(1070,.018)+h(3200,13000,.004)+a(r(688,.028)+.7*h(1700,8500,.007),.031)),
        "Match": (.14, lambda t,r,h,s,a,c: .55*r(1310,.024)+s(410,1450,.075,.10)*np.minimum(1,t/.043)+.42*a(r(1960,.035),.106)),
        "Shatter": (.23, lambda t,r,h,s,a,c: h(1700,13500,.015)+.48*r(1520,.028)+sum(a(.35*r(f,.021)+.44*h(3500,14100,.008),d) for f,d in [(2183,.021),(941,.043),(2641,.078),(1724,.112)])),
        "OrbLaunch": (.09, lambda t,r,h,s,a,c: s(930,2710,.019,.021)*.55+h(4800,11800,.011)*.34),
        "Impact": (.13, lambda t,r,h,s,a,c: r(1420,.019,(1,1.61,2.92,4.3),(1,.67,.27,.12))+h(2300,14600,.004)*1.6+.53*s(360,145,.009,.019)),
        "OrbNote": (.19, lambda t,r,h,s,a,c: r(523.251,.048,(1,2,3.01,4.02),(1,.27,.12,.045))),
        "Shield": (.18, lambda t,r,h,s,a,c: r(745,.043,(1,1.47,2.11),(1,.55,.21))+.48*s(1260,670,.032,.042)),
        "ShieldBreak": (.29, lambda t,r,h,s,a,c: .65*s(405,114,.029,.07)+h(2900,10300,.024)+a(r(2090,.05),.035)+a(.7*r(1660,.04),.069)),
        "ComboLift": (.32, lambda t,r,h,s,a,c: c([4,7,12],.048,.058)+.23*r(1960,.035)),
        "ComboChord": (.42, lambda t,r,h,s,a,c: c([0,7,12,16],.032,.080)+.55*s(168,65,.032,.072)),
        "ChainClose": (.26, lambda t,r,h,s,a,c: .8*r(784,.047)+a(r(523.251,.059),.052)+.32*s(154,78,.018,.046)),
        "ChainCrown": (.50, lambda t,r,h,s,a,c: c([7,12,16,19],.018,.096)+.9*s(147,57,.037,.09)+.25*h(1700,8200,.017)),
        "Heavy": (.38, lambda t,r,h,s,a,c: 1.2*s(185,53,.026,.092)+h(140,2700,.031)+.30*a(r(312,.061),.022)),
        "EnemyDown": (.48, lambda t,r,h,s,a,c: s(176,50,.066,.099)+h(160,3700,.052)+a(.67*r(275,.064),.082)+a(.53*r(173,.064),.163)),
        "Victory": (.88, lambda t,r,h,s,a,c: c([0,4,7,12],.094,.12)+a(.56*c([0,7,12,16],.011,.116),.47)),
        "Defeat": (.83, lambda t,r,h,s,a,c: c([2,-3,-5,-12],.12,.101)+.45*a(r(130.81,.135),.46)),
        "SanctuaryAir": (8, lambda t,r,h,s,a,c: (.22+.09*np.sin(TAU*t/8))*np.sin(TAU*65.5*t)+.15*np.sin(TAU*98.25*t+.6*np.sin(TAU*t/4))+.045*np.sin(TAU*392*t)),
    }
    for name,(duration,build) in palette.items():
        synth(name,duration,build,out)

if __name__ == "__main__":
    args = argparse.ArgumentParser()
    args.add_argument("--output", type=Path, default=ROOT)
    generate(args.parse_args().output)