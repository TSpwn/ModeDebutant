# -*- coding: utf-8 -*-
"""Logo final « Beginner Mode » (Mode Débutant) : lunette sur monture équatoriale dans l'anneau des 6 étapes.

Script autonome (Pillow seulement). Les formes sont décrites UNE fois ; le script
en tire logo.svg ET les PNG, qui sont donc identiques.

  - badge carré arrondi bleu nuit (#0F1A33) avec trois petites étoiles de fond ;
  - anneau turquoise de 6 segments à bouts ronds = les 6 étapes de « Ma soirée » ;
  - au centre, en blanc : une lunette sur monture équatoriale (tête de monture,
    barre + contrepoids perpendiculaires au tube) posée sur deux pieds.
Le symbole est dessiné en 4x puis réduit avec LANCZOS (anticrénelage).

Usage : python Outils/logo/rendu_logo.py
Écrit dans Images/ : logo.svg, logo-512.png, logo-128.png, banniere.png
(les tailles 64/32 et l'aperçu de contrôle restent dans Outils/logo/, hors dépôt)
"""
import math
import os
import random
from PIL import Image, ImageDraw, ImageFont

ICI = os.path.dirname(os.path.abspath(__file__))
IMAGES = os.path.join(ICI, "..", "..", "Images")
POLICES = "C:/Windows/Fonts/"

# --- Palette (fenêtre « Ma soirée ») ----------------------------------------
NUIT = "#070B18"
CARTE = "#0F1A33"
TEXTE = "#F1F4FB"
TURQUOISE = "#2DD4BF"
GRIS_ETOILE = "#5B6B8C"
CLAIR = "#F3F4F6"
BLANC, FOND = TEXTE, CARTE

# --- Badge, étoiles de fond, anneau (repère 512 x 512) -----------------------
BADGE_RX = 112
PETITES = [(104, 100, 9), (440, 112, 6), (420, 440, 7)]
ANNEAU_R, ANNEAU_EP = 150, 40       # rayon de l'axe des segments, épaisseur
SEG_DEBUT, SEG_ANGLE, SEG_PAS = -76.5, 33, 60   # degrés, 0 = 3 h, sens horaire
PORTEE = 116      # le dessin central reste à 116 du centre (bord intérieur de l'anneau : 130)
JOUR = 10         # liseré couleur du badge qui décolle une pièce de ce qu'elle recouvre

# --- Formes du centre ----------------------------------------------------------
# ("cercle", cx, cy, r, couleur)
# ("rect", u0, v0, u1, v1, rx, angle, tx, ty, couleur)  rectangle arrondi en
#        coordonnées locales, tourné de « angle » degrés puis déplacé en (tx, ty)
# ("trait", x1, y1, x2, y2, epaisseur, couleur)          bouts ronds


def piece(u0, v0, u1, v1, rx, angle, tx, ty, couleur, jour=0):
    formes = []
    if jour:
        formes.append(("rect", u0 - jour, v0 - jour, u1 + jour, v1 + jour, rx + jour,
                       angle, tx, ty, FOND))
    formes.append(("rect", u0, v0, u1, v1, rx, angle, tx, ty, couleur))
    return formes


# Lunette pointée vers le haut à droite (-40°). L'axe de déclinaison est
# perpendiculaire au tube : la barre de contrepoids part de la tête vers le bas
# à droite, assez loin pour laisser un vrai vide entre le contrepoids et le pied droit.
ANGLE = -40
_axe = (math.cos(math.radians(ANGLE)), math.sin(math.radians(ANGLE)))
_normale = (-_axe[1], _axe[0])                    # vers le bas à droite
TETE = (256, 250)
TX, TY = TETE[0] - 62 * _normale[0], TETE[1] - 62 * _normale[1]       # centre du tube
CP = (TETE[0] + 106 * _normale[0], TETE[1] + 106 * _normale[1])          # contrepoids
CENTRE_BRUT = [
    ("trait", 256, 262, 178, 340, 30, BLANC),             # pied gauche
    ("trait", 256, 262, 222, 360, 30, BLANC),             # pied droit (penché à gauche)
    ("cercle", CP[0], CP[1], 27 + JOUR, FOND),            # liseré du contrepoids
    ("trait", TETE[0], TETE[1], CP[0], CP[1], 22, BLANC), # barre de contrepoids
    ("cercle", CP[0], CP[1], 27, BLANC),                  # contrepoids
    ("rect", -30, -30, 30, 30, 14, ANGLE, TETE[0], TETE[1], BLANC),   # tête de monture
]
CENTRE_BRUT += piece(-74, -34, 46, 34, 34, ANGLE, TX, TY, BLANC, jour=JOUR)   # tube
CENTRE_BRUT += piece(34, -42, 80, 42, 15, ANGLE, TX, TY, BLANC)               # pare-buée
CENTRE_BRUT += piece(-102, -20, -64, 20, 9, ANGLE, TX, TY, BLANC)             # oculaire


