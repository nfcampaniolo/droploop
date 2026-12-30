"""Disegna il logo e le icone: una pedina che scende, con la sua scia. Uso: python3 Assets/Art/make_logo.py  (serve Google Chrome per i PNG)."""
import os, subprocess, tempfile
ART = os.path.dirname(os.path.abspath(__file__)); RES = os.path.join(ART, '..', 'Resources', 'Logo')
CHROME = '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome'
ME, PAPER = '#26437A', '#F5F5F1'
H = 2.1                                             # altezza in diametri di pedina (la larghezza e' 1); stessa misura in Logo.cs

def trail(c, top):
    """Scia larga quanto la pedina: nulla in alto, `top` dietro la pedina, con una curva dolce."""
    stops = ''.join(f'<stop offset="{i / 10}" stop-color="{c}" stop-opacity="{top * (i / 10) ** 1.8:.4f}"/>' for i in range(11))
    return (f'<defs><linearGradient id="t" x1="0" y1="0" x2="0" y2="1">{stops}</linearGradient></defs>'
            f'<path fill="url(#t)" d="M0 .5A.5 .5 0 0 1 1 .5V{H - .5}A.5 .5 0 0 1 0 {H - .5}Z"/>')
def disc(c): return f'<circle cx=".5" cy="{H - .5}" r=".5" fill="{c}"/>'
def svg(w, h, body, bg=None):
    return f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" style="display:block">' + (f'<rect width="{w}" height="{h}" fill="{bg}"/>' if bg else '') + body + '</svg>'
def placed(size, frac):
    s = size * frac / H
    return f'<g transform="translate({(size - s) / 2} {(size - H * s) / 2}) scale({s})">{trail(ME, .42)}{disc(ME)}</g>'
def png(path, w, h, markup):
    with tempfile.TemporaryDirectory() as d:
        page = os.path.join(d, 'p.html'); open(page, 'w').write('<body style="margin:0">' + markup)
        subprocess.run([CHROME, '--headless=new', '--user-data-dir=' + d + '/u', '--default-background-color=00000000',
                        f'--window-size={w},{h}', '--screenshot=' + path, 'file://' + page], check=True, capture_output=True)

logo = svg(400, 840, f'<g transform="scale(400)">{trail(ME, .42)}{disc(ME)}</g>')
open(os.path.join(ART, 'logo.svg'), 'w').write(logo)
png(os.path.join(ART, 'logo.png'), 400, 840, logo)
png(os.path.join(RES, 'trail.png'), 400, 840, svg(400, 840, f'<g transform="scale(400)">{trail("#fff", 1)}</g>'))
png(os.path.join(RES, 'disc.png'), 400, 400, svg(400, 400, '<circle cx="200" cy="200" r="199" fill="#fff"/>'))
png(os.path.join(ART, 'icon.png'), 1024, 1024, svg(1024, 1024, placed(1024, .64), PAPER))
png(os.path.join(ART, 'icon_front.png'), 1024, 1024, svg(1024, 1024, placed(1024, .5)))
