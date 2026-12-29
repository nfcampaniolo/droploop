"""Disegna il logo DropLooP e le icone (una sola geometria). Uso: python3 Assets/Art/make_logo.py  (serve Google Chrome per i PNG)."""
import os, subprocess, tempfile
ART = os.path.dirname(os.path.abspath(__file__)); RES = os.path.join(ART, '..', 'Resources', 'Logo')
CHROME = '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome'
INK, ME, FOE, PAPER = '#1B2130', '#26437A', '#CF4429', '#F5F5F1'
W, H = 5.0, 3.72                                   # unita' = diametro di una pedina; stesse misure in Logo.cs
DISCS = [(3.01, 1.0, 0), (4.48, 1.0, 1), (1.87, 2.72, 1), (3.01, 2.72, 0), (4.48, 2.72, 0)]

def letters(c):
    return (f'<g fill="{c}"><path fill-rule="evenodd" d="M0 0H.4A.75 .75 0 0 1 .4 1.5H0ZM.24 .24V1.26H.4A.51 .51 0 0 0 .4 .24Z"/>'
            f'<path d="M1.43 .5h.24v1h-.24z"/><path fill="none" stroke="{c}" stroke-width=".24" d="M1.55 1A.38 .38 0 0 1 2.199 .731"/>'
            '<path d="M3.67 .5h.24v1.5h-.24z"/><path d="M0 1.72h.24v1.26h.76v.24H0z"/><path d="M3.67 2.22h.24v1.5h-.24z"/></g>')
def discs():
    return ''.join(f'<circle cx="{x}" cy="{y}" r=".5" fill="{FOE if f else ME}"/>' +
                   (f'<circle cx="{x}" cy="{y}" r=".28" fill="none" stroke="#A63721" stroke-width=".045"/>' if f else '') for x, y, f in DISCS)
def svg(w, h, body, bg=None):
    return f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" style="display:block">' + (f'<rect width="{w}" height="{h}" fill="{bg}"/>' if bg else '') + body + '</svg>'
def placed(size, frac):
    s = size * frac / W
    return f'<g transform="translate({(size - W * s) / 2} {(size - H * s) / 2}) scale({s})">{letters(INK)}{discs()}</g>'
def png(path, w, h, markup):
    with tempfile.TemporaryDirectory() as d:
        page = os.path.join(d, 'p.html'); open(page, 'w').write('<body style="margin:0">' + markup)
        subprocess.run([CHROME, '--headless=new', '--user-data-dir=' + d + '/u', '--default-background-color=00000000',
                        f'--window-size={w},{h}', '--screenshot=' + path, 'file://' + page], check=True, capture_output=True)

logo = svg(1000, 744, f'<g transform="scale(200)">{letters(INK)}{discs()}</g>')
open(os.path.join(ART, 'logo.svg'), 'w').write(logo)
png(os.path.join(ART, 'logo.png'), 1000, 744, logo)
png(os.path.join(RES, 'letters.png'), 1000, 744, svg(1000, 744, f'<g transform="scale(200)">{letters("#fff")}</g>'))
png(os.path.join(ART, 'icon.png'), 1024, 1024, svg(1024, 1024, placed(1024, .72), PAPER))
png(os.path.join(ART, 'icon_front.png'), 1024, 1024, svg(1024, 1024, placed(1024, .5)))