# --- Géométrie -----------------------------------------------------------------
def tourne(u, v, angle, tx, ty):
    """Rotation SVG (y vers le bas) puis translation."""
    a = math.radians(angle)
    return (tx + u * math.cos(a) - v * math.sin(a), ty + u * math.sin(a) + v * math.cos(a))


def rect_arrondi_points(u0, v0, u1, v1, rx, n=12):
    coins = [(u1 - rx, v0 + rx, -90), (u1 - rx, v1 - rx, 0),
             (u0 + rx, v1 - rx, 90), (u0 + rx, v0 + rx, 180)]
    pts = []
    for cx, cy, a0 in coins:
        for i in range(n + 1):
            a = math.radians(a0 + 90 * i / n)
            pts.append((cx + rx * math.cos(a), cy + rx * math.sin(a)))
    return pts


def _autour(x, y, r):
    return [(x + r * math.cos(a / 8 * math.pi), y + r * math.sin(a / 8 * math.pi)) for a in range(16)]


def points_formes(formes):
    """Points du contour des formes visibles (les liserés sont ignorés)."""
    pts = []
    for fo in formes:
        if fo[-1] == FOND:
            continue
        if fo[0] == "cercle":
            pts += _autour(fo[1], fo[2], fo[3])
        elif fo[0] == "trait":
            _, x1, y1, x2, y2, w, _ = fo
            pts += _autour(x1, y1, w / 2) + _autour(x2, y2, w / 2)
        elif fo[0] == "rect":
            _, u0, v0, u1, v1, rx, a, tx, ty, _ = fo
            pts += [tourne(u, v, a, tx, ty) for u, v in rect_arrondi_points(u0, v0, u1, v1, rx, 6)]
    return pts


def transformer(formes, s, dx, dy):
    """(x, y) -> (s*x + dx, s*y + dy) sur toutes les formes."""
    T = lambda x, y: (round(s * x + dx, 2), round(s * y + dy, 2))
    sortie = []
    for fo in formes:
        if fo[0] == "cercle":
            sortie.append(("cercle", *T(fo[1], fo[2]), round(fo[3] * s, 2), fo[4]))
        elif fo[0] == "trait":
            _, x1, y1, x2, y2, w, c = fo
            sortie.append(("trait", *T(x1, y1), *T(x2, y2), round(w * s, 2), c))
        elif fo[0] == "rect":
            _, u0, v0, u1, v1, rx, a, tx, ty, c = fo
            sortie.append(("rect", round(u0 * s, 2), round(v0 * s, 2), round(u1 * s, 2),
                           round(v1 * s, 2), round(rx * s, 2), a, *T(tx, ty), c))
    return sortie


def ajuster(formes):
    """Centre le dessin sur (256, 256) et l'agrandit jusqu'à PORTEE."""
    pts = points_formes(formes)
    xs, ys = [p[0] for p in pts], [p[1] for p in pts]
    formes = transformer(formes, 1, 256 - (min(xs) + max(xs)) / 2, 256 - (min(ys) + max(ys)) / 2)
    s = PORTEE / max(math.hypot(x - 256, y - 256) for x, y in points_formes(formes))
    return transformer(formes, s, 256 * (1 - s), 256 * (1 - s))


CENTRE = ajuster(CENTRE_BRUT)


def segments():
    """Début et fin (centres des bouts ronds) des 6 segments de l'anneau."""
    p = lambda a: (256 + ANNEAU_R * math.cos(math.radians(a)),
                   256 + ANNEAU_R * math.sin(math.radians(a)))
    return [(p(SEG_DEBUT + i * SEG_PAS), p(SEG_DEBUT + i * SEG_PAS + SEG_ANGLE),
             SEG_DEBUT + i * SEG_PAS) for i in range(6)]


# --- SVG -------------------------------------------------------------------------
def f(v):
    return ("%.2f" % v).rstrip("0").rstrip(".")


def svg_forme(fo):
    if fo[0] == "cercle":
        _, cx, cy, r, c = fo
        return f'<circle cx="{f(cx)}" cy="{f(cy)}" r="{f(r)}" fill="{c}"/>'
    if fo[0] == "trait":
        _, x1, y1, x2, y2, w, c = fo
        return (f'<line x1="{f(x1)}" y1="{f(y1)}" x2="{f(x2)}" y2="{f(y2)}" stroke="{c}" '
                f'stroke-width="{f(w)}" stroke-linecap="round"/>')
    _, u0, v0, u1, v1, rx, ang, tx, ty, c = fo
    return (f'<rect x="{f(u0)}" y="{f(v0)}" width="{f(u1 - u0)}" height="{f(v1 - v0)}" '
            f'rx="{f(rx)}" fill="{c}" transform="translate({f(tx)} {f(ty)}) rotate({f(ang)})"/>')


