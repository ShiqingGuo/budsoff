"""Generates the app and tray icons into src/BudsOff/Assets.

Run: python3 tools/make_icons.py   (needs Pillow). The .ico files are committed, so the build doesn't need Python.
Shapes are drawn on a 24-unit grid (like Material Symbols) at high resolution, then downscaled per size.
"""
import os
from PIL import Image, ImageDraw

OUT = os.path.join(os.path.dirname(__file__), "..", "src", "BudsOff", "Assets")
SS = 64  # supersampling: pixels per grid unit when drawing

BLUE = (11, 87, 208, 255)        # Material 3 primary (seed #0B57D0)
BLUE_DARK = (168, 199, 250, 255)  # primary for dark surfaces
GREY_LIGHT = (68, 71, 70, 255)    # on light taskbar
GREY_DARK = (196, 199, 197, 255)  # on dark taskbar
WHITE = (255, 255, 255, 255)


def headphones(d, color, s, ox=0.0, oy=0.0, scale=1.0):
    """Material-style headphones on a 24 grid: a 9-radius band and two rounded cups."""
    u = lambda v: v * s * scale
    cx, cy = ox + u(12), oy + u(12)
    r_out, r_in = u(9), u(7)
    # Band: upper half ring.
    d.pieslice([cx - r_out, cy - r_out, cx + r_out, cy + r_out], 180, 360, fill=color)
    d.pieslice([cx - r_in, cy - r_in, cx + r_in, cy + r_in], 180, 360, fill=(0, 0, 0, 0))
    # Band sides going down to the cups.
    d.rectangle([cx - r_out, cy, cx - r_in, cy + u(2)], fill=color)
    d.rectangle([cx + r_in, cy, cx + r_out, cy + u(2)], fill=color)
    # Cups.
    rad = u(2)
    d.rounded_rectangle([ox + u(3), oy + u(13), ox + u(9), oy + u(21)], rad, fill=color)
    d.rounded_rectangle([ox + u(15), oy + u(13), ox + u(21), oy + u(21)], rad, fill=color)


def slash(img, color, s):
    """Diagonal 'off' bar with a transparent gap on one side, so it reads at 16 px."""
    gap = Image.new("L", img.size, 0)
    ImageDraw.Draw(gap).line([(s * 2.0, s * 0.5), (s * 23.5, s * 22.0)], fill=255, width=int(s * 4.6))
    clear = Image.new("RGBA", img.size, (0, 0, 0, 0))
    img.paste(clear, (0, 0), gap)
    ImageDraw.Draw(img).line([(s * 2.6, s * 2.6), (s * 21.4, s * 21.4)], fill=color, width=int(s * 2.2))


def glyph(color, off):
    size = 24 * SS
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    headphones(ImageDraw.Draw(img), color, SS)
    if off:
        slash(img, color, SS)
    return img


def app_master():
    size = 24 * SS
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([SS * 1, SS * 1, SS * 23, SS * 23], SS * 6, fill=BLUE)
    # Draw the glyph on its own layer: its hollow parts must not punch through the background.
    layer = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    headphones(ImageDraw.Draw(layer), WHITE, SS, ox=SS * 4.2, oy=SS * 4.6, scale=0.65)
    img.alpha_composite(layer)
    return img


def save_ico(master, name, sizes):
    frames = [master.resize((n, n), Image.LANCZOS) for n in sizes]
    path = os.path.join(OUT, name)
    frames[-1].save(path, format="ICO", sizes=[(n, n) for n in sizes], append_images=frames[:-1])
    return path


def main():
    os.makedirs(OUT, exist_ok=True)
    tray_sizes = [16, 20, 24, 32, 40, 48, 64]
    save_ico(app_master(), "app.ico", [16, 20, 24, 32, 40, 48, 64, 128, 256])
    app_master().resize((512, 512), Image.LANCZOS).save(os.path.join(OUT, "app-512.png"))
    # Tray: *-light.ico is for a light taskbar (dark glyph), *-dark.ico for a dark taskbar.
    save_ico(glyph(BLUE, False), "tray-on-light.ico", tray_sizes)
    save_ico(glyph(BLUE_DARK, False), "tray-on-dark.ico", tray_sizes)
    save_ico(glyph(GREY_LIGHT, True), "tray-off-light.ico", tray_sizes)
    save_ico(glyph(GREY_DARK, True), "tray-off-dark.ico", tray_sizes)


if __name__ == "__main__":
    main()
