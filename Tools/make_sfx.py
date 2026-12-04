# Generates the CA2 sound effects procedurally (no third-party audio needed).
import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, lfilter
import sys, os
SR = 44100
OUT = sys.argv[1]
rng = np.random.default_rng(7)

def t(sec): return np.linspace(0, sec, int(SR*sec), endpoint=False)
def env(n, attack=0.002, decay=0.2, sec=None):
    x = np.arange(n)/SR
    a = np.clip(x/attack, 0, 1)
    return a*np.exp(-x/decay)
def lp(x, f): b,a = butter(2, f/(SR/2), 'low'); return lfilter(b,a,x)
def hp(x, f): b,a = butter(2, f/(SR/2), 'high'); return lfilter(b,a,x)
def bp(x, lo, hi): b,a = butter(2, [lo/(SR/2), hi/(SR/2)], 'band'); return lfilter(b,a,x)
def noise(sec): return rng.uniform(-1,1,int(SR*sec))
def save(name, x, gain=0.9):
    x = np.asarray(x, dtype=np.float64)
    x = x/ (np.max(np.abs(x))+1e-9) * gain
    fade = min(len(x), 400); x[-fade:] *= np.linspace(1,0,fade)
    wavfile.write(os.path.join(OUT, name + ".wav"), SR, (x*32767).astype(np.int16))

# gunshot: sharp noise crack + low thump
n = noise(0.45); tt = t(0.45)
crack = hp(n, 1500)*env(len(n), 0.0005, 0.03)
body = lp(n, 900)*env(len(n), 0.001, 0.09)
thump = np.sin(2*np.pi*(90*np.exp(-tt*8))*tt)*env(len(n), 0.001, 0.08)
save("sfx_shoot", crack*0.9 + body*1.2 + thump*0.9)

# empty click
n = noise(0.08); save("sfx_empty", bp(n, 2500, 6000)*env(len(n), 0.0003, 0.008), 0.6)

# reload: two metallic clicks with a slide
def click(sec=0.06, f=3000):
    n = noise(sec); return bp(n, f*0.6, f*1.4)*env(len(n), 0.0003, 0.01)
seg = np.zeros(int(SR*0.9))
c1 = click(); seg[int(SR*0.05):int(SR*0.05)+len(c1)] += c1
s = noise(0.25); s = bp(s, 800, 2500)*np.hanning(len(s))*0.25; seg[int(SR*0.3):int(SR*0.3)+len(s)] += s
c2 = click(0.07, 2200); seg[int(SR*0.62):int(SR*0.62)+len(c2)] += c2*1.2
save("sfx_reload", seg, 0.7)

# enemy hit: metallic ping
tt = t(0.25)
ping = (np.sin(2*np.pi*1450*tt) + 0.6*np.sin(2*np.pi*2310*tt) + 0.3*np.sin(2*np.pi*3970*tt))*env(len(tt), 0.001, 0.06)
save("sfx_enemy_hit", ping + hp(noise(0.25),3000)*env(len(tt),0.0005,0.01)*0.5, 0.6)

# enemy attack: electric zap
tt = t(0.35)
saw = 2*((tt*140) % 1) - 1
zap = saw*(0.5+0.5*np.sign(np.sin(2*np.pi*35*tt)))*env(len(tt), 0.005, 0.12)
save("sfx_enemy_attack", bp(zap + noise(0.35)*0.4*env(len(tt),0.002,0.08), 300, 5000), 0.7)

# enemy death: crunchy explosion
n = noise(1.0); tt = t(1.0)
boom = lp(n, 1200)*env(len(n), 0.002, 0.25) + np.sin(2*np.pi*(70*np.exp(-tt*3))*tt)*env(len(n),0.002,0.3)
save("sfx_enemy_death", boom)

# core explosion: long rumble
n = noise(3.0); tt = t(3.0)
rumble = lp(n, 500)*env(len(n), 0.01, 0.9) + 0.8*np.sin(2*np.pi*(55*np.exp(-tt))*tt)*env(len(n),0.01,1.0)
save("sfx_core_explode", rumble + hp(n,2000)*env(len(n),0.001,0.1)*0.5)

# core hit: deep energy thrum
tt = t(0.4)
save("sfx_core_hit", np.sin(2*np.pi*180*tt + 3*np.sin(2*np.pi*12*tt))*env(len(tt),0.003,0.12), 0.6)

# player hurt: dull thud
tt = t(0.35)
save("sfx_player_hurt", (np.sin(2*np.pi*(140*np.exp(-tt*6))*tt) + lp(noise(0.35),600)*0.6)*env(len(tt),0.002,0.08), 0.8)

# door: servo whir up then clunk
tt = t(1.2)
f = 120 + 160*np.clip(tt/1.0, 0, 1)
whir = (np.sin(2*np.pi*np.cumsum(f)/SR) + 0.4*np.sin(2*np.pi*np.cumsum(f*2.01)/SR))*np.clip(tt/0.05,0,1)*np.clip((1.05-tt)/0.1,0,1)
cl = lp(noise(0.15),800)*env(int(SR*0.15),0.001,0.04)
whir[int(SR*1.02):int(SR*1.02)+len(cl)] += cl*2
save("sfx_door", whir, 0.6)

# pickup: rising chime
tt = t(0.4); seg = np.zeros(len(tt))
for i,fr in enumerate([660, 880, 1320]):
    st = int(SR*0.07*i); tone = np.sin(2*np.pi*fr*t(0.25))*env(int(SR*0.25),0.002,0.08)
    seg[st:st+len(tone)] += tone
save("sfx_pickup", seg, 0.6)

# UI click
tt = t(0.07); save("sfx_ui_click", np.sin(2*np.pi*1200*tt)*env(len(tt),0.001,0.015), 0.5)

# mission complete: major arpeggio
seg = np.zeros(int(SR*2.2))
for i,fr in enumerate([523.25, 659.25, 783.99, 1046.5]):
    st = int(SR*0.15*i); d = 1.4 if i==3 else 0.5
    tone = (np.sin(2*np.pi*fr*t(d)) + 0.3*np.sin(2*np.pi*fr*2*t(d)))*env(int(SR*d),0.01,0.35 if i<3 else 0.7)
    seg[st:st+len(tone)] += tone
save("sfx_mission_complete", seg, 0.7)

# game over: descending tones
seg = np.zeros(int(SR*2.0))
for i,fr in enumerate([392.0, 311.13, 233.08]):
    st = int(SR*0.35*i); d = 1.0
    tone = np.sign(np.sin(2*np.pi*fr*t(d)))*0.3*env(int(SR*d),0.01,0.4)
    seg[st:st+len(tone)] += lp(tone, 2000)
save("sfx_game_over", seg, 0.6)

# ambience loop: low industrial hum + filtered air, seamless 20 s loop
L = 20.0; tt = t(L)
hum = 0.5*np.sin(2*np.pi*55*tt) + 0.25*np.sin(2*np.pi*110*tt) + 0.1*np.sin(2*np.pi*165*tt)
hum *= 0.8 + 0.2*np.sin(2*np.pi*0.1*tt)
air = lp(noise(L), 400)*1.5
amb = hum*0.6 + air
cross = int(SR*1.0)
amb[:cross] = amb[:cross]*np.linspace(0,1,cross) + amb[-cross:]*np.linspace(1,0,cross)
amb = amb[:-cross]
x = amb/np.max(np.abs(amb))*0.5
wavfile.write(os.path.join(OUT, "amb_facility_loop.wav"), SR, (x*32767).astype(np.int16))
print("done")
