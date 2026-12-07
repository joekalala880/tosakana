"""TOSAKANA: 100 original placeholder billboard designs (made-up brands only, no real company).
Each design: brand name, a Lingala slogan with a French or English line, the brand's colors, simple Kinshasa
graphics (the river, the sun, a pirogue, a skyline, a wax-print pattern). Made by code, so we own them.
Output: <out>/ad_000.jpg ... ad_099.jpg (1920 x 640, a 3:1 billboard), campaign.json, contact_sheet.jpg
Usage: python3 make_placeholder_ads.py <out dir> [contact sheet path]
Note: rendered with macOS system fonts for review; re-render with an SIL Open Font License font before release."""
import json, math, os, random, sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter

W, H = 1920, 640
FONT_BOLD = "/System/Library/Fonts/Supplemental/Arial Black.ttf"
FONT_TEXT = "/System/Library/Fonts/Supplemental/Arial Bold.ttf"

# made-up brands: (name, category, colors (bg, accent, text), slogans [(lingala, french-or-english)])
BRANDS = [
    ("KIN MOBILE", "telecom", ("#d62828", "#fcbf49", "#ffffff"), [("Allo? Bolingo!", "Appelle la famille pour moins cher"), ("Sango ya sika, na téléphone na yo", "Internet rapide partout à Kin"), ("Kin mobile, Kin ya biso", "Le réseau de Kinshasa")]),
    ("BOLINGO NET", "telecom", ("#5a189a", "#ff9e00", "#ffffff"), [("Linga, benga, sangisa", "Love, call, share"), ("Data ebele, ntalo moke", "Plus de data, moins cher"), ("Bolingo ezali na réseau", "L'amour a du réseau")]),
    ("SANGO TELECOM", "telecom", ("#0077b6", "#90e0ef", "#ffffff"), [("Sango nyonso, ntango nyonso", "Toutes les nouvelles, tout le temps"), ("Benga ndeko na yo", "Call your brother today")]),
    ("BANQUE YA KIN", "bank", ("#1b4332", "#d4a373", "#ffffff"), [("Mbongo na yo, kimya na yo", "Votre argent en sécurité"), ("Bomba, kola, longa", "Épargnez, grandissez, réussissez"), ("Banque ya bato ya Kin", "La banque des Kinois")]),
    ("LISANGA BANK", "bank", ("#003049", "#f77f00", "#ffffff"), [("Lisanga ezali makasi", "Ensemble, on avance"), ("Crédit mpo na mosala na yo", "Un crédit pour votre commerce")]),
    ("MBOTE YA SIKA", "drink", ("#f77f00", "#fcbf49", "#ffffff"), [("Mbote! Malili mpenza", "Ice-cold, Kinshasa style"), ("Mbote na moi ya Kin", "La fraîcheur du soleil de Kin")]),
    ("BIÈRE MALEBO", "drink", ("#7f5539", "#ddb892", "#ffffff"), [("Malebo, elengi ya bato ya Kin", "Pour les adultes. Avec modération."), ("Na nganda, na baninga", "Entre amis, avec modération.")]),
    ("FLEUVE ÉNERGIE", "fuel", ("#2b9348", "#eeef20", "#ffffff"), [("Kende malamu", "Roulez en sécurité"), ("Essence ya malamu, motuka ya kimya", "Du bon carburant pour votre voiture")]),
    ("SAPE NA KIN", "fashion", ("#000000", "#e9c46a", "#ffffff"), [("Lata malamu, tambola na lokumu", "Be the best dressed"), ("Elegance ya Matonge", "L'élégance de Matonge")]),
    ("MAMA NTEMBA", "food", ("#e76f51", "#f4a261", "#ffffff"), [("Pondu, fufu na mbisi", "Comme à la maison"), ("Kolia malamu, Ngiri-Ngiri", "Bien manger à Ngiri-Ngiri")]),
    ("TOSAKANA FM 243", "radio", ("#264653", "#2a9d8f", "#ffffff"), [("Rumba na ndombolo 24/24", "La radio de Kin"), ("Yoka miziki ya mboka", "Listen to the music of home")]),
    ("KIN TAXI", "transport", ("#ffd60a", "#000000", "#000000"), [("Kende epai nyonso na Kin", "Partout dans Kinshasa"), ("Taxi ya sika, ntalo ya malamu", "Fair prices, new taxis")]),
    ("NDAKO MALAMU", "real estate", ("#6d597a", "#e56b6f", "#ffffff"), [("Ndako na yo, mokili na yo", "Votre maison, votre avenir")]),
    ("LIKELEMBA PLUS", "mobile money", ("#118ab2", "#06d6a0", "#ffffff"), [("Tinda mbongo na mbalakaka", "Envoyez de l'argent en un clic"), ("Likelemba ya sika", "L'épargne entre amis, en sécurité")]),
    ("ETUMBA YA KIN", "boxing event", ("#9d0208", "#ffba08", "#ffffff"), [("Etumba makasi lobi na mpokwa", "Grand combat ce samedi soir")]),
    ("FANS YA MBOKA", "football", ("#0466c8", "#f9c74f", "#ffffff"), [("Tolanda ekipe ya mboka!", "Allez, allez, tous au stade"), ("Mabele ya biso, motema ya biso", "Our land, our heart")]),
]
MOTIFS = ["river", "sun", "pirogue", "skyline", "wax", "stripes", "circles", "waves"]

