# GRAVEMOSH ses stüdyosu: oyuna koymadan önce dinleyip seçmek için aday sesler + dinleme sayfası üretir.
# Adaylar Kenney (CC0) gerçek kayıtlarından karıştırılır; hepsi aynı yüksekliğe eşitlenir, alt bas (sub) kesilir.
# python -I gen_studio.py <kenney_dir> <eski_ses_yedegi_dir> <oyun_audio_dir> <cikis_dir>
import os
import sys
import shutil
import html
import base64
import numpy as np
import soundfile as sf
from scipy.signal import butter, sosfilt

KEN, OLD, GAME, OUT = sys.argv[1:5]
SR = 44100
os.makedirs(OUT, exist_ok=True)


def load(path):
    d, sr = sf.read(path, dtype="float32", always_2d=True)
    y = d.mean(1).astype(float)
    if sr != SR:
        n = int(len(y) * SR / sr)
        y = np.interp(np.linspace(0, len(y) - 1, n), np.arange(len(y)), y)
    return y


def sci(name):
    return load(os.path.join(KEN, "x_sci-fi-sounds", "Audio", name + ".ogg"))


def imp(name):
    return load(os.path.join(KEN, "x_impact-sounds", "Audio", name + ".ogg"))


def hp(y, f, order=4):
    return sosfilt(butter(order, f, "highpass", fs=SR, output="sos"), y)


def lp(y, f, order=4):
    return sosfilt(butter(order, f, "lowpass", fs=SR, output="sos"), y)


def fade(y, fin=0.005, fout=0.25):
    y = y.copy()
    a, b = int(fin * SR), min(len(y), int(fout * SR))
    if a:
        y[:a] *= np.linspace(0, 1, a)
    if b:
        y[-b:] *= np.linspace(1, 0, b) ** 2
    return y


def trim(y, d):
    return fade(y[:int(d * SR)])


def mix(*parts):
    n = max(int(at * SR) + len(y) for y, g, at in parts)
    out = np.zeros(n)
    for y, g, at in parts:
        k = int(at * SR)
        out[k:k + len(y)] += y * g
    return out