def ecrire_svg(chemin):
    etoiles = "\n".join(f'    <circle cx="{x}" cy="{y}" r="{r}"/>' for x, y, r in PETITES)
    centre = "\n".join("    " + svg_forme(fo) for fo in CENTRE)
    segs = "\n".join(f'    <path d="M{f(a[0])} {f(a[1])}A{ANNEAU_R} {ANNEAU_R} 0 0 1 {f(b[0])} {f(b[1])}"/>'
                     for a, b, _ in segments())
    svg = f'''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 512 512" width="512" height="512">
  <title>Beginner Mode</title>
  <!-- Badge : bleu nuit des cartes de « Ma soirée » -->
  <rect width="512" height="512" rx="{BADGE_RX}" fill="{CARTE}"/>
  <!-- Trois étoiles de fond, discrètes -->
  <g fill="{GRIS_ETOILE}">
{etoiles}
  </g>
  <!-- Lunette sur monture équatoriale (les formes {FOND} sont des liserés qui séparent les pièces) -->
  <g>
{centre}
  </g>
  <!-- Les 6 étapes de la soirée, en anneau (rayon {ANNEAU_R}, segments de {SEG_ANGLE}° tous les {SEG_PAS}°) -->
  <g fill="none" stroke="{TURQUOISE}" stroke-width="{ANNEAU_EP}" stroke-linecap="round">
{segs}
  </g>
</svg>
'''
    with open(chemin, "w", encoding="utf-8") as fh:
        fh.write(svg)


# --- Pillow ----------------------------------------------------------------------
def _disque(d, x, y, r, c):
    d.ellipse([x - r, y - r, x + r, y + r], fill=c)


def _trait(d, p, q, w, c):
    (x1, y1), (x2, y2) = p, q
    L = math.hypot(x2 - x1, y2 - y1) or 1
    nx, ny = -(y2 - y1) / L * w / 2, (x2 - x1) / L * w / 2
    d.polygon([(x1 + nx, y1 + ny), (x2 + nx, y2 + ny), (x2 - nx, y2 - ny), (x1 - nx, y1 - ny)], fill=c)
    _disque(d, x1, y1, w / 2, c)
    _disque(d, x2, y2, w / 2, c)


def _arc(d, cx, cy, r, w, a0, a1, c, n=90):
    ext, inte = [], []
    for i in range(n + 1):
        a = math.radians(a0 + (a1 - a0) * i / n)
        ext.append((cx + (r + w / 2) * math.cos(a), cy + (r + w / 2) * math.sin(a)))
        inte.append((cx + (r - w / 2) * math.cos(a), cy + (r - w / 2) * math.sin(a)))
    d.polygon(ext + inte[::-1], fill=c)
    for a in (a0, a1):
        a = math.radians(a)
        _disque(d, cx + r * math.cos(a), cy + r * math.sin(a), w / 2, c)


def dessiner(d, k):
    d.rounded_rectangle([0, 0, 512 * k - 1, 512 * k - 1], radius=BADGE_RX * k, fill=CARTE)
    for x, y, r in PETITES:
        _disque(d, x * k, y * k, r * k, GRIS_ETOILE)
    for fo in CENTRE:
        if fo[0] == "cercle":
            _disque(d, fo[1] * k, fo[2] * k, fo[3] * k, fo[4])
        elif fo[0] == "trait":
            _, x1, y1, x2, y2, w, c = fo
            _trait(d, (x1 * k, y1 * k), (x2 * k, y2 * k), w * k, c)
        else:
            _, u0, v0, u1, v1, rx, a, tx, ty, c = fo
            pts = [tourne(u, v, a, tx, ty) for u, v in rect_arrondi_points(u0, v0, u1, v1, rx)]
            d.polygon([(x * k, y * k) for x, y in pts], fill=c)
    for _, _, a0 in segments():
        _arc(d, 256 * k, 256 * k, ANNEAU_R * k, ANNEAU_EP * k, a0, a0 + SEG_ANGLE, TURQUOISE)


def symbole(taille, sur=4):
    grand = taille * sur
    img = Image.new("RGBA", (grand, grand), (0, 0, 0, 0))
    dessiner(ImageDraw.Draw(img), grand / 512)
    return img.resize((taille, taille), Image.LANCZOS)