def hexrgb(h):
    h = h.lstrip("#"); return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))

def fit(draw, text, font_path, max_w, start):
    size = start
    while size > 18:
        f = ImageFont.truetype(font_path, size)
        if draw.textlength(text, font=f) <= max_w: return f
        size -= 4
    return ImageFont.truetype(font_path, 18)

def motif(draw, kind, accent, rnd):
    a = accent
    if kind == "river":
        for k in range(5):
            y = H - 60 - k * 26
            pts = [(x, y + 14 * math.sin(x / 120 + k)) for x in range(0, W + 1, 20)]
            draw.line(pts, fill=a + (110,), width=8)
    elif kind == "sun":
        cx, cy, r = W - 330, 230, 170
        draw.ellipse([cx - r, cy - r, cx + r, cy + r], fill=a + (200,))
        for k in range(16):
            ang = k * math.pi / 8
            draw.line([(cx + math.cos(ang) * (r + 20), cy + math.sin(ang) * (r + 20)), (cx + math.cos(ang) * (r + 70), cy + math.sin(ang) * (r + 70))], fill=a + (200,), width=10)
    elif kind == "pirogue":
        y = H - 120
        draw.polygon([(W - 760, y), (W - 160, y), (W - 260, y + 50), (W - 660, y + 50)], fill=a + (220,))
        draw.line([(W - 460, y), (W - 420, y - 160)], fill=a + (220,), width=10)
        for k in range(3): draw.line([(0, y + 70 + k * 14), (W, y + 70 + k * 14)], fill=a + (90,), width=5)
    elif kind == "skyline":
        x = W - 980
        while x < W:
            w = rnd.randint(60, 140); h = rnd.randint(120, 380)
            draw.rectangle([x, H - h, x + w, H], fill=a + (150,))
            for wy in range(H - h + 20, H - 20, 40):
                for wx in range(x + 12, x + w - 12, 28): draw.rectangle([wx, wy, wx + 12, wy + 18], fill=(255, 255, 255, 60))
            x += w + rnd.randint(4, 20)
    elif kind == "wax":
        for gx in range(W - 900, W, 120):
            for gy in range(0, H, 120):
                draw.ellipse([gx + 10, gy + 10, gx + 110, gy + 110], outline=a + (170,), width=10)
                draw.ellipse([gx + 40, gy + 40, gx + 80, gy + 80], fill=a + (170,))
    elif kind == "stripes":
        for k in range(-10, 30):
            x = W - 900 + k * 70
            draw.polygon([(x, 0), (x + 35, 0), (x - 165, H), (x - 200, H)], fill=a + (90,))
    elif kind == "circles":
        for _ in range(14):
            r = rnd.randint(30, 140); cx = rnd.randint(W - 900, W); cy = rnd.randint(0, H)
            draw.ellipse([cx - r, cy - r, cx + r, cy + r], outline=a + (150,), width=12)
    elif kind == "waves":
        for k in range(8):
            pts = [(x, 80 + k * 70 + 25 * math.sin(x / 90 + k * 0.7)) for x in range(W - 1000, W + 1, 15)]
            draw.line(pts, fill=a + (120,), width=10)

