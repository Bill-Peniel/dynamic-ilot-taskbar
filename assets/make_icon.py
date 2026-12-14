"""Draws the Ilot logo and writes ilot.ico, ilot.png and the installer images. Needs Pillow."""
from PIL import Image, ImageChops, ImageDraw, ImageFilter

S = 1024  # drawing size, downsampled afterwards
VIOLET, BLUE, CYAN = (124, 58, 237), (59, 91, 246), (6, 200, 222)


def lerp(a, b, t):
    return tuple(round(x + (y - x) * t) for x, y in zip(a, b))


def gradient(size):
    """Diagonal violet -> blue -> cyan."""
    small = Image.new("RGB", (128, 128))
    for y in range(128):
        for x in range(128):
            t = (x * 0.45 + y * 0.9) / (127 * 1.35)
            small.putpixel((x, y), lerp(VIOLET, BLUE, t * 2) if t < 0.5 else lerp(BLUE, CYAN, t * 2 - 1))
    return small.resize((size, size), Image.BICUBIC).convert("RGBA")


def pill_mask(cx, cy, w, h, blur=0):
    m = Image.new("L", (S, S), 0)
    ImageDraw.Draw(m).rounded_rectangle((cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2), h / 2, fill=255)
    return m.filter(ImageFilter.GaussianBlur(blur)) if blur else m


def squircle_mask():
    m = Image.new("L", (S * 2, S * 2), 0)
    n, r, c = 5, S * 0.965, S
    d = ImageDraw.Draw(m)
    for y in range(S * 2):
        v = abs((y + 0.5 - c) / r)
        if v < 1:
            half = r * (1 - v**n) ** (1 / n)
            d.line((c - half, y, c + half, y), fill=255)
    return m.resize((S, S), Image.LANCZOS)


def paint(img, mask, color, opacity=1.0):
    layer = Image.new("RGBA", (S, S), color + (0,))
    layer.putalpha(mask.point(lambda v: round(v * opacity)))
    return Image.alpha_composite(img, layer)


def logo(simple=False):
    """simple: bolder shapes for the 16-24 px sizes."""
    img = gradient(S)
    # Soft light from above
    img = paint(img, pill_mask(S * 0.5, S * 0.02, S * 0.9, S * 0.42, 110), (255, 255, 255), 0.30)

    cy, w, h = (0.40, 0.74, 0.30) if simple else (0.405, 0.66, 0.235)
    # Reflections on the water, narrower and fainter as they go down
    rows = [(0.70, 0.50, 0.085, 0.85)] if simple else [(0.625, 0.50, 0.052, 0.85), (0.727, 0.34, 0.046, 0.55), (0.818, 0.19, 0.040, 0.32)]
    for y, rw, rh, o in rows:
        img = paint(img, pill_mask(S * 0.5, S * y, S * rw, S * rh), (255, 255, 255), o)

    # The island
    if not simple:
        img = paint(img, pill_mask(S * 0.5, S * (cy + 0.035), S * w, S * h, 34), (10, 8, 60), 0.55)
    img = paint(img, pill_mask(S * 0.5, S * cy, S * w, S * h), (9, 9, 16))
    if not simple:
        rim = ImageChops.subtract(pill_mask(S * 0.5, S * cy, S * w, S * h), pill_mask(S * 0.5, S * (cy + 0.006), S * (w - 0.008), S * (h - 0.004)))
        img = paint(img, rim, (255, 255, 255), 0.5)

    # A lit window on the left, a little equalizer on the right
    r = h * (0.46 if simple else 0.42)
    img = paint(img, pill_mask(S * (0.5 - w / 2 + h / 2), S * cy, S * r, S * r), CYAN)
    if simple:
        bars = [(0.0, 0.42), (1.0, 0.62)]
        step, bw, x0 = 0.115, 0.062, 0.655
    else:
        bars = [(0.0, 0.30), (1.0, 0.54), (2.0, 0.40)]
        step, bw, x0 = 0.056, 0.030, 0.612
    for i, bh in bars:
        img = paint(img, pill_mask(S * (x0 + i * step), S * cy, S * bw, S * max(bw, bh * h)), (255, 255, 255))

    img.putalpha(squircle_mask())
    return img


def installer_side(full, w, h):
    """Left panel of the wizard."""
    img = gradient(max(w, h)).resize((w, h)).convert("RGB")
    dark = Image.new("RGB", (w, h), (9, 9, 22))
    img = Image.blend(img, dark, 0.72)
    icon = full.resize((round(w * 0.56),) * 2, Image.LANCZOS)
    img.paste(icon, ((w - icon.width) // 2, round(h * 0.30)), icon)
    return img


if __name__ == "__main__":
    full, small = logo(), logo(simple=True)
    full.resize((512, 512), Image.LANCZOS).save("ilot.png")
    sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
    frames = [(small if s <= 24 else full).resize((s, s), Image.LANCZOS) for s in sizes]
    frames[-1].save("ilot.ico", format="ICO", sizes=[(s, s) for s in sizes], append_images=frames[:-1])
    installer_side(full, 328, 628).save("wizard-side.bmp")
    top = Image.new("RGB", (110, 110), "white")
    icon = full.resize((104, 104), Image.LANCZOS)
    top.paste(icon, (3, 3), icon)
    top.save("wizard-top.bmp")