# Le fond de la bannière : le coucher de soleil de la fenêtre (Theme/PaletteSoiree.xaml)
SOIR = [(0, "#22336F"), (.45, "#3E3F8E"), (.72, "#6A4A8E"), (1, "#F0A06A")]
COLLINES = [("#4F4387", 520, 26, .6), ("#302D66", 575, 18, 2.6)]
AMBRE = "#FFC85C"


def rvb(c):
    return tuple(int(c[i:i + 2], 16) for i in (1, 3, 5))


def coucher(w, h, s):
    img = Image.new("RGBA", (w * s, h * s))
    d = ImageDraw.Draw(img)
    for y in range(h * s):
        p = y / (h * s)
        k = max(i for i in range(len(SOIR) - 1) if SOIR[i][0] <= p)
        (a, ca), (b, cb) = SOIR[k], SOIR[k + 1]
        t = (p - a) / (b - a)
        d.line((0, y, w * s, y), fill=tuple(round(u + (v - u) * t) for u, v in zip(rvb(ca), rvb(cb))))
    return img


def collines(img, w, h, s):
    d = ImageDraw.Draw(img)
    for couleur, crete, relief, depart in COLLINES:
        points = [(0, h * s)]
        for x in range(0, w + 1, 4):
            v = depart + x / w * 5.2
            points.append((x * s, (crete + relief * (.7 * math.sin(v) + .3 * math.sin(2.3 * v + 1))) * s))
        d.polygon(points + [(w * s, h * s)], fill=couleur)


def ciel(img, n, graine, interdit=()):
    rnd = random.Random(graine)
    d = ImageDraw.Draw(img)
    w, h = img.size
    posees = 0
    while posees < n:
        x, y = rnd.uniform(0, w), rnd.uniform(0, h)
        if any(a < x < c and b < y < e for a, b, c, e in interdit):
            continue
        r = rnd.choice([1.0, 1.0, 1.2, 1.5, 1.5, 2.2]) * w / 1280
        d.ellipse([x - r, y - r, x + r, y + r], fill=(241, 244, 251, rnd.randint(40, 130)))
        posees += 1


def banniere():
    W, H, S = 1280, 640, 2
    cote, sx, sy = 360, 96, (H - 360) // 2
    x = sx + cote + 72
    fond = coucher(W, H, S)
    etoiles = Image.new("RGBA", fond.size)
    ciel(etoiles, 70, 7, interdit=[((sx - 20) * S, (sy - 20) * S, (sx + cote + 20) * S, (sy + cote + 20) * S),
                                (x * S, 190 * S, (W - 40) * S, 470 * S)])
    fond.alpha_composite(etoiles)
    collines(fond, W, H, S)
    img = fond.resize((W, H), Image.LANCZOS)
    img.alpha_composite(symbole(cote), (sx, sy))
    d = ImageDraw.Draw(img)
    place, taille = W - x - 64, 104
    while ImageFont.truetype(POLICES + "segoeuib.ttf", taille).getlength("Beginner Mode") > place:
        taille -= 2
    titre = ImageFont.truetype(POLICES + "segoeuib.ttf", taille)
    sous = ImageFont.truetype(POLICES + "segoeui.ttf", 31)
    d.text((x, 300), "Beginner Mode", font=titre, fill=TEXTE, anchor="ls")
    d.rounded_rectangle([x + 4, 330, x + 116, 338], radius=4, fill=AMBRE)
    d.text((x + 2, 392), "Astrophotography without the jargon", font=sous, fill=TEXTE, anchor="ls")
    d.text((x + 2, 436), "Mode Débutant — l'astrophoto sans jargon", font=sous, fill="#DCE2F6", anchor="ls")
    img.convert("RGB").save(os.path.join(IMAGES, "banniere.png"))


def apercu():
    tailles, marge, ecart = [512, 128, 64, 32], 48, 56
    W = marge * 2 + sum(tailles) + ecart * (len(tailles) - 1)
    bande = 512 + marge * 2
    img = Image.new("RGBA", (W, bande * 2), NUIT)
    ImageDraw.Draw(img).rectangle([0, bande, W, bande * 2], fill=CLAIR)
    for rang in range(2):
        x = marge
        for t in tailles:
            img.alpha_composite(symbole(t), (x, rang * bande + (bande - t) // 2))
            x += t + ecart
    img.convert("RGB").save(os.path.join(ICI, "apercu.png"))


if __name__ == "__main__":
    ecrire_svg(os.path.join(IMAGES, "logo.svg"))
    for t in (512, 128, 64, 32):
        symbole(t).save(os.path.join(IMAGES if t >= 128 else ICI, f"logo-{t}.png"))
    banniere()
    apercu()
    print("ok")