def make(i, rnd):
    name, cat, (bg, accent, fg), slogans = BRANDS[i % len(BRANDS)]
    lingala, second = slogans[(i // len(BRANDS)) % len(slogans)]
    kind = MOTIFS[(i * 7 + i // len(BRANDS)) % len(MOTIFS)]
    bgc, acc, fgc = hexrgb(bg), hexrgb(accent), hexrgb(fg)
    img = Image.new("RGB", (W, H), bgc)
    # a soft gradient so it is not flat
    grad = Image.new("L", (W, H))
    gd = ImageDraw.Draw(grad)
    for x in range(W): gd.line([(x, 0), (x, H)], fill=int(70 * x / W))
    img = Image.composite(Image.new("RGB", (W, H), tuple(max(0, c - 40) for c in bgc)), img, grad)
    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    motif(ImageDraw.Draw(layer), kind, acc, rnd)
    img = Image.alpha_composite(img.convert("RGBA"), layer)
    # a calm panel behind the text, so every slogan reads well over the pattern
    panel = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    ImageDraw.Draw(panel).rectangle([0, 0, 1230, H], fill=tuple(max(0, c - 55) for c in bgc) + (215,))
    img = Image.alpha_composite(img, panel)
    d = ImageDraw.Draw(img)
    # brand block
    d.rectangle([70, 70, 90, H - 70], fill=acc)
    f_brand = fit(d, name, FONT_BOLD, 1050, 120)
    d.text((130, 70), name, font=f_brand, fill=fgc)
    f_sl = fit(d, lingala, FONT_BOLD, 1060, 74)
    def lum(c): return 0.299 * c[0] + 0.587 * c[1] + 0.114 * c[2]
    sl_col = acc if abs(lum(acc) - lum(tuple(max(0, c - 55) for c in bgc))) > 90 else fgc
    d.text((130, 260), lingala, font=f_sl, fill=sl_col)
    f_2 = fit(d, second, FONT_TEXT, 1050, 48)
    d.text((130, 370), second, font=f_2, fill=fgc)
    tag = "Publicité fictive · TOSAKANA" if cat not in ("drink",) else "Publicité fictive · TOSAKANA · L'abus d'alcool est dangereux"
    d.text((130, H - 110), tag, font=ImageFont.truetype(FONT_TEXT, 26), fill=fgc + (180,))
    return img.convert("RGB"), {"id": f"ad_{i:03d}", "brand": name, "category": cat, "lingala": lingala, "line2": second, "motif": kind,
                                "colors": [bg, accent, fg], "placeholder": True}

def main(out, sheet=None):
    os.makedirs(out, exist_ok=True)
    rnd = random.Random(243)
    meta = []
    thumbs = []
    for i in range(100):
        img, m = make(i, rnd)
        img.save(os.path.join(out, m["id"] + ".jpg"), quality=86)
        meta.append(m); thumbs.append(img.resize((480, 160)))
    json.dump({"campaign": "placeholder", "real_brands": False, "slot_types": ["billboard", "screen"], "creatives": meta},
              open(os.path.join(out, "campaign.json"), "w"), ensure_ascii=False, indent=1)
    if sheet:
        cols, rows = 5, 20
        cs = Image.new("RGB", (cols * 490 + 10, rows * 170 + 10), (24, 24, 24))
        for k, t in enumerate(thumbs): cs.paste(t, (10 + (k % cols) * 490, 10 + (k // cols) * 170))
        cs.save(sheet, quality=85)
    print(f"{len(meta)} designs, {len(BRANDS)} brands, {len(MOTIFS)} motifs -> {out}")

if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2] if len(sys.argv) > 2 else None)