def level(y, cut=130, rms_db=-19.0, peak=0.7):
    """Same loudness for every candidate (fair to compare), no sub-bass, never louder than the peak."""
    y = fade(hp(y, cut), 0.003, 0.2)
    w = int(0.4 * SR)
    loud = max(np.sqrt(np.mean(y[i:i + w] ** 2)) for i in range(0, max(1, len(y) - w), w // 4))
    y = y * (10 ** (rms_db / 20) / (loud + 1e-9))
    if np.max(np.abs(y)) > peak:
        y = y * peak / np.max(np.abs(y))
    return y


cards = []  # (section, key, title, note, file)


def add(section, key, title, note, y=None, src=None):
    fn = "%s_%s.wav" % (section, key)
    if src:
        shutil.copyfile(src, os.path.join(OUT, fn))
    else:
        sf.write(os.path.join(OUT, fn), y.astype(np.float32), SR, subtype="PCM_16")
    cards.append((section, key, title, note, fn))


# ------------------------------------------------ Voltaj R adayları (gerçek kayıtlardan)
crackle = lp(hp(sci("computerNoise_002")[:int(0.7 * SR)], 900), 5000) * np.exp(-np.arange(int(0.7 * SR)) / SR / 0.18)

add("vol", "A", "Elektrik alanı", "Yükselen elektrik vınlaması, ardından yumuşak bir patlama.",
    level(mix((sci("forceField_002"), 1.0, 0), (sci("explosionCrunch_002"), 0.8, 0.18), (sci("laserRetro_000"), 0.25, 0.18))))
add("vol", "B", "Yıldırım çakması", "Kısa bir şimşek çatırtısı ve elektrik kuyruğu.",
    level(mix((sci("laserRetro_003"), 0.5, 0), (hp(sci("laserLarge_002"), 220), 1.0, 0.02), (fade(sci("forceField_001"), 0.02, 0.5), 0.5, 0.1), (crackle, 0.6, 0.05)), 150))
add("vol", "C", "Sade vınlama", "Sadece elektrik vınlaması; patlama yok, en yumuşağı.",
    level(fade(sci("forceField_004"), 0.05, 0.45), 120))
add("vol", "D", "Elektrik patlaması", "Patlama ve etrafa saçılan kıvılcım çıtırtısı.",
    level(mix((sci("explosionCrunch_002"), 1.0, 0), (sci("laserRetro_001"), 0.35, 0), (crackle, 0.7, 0.03))))
add("vol", "E", "Kilise çanı + elektrik", "Metal çan vuruşu ve elektrik vınlaması (gotik kilise arenasına uygun).",
    level(mix((imp("impactBell_heavy_001"), 1.0, 0), (fade(sci("forceField_000"), 0.02, 0.5), 0.55, 0), (sci("laserRetro_002"), 0.25, 0)), 140))
old = os.path.join(OLD, "ult_cast.wav")
if os.path.exists(old):
    add("vol", "F", "Eski ses (önceki paket)", "Bu oturumdan önce oyunda olan R sesi, aynı yüksekliğe getirildi.", level(load(old)))
cur = os.path.join(GAME, "ult_cast_vol.wav")
if os.path.exists(cur):
    add("vol", "G", "Şu anki (beğenmediğin)", "Son build'deki Voltaj R sesi, aynı yüksekliğe getirildi.", level(load(cur)))

# ------------------------------------------------ "bam bam" hangisi? (oyundaki halleriyle, dokunulmadan)
for key, name, title in [("1", "hit_light_tok", "Tokmak vuruşu"), ("2", "hit_heavy_tok", "Tokmak ağır vuruşu"),
                         ("3", "hit_heavy", "Genel ağır vuruş (yetenekler)"), ("4", "slam", "Yere vurma"),
                         ("5", "hit_light_vol", "Voltaj vuruşu"), ("6", "hit_light_sir", "Siren vuruşu"),
                         ("7", "step", "Ayak sesi"), ("8", "land", "Yere iniş"), ("9", "zap_big", "Yıldırım (Voltaj R'deki 6 çakma)")]:
    p = os.path.join(GAME, name + ".wav")
    if os.path.exists(p):
        add("bam", key, title, name + ".wav", src=p)

# ------------------------------------------------ page
def embed(fn):
    """The sound inside the page itself, so it plays wherever the page is opened."""
    with open(os.path.join(OUT, fn), "rb") as f:
        return "data:audio/wav;base64," + base64.b64encode(f.read()).decode("ascii")


def section(sec, head, sub):
    out = ['<h2>%s</h2><p class="sub">%s</p><div class="grid">' % (head, sub)]
    for s, key, title, note, fn in cards:
        if s != sec:
            continue
        out.append('<div class="card"><div class="key">%s</div><div class="body"><b>%s</b><span>%s</span>'
                   '<audio controls preload="auto" src="%s"></audio></div></div>' % (key, html.escape(title), html.escape(note), embed(fn)))
    out.append("</div>")
    return "\n".join(out)


page = """<!DOCTYPE html>
<html lang="tr"><head><meta charset="utf-8"><title>GRAVEMOSH ses stüdyosu</title>
<style>
body{margin:0;padding:28px 36px;background:#120d12;color:#eee;font:15px/1.45 system-ui,Segoe UI,sans-serif}
h1{margin:0 0 4px;font-size:24px;letter-spacing:.04em;color:#ff4a5c}
h2{margin:30px 0 2px;font-size:18px}
.sub{margin:0 0 12px;color:#b9a9b9}
.grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(330px,1fr));gap:12px}
.card{display:flex;gap:12px;background:#1f171f;border:1px solid #3a2a3a;border-radius:10px;padding:12px}
.key{flex:none;width:38px;height:38px;border-radius:8px;background:#ff4a5c;color:#120d12;font-weight:800;font-size:20px;
display:flex;align-items:center;justify-content:center}
.body{display:flex;flex-direction:column;gap:6px;min-width:0}.body span{color:#b9a9b9;font-size:13px}
audio{width:100%%;height:34px}
.warn{background:#2a1d10;border:1px solid #6b4a1d;border-radius:8px;padding:10px 12px;color:#f0d2a6;margin-top:12px}
</style></head><body>
<h1>GRAVEMOSH ses stüdyosu</h1>
<p class="sub">Oyuna hiçbir şey konmadı. Dinle, beğendiğinin harfini/numarasını yaz; sadece onu oyuna koyacağım.</p>
<div class="warn">Önce bilgisayar sesini kıs. Voltaj R adaylarının hepsi aynı yüksekliğe ayarlandı ve alt bas kesildi.</div>
%s
%s
</body></html>""" % (section("vol", "Voltaj R (özel) sesi — adaylar",
                              "A–E gerçek kayıtlardan (Kenney, CC0). F eski ses, G şu anki. Hiçbirini beğenmezsen söyle, onu da bırakırım."),
                      section("bam", "“Bam bam” hangisi?", "Oyundaki halleriyle. Rahatsız eden numaraları yaz; onları kısarım veya değiştiririm."))
with open(os.path.join(OUT, "index.html"), "w", encoding="utf-8") as f:
    f.write(page)
print("OK", len(cards), "ses")
