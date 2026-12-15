import math
import os
from PIL import Image, ImageDraw, ImageFont

ASSETS = r'C:\Users\MAXXXX\.gemini\antigravity\brain\7b6a2408-93d0-41b5-81e5-3d3d7684d93f\scratch\elenx_build\elenx_assets'

def render_grey_splash(path: str, w: int, h: int, with_logo: bool):
    img = Image.new('RGB', (w, h))
    px = img.load()
    # Soft matte neutral-grey gradient + smooth full-width waves (zero glaring white, zero cutoff seams)
    for y in range(h):
        ny = y / h
        for x in range(w):
            nx = x / w
            t = 0.55 * nx + 0.45 * ny
            r = int(204 - 26 * t)
            g = int(210 - 25 * t)
            b = int(218 - 22 * t)

            # Diagonal subtle hairline grid
            d = (x - y * 0.35) % 140
            if d < 1.2:
                r, g, b = r - 6, g - 5, b - 4

            # Smooth vertical wave across center-right
            wx1 = 0.58 + 0.045 * math.sin(ny * math.pi * 1.25 + 0.4)
            if nx > wx1:
                r = int(r * 0.78 + 184 * 0.22)
                g = int(g * 0.78 + 191 * 0.22)
                b = int(b * 0.78 + 201 * 0.22)

            # Smooth bottom wave spanning entire width (higher on right, gentle lower on left)
            wy2 = 0.77 - 0.14 * nx + 0.04 * math.sin(nx * math.pi * 2.1 + 0.8)
            if ny > wy2:
                r = int(r * 0.68 + 142 * 0.32)
                g = int(g * 0.68 + 151 * 0.32)
                b = int(b * 0.68 + 164 * 0.32)

            px[x, y] = (max(0, min(255, r)), max(0, min(255, g)), max(0, min(255, b)))

    if with_logo:
        # Render supersampled 4x badge so edges & E are razor crisp
        scale = 4
        bsz = 88 if w >= 1000 else 76
        pad = 16
        bw = (bsz + pad * 2) * scale
        badge = Image.new('RGBA', (bw, bw), (0, 0, 0, 0))
        bd = ImageDraw.Draw(badge)
        ox = oy = pad * scale
        s_bsz = bsz * scale
        bd.rounded_rectangle([ox + 8, oy + 12, ox + s_bsz + 8, oy + s_bsz + 12], radius=22 * scale, fill=(100, 110, 124, 90))
        bd.rounded_rectangle([ox, oy, ox + s_bsz, oy + s_bsz], radius=22 * scale, fill=(212, 218, 226, 255), outline=(108, 118, 134, 255), width=3 * scale)
        sc = s_bsz / 44.0
        pts_e = [
            (ox + 13*sc, oy + 11*sc), (ox + 33*sc, oy + 11*sc),
            (ox + 30.2*sc, oy + 16.5*sc), (ox + 19.2*sc, oy + 16.5*sc),
            (ox + 19.2*sc, oy + 19.3*sc), (ox + 29*sc, oy + 19.3*sc),
            (ox + 29*sc, oy + 24.3*sc), (ox + 19.2*sc, oy + 24.3*sc),
            (ox + 19.2*sc, oy + 27.5*sc), (ox + 33*sc, oy + 27.5*sc),
            (ox + 30.2*sc, oy + 33*sc), (ox + 13*sc, oy + 33*sc),
        ]
        bd.polygon(pts_e, fill=(18, 25, 38, 255))
        badge_sm = badge.resize((bsz + pad * 2, bsz + pad * 2), Image.LANCZOS)

        cx, cy = w // 2, int(h * 0.43)
        img.paste(badge_sm, (cx - (bsz // 2 + pad), cy - (bsz // 2 + pad)), badge_sm)

        draw = ImageDraw.Draw(img)
        try:
            f_title = ImageFont.truetype(r'C:\Windows\Fonts\segoeuib.ttf', 38 if w >= 1000 else 30)
            f_sub = ImageFont.truetype(r'C:\Windows\Fonts\segoeui.ttf', 15 if w >= 1000 else 13)
        except Exception:
            f_title = ImageFont.load_default()
            f_sub = ImageFont.load_default()
        draw.text((cx, cy + bsz // 2 + 40), 'ELENX', fill=(15, 23, 42), font=f_title, anchor='mm')
        draw.text((cx, cy + bsz // 2 + 72), 'APP PLAYER  |  P64 EDITION', fill=(64, 76, 94), font=f_sub, anchor='mm')

    img.save(path, 'JPEG', quality=88, optimize=True)
    print('Saved', os.path.basename(path), os.path.getsize(path))

render_grey_splash(os.path.join(ASSETS, 'bootBackgroundImage.jpg'), 1280, 720, with_logo=True)
render_grey_splash(os.path.join(ASSETS, 'bootBackgroundImagePotrait.jpg'), 720, 1280, with_logo=True)
render_grey_splash(os.path.join(ASSETS, 'Background.jpg'), 1280, 720, with_logo=False)
render_grey_splash(os.path.join(ASSETS, 'CloudSettingsBg.jpg'), 1280, 720, with_logo=False)

svgs = {
    'BlueStacksLogo.svg': '''<svg width="54" height="48" viewBox="0 0 54 48" fill="none" xmlns="http://www.w3.org/2000/svg">
<rect x="4" y="2" width="44" height="44" rx="11" fill="#D2D8E0" stroke="#64748B" stroke-width="2.5"/>
<path d="M16 13H37L34 19H22V21.5H33V26.5H22V29H37L34 35H16V13Z" fill="#0F172A"/>
</svg>''',
    'BlueStacks5Beta.svg': '''<svg width="158" height="48" viewBox="0 0 158 48" fill="none" xmlns="http://www.w3.org/2000/svg">
<rect x="2" y="4" width="40" height="40" rx="10" fill="#D2D8E0" stroke="#64748B" stroke-width="2"/>
<path d="M13 14H31L28.5 19H18.5V21.5H27.5V26H18.5V29H31L28.5 34H13V14Z" fill="#0F172A"/>
<text x="52" y="31" fill="#0F172A" font-family="Segoe UI, Rubik, Arial, sans-serif" font-size="22" font-weight="700" letter-spacing="2">ELENX</text>
</svg>''',
    'BlueStacksMIMTitlebar.svg': '''<svg width="24" height="24" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg">
<rect x="2" y="2" width="20" height="20" rx="5" fill="#D2D8E0" stroke="#475569" stroke-width="1.6"/>
<path d="M7 7H17L15.5 9.8H10V11H15V13.2H10V14.5H17L15.5 17H7V7Z" fill="#0F172A"/>
</svg>''',
}
for fn, body in svgs.items():
    p = os.path.join(ASSETS, fn)
    open(p, 'w', encoding='utf-8', newline='\n').write(body)
    print('Updated SVG', fn, os.path.getsize(p))
