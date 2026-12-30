"""Disegna le lettere della Home e il segno delle icone: la pedina blu che cade su quella arancio. Uso: python3 Assets/Art/make_logo.py  (serve Google Chrome per i PNG)."""
import os, subprocess, tempfile
ART = os.path.dirname(os.path.abspath(__file__)); RES = os.path.join(ART, '..', 'Resources', 'Logo')
CHROME = '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome'
ME, FOE, PAPER = '#26437A', '#CF4429', '#F5F5F1'
# lettere «Drop/Loop»: unita' = diametro di una pedina, stesse misure in Logo.cs, che ci mette le pedine
def letters(c):
    return (f'<g fill="{c}"><path fill-rule="evenodd" d="M0 0H.4A.75 .75 0 0 1 .4 1.5H0ZM.24 .24V1.26H.4A.51 .51 0 0 0 .4 .24Z"/>'
            f'<path d="M1.43 .5h.24v1h-.24z"/><path fill="none" stroke="{c}" stroke-width=".24" d="M1.55 1A.38 .38 0 0 1 2.199 .731"/>'
            '<path d="M3.67 .5h.24v1.5h-.24z"/><path d="M0 1.72h.24v1.26h.76v.24H0z"/><path d="M3.67 2.22h.24v1.5h-.24z"/></g>')

# segno: largo 1 pedina. La blu sta per toccare l'arancio, la scia si spegne verso l'alto
GAP, TAIL = .14, 1.0
BLUE = TAIL + .5; RED = BLUE + 1 + GAP; H = RED + .5
def mark(tail=None):
    """tail: lunghezza della scia sopra il centro della blu; senza, finisce tonda."""
    stops = ''.join(f'<stop offset="{i / 10}" stop-color="{ME}" stop-opacity="{.42 * (i / 10) ** 1.8:.4f}"/>' for i in range(11))
    return (f'<defs><linearGradient id="t" x1="0" y1="0" x2="0" y2="1">{stops}</linearGradient></defs>'
            + (f'<path fill="url(#t)" d="M0 {BLUE - tail}H1V{BLUE}H0Z"/>' if tail else f'<path fill="url(#t)" d="M0 .5A.5 .5 0 0 1 1 .5V{BLUE}H0Z"/>') +
            f'<circle cx=".5" cy="{RED}" r=".5" fill="{FOE}"/><circle cx=".5" cy="{BLUE}" r=".5" fill="{ME}"/>')
def svg(w, h, body, bg=None):
    return f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" style="display:block">' + (f'<rect width="{w}" height="{h}" fill="{bg}"/>' if bg else '') + body + '</svg>'
def placed(size, disc):
    """Le due pedine (diametro = `disc` del lato) al centro, appena in basso; la scia entra dal bordo alto."""
    u = size * disc; top = (size - (2 + GAP) * u) / 2 + .16 * u          # bordo alto della blu
    tail = top + .5 * u
    return (f'<g transform="translate({(size - u) / 2} {top - TAIL * u}) scale({u})">{mark(tail / u)}</g>')
def png(path, w, h, markup):
    with tempfile.TemporaryDirectory() as d:
        page = os.path.join(d, 'p.html'); open(page, 'w').write('<body style="margin:0">' + markup)
        subprocess.run([CHROME, '--headless=new', '--user-data-dir=' + d + '/u', '--default-background-color=00000000',
                        f'--window-size={w},{h}', '--screenshot=' + path, 'file://' + page], check=True, capture_output=True)


k = 300; logo = svg(k, round(H * k), f'<g transform="scale({k})">{mark()}</g>')
open(os.path.join(ART, 'logo.svg'), 'w').write(logo)
png(os.path.join(ART, 'logo.png'), k, round(H * k), logo)
png(os.path.join(RES, 'letters.png'), 1000, 744, svg(1000, 744, f'<g transform="scale(200)">{letters("#fff")}</g>'))
png(os.path.join(ART, 'icon.png'), 1024, 1024, svg(1024, 1024, placed(1024, .32), PAPER))
png(os.path.join(ART, 'icon_front.png'), 1024, 1024, svg(1024, 1024, placed(1024, .22)))
