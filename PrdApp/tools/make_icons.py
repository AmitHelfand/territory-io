"""Draws the Territory PRD app icon into the generated Android project (run after `npx cap add android`)."""
import os, shutil
from PIL import Image, ImageDraw

RES = "android/app/src/main/res"
SIZES = {"mdpi": 48, "hdpi": 72, "xhdpi": 96, "xxhdpi": 144, "xxxhdpi": 192}

def draw(n, round_icon=False):
    s = 4  # draw big, then shrink for smooth edges
    W = n * s
    im = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    green, white, red, grey = (29, 74, 48), (255, 255, 255), (226, 69, 42), (159, 180, 166)
    if round_icon:
        d.ellipse([0, 0, W - 1, W - 1], fill=green)
    else:
        d.rounded_rectangle([0, 0, W - 1, W - 1], radius=int(W * 0.22), fill=green)
    k = W / 256
    r = lambda x0, y0, x1, y1: [int(x0 * k), int(y0 * k), int(x1 * k), int(y1 * k)]
    d.rounded_rectangle(r(66, 44, 190, 212), radius=int(14 * k), fill=white)
    d.rectangle(r(84, 72, 172, 86), fill=red)
    for y in (102, 126):
        d.rectangle(r(84, y, 172, y + 9), fill=grey)
    d.rectangle(r(84, 150, 140, 159), fill=grey)
    d.ellipse(r(150, 160, 206, 216), fill=red)
    return im.resize((n, n), Image.LANCZOS)

for folder, n in SIZES.items():
    path = os.path.join(RES, "mipmap-" + folder)
    os.makedirs(path, exist_ok=True)
    draw(n).save(os.path.join(path, "ic_launcher.png"))
    draw(n).save(os.path.join(path, "ic_launcher_foreground.png"))
    draw(n, True).save(os.path.join(path, "ic_launcher_round.png"))
# Use the plain icons above instead of Capacitor's default adaptive icon.
shutil.rmtree(os.path.join(RES, "mipmap-anydpi-v26"), ignore_errors=True)
print("Icons written")
