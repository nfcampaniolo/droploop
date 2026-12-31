"""Disegna i ritratti dei Maestri: tredici volti piatti, ciascuno a bocca chiusa e aperta (mentre parla). Uso: python3 Assets/Art/make_masters.py  (servono Google Chrome e Pillow)."""
import os, subprocess, tempfile
from PIL import Image
ART = os.path.dirname(os.path.abspath(__file__)); RES = os.path.join(ART, '..', 'Resources', 'Masters')
CHROME = '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome'
SIZE = 360                                          # lato di un ritratto; il disegno e' in un quadrato di 200
INK = '#1B2130'

def p(d, fill, extra=''): return f'<path d="{d}" fill="{fill}" {extra}/>'
def line(d, color, w=3): return f'<path d="{d}" fill="none" stroke="{color}" stroke-width="{w}" stroke-linecap="round" stroke-linejoin="round"/>'
def dot(x, y, r, fill): return f'<circle cx="{x}" cy="{y}" r="{r}" fill="{fill}"/>'
def oval(x, y, rx, ry, fill, extra=''): return f'<ellipse cx="{x}" cy="{y}" rx="{rx}" ry="{ry}" fill="{fill}" {extra}/>'
def both(d): return d + f'<g transform="translate(200 0) scale(-1 1)">{d}</g>'      # simmetrico rispetto a x = 100

HEAD = 'M64 84C64 54 80 42 100 42S136 54 136 84C136 116 120 138 100 138S64 116 64 84Z'

def face(skin, shade, brow, talk, lip='#9C4A3C', brow_w=4, lash=False, wrinkle=False, mouth_y=117):
    s = p('M84 124H116V156Q100 168 84 156Z', shade)                                       # collo
    s += both(oval(64, 92, 6, 10, shade)) + p(HEAD, skin)
    s += p('M100 42C120 42 136 54 136 84C136 116 120 138 100 138C112 126 118 104 116 84C115 64 110 50 100 42Z', shade, 'opacity=".45"')
    s += both(oval(85, 88, 3.4, 4.2, INK))
    s += both(line('M77 78Q84 73 92 77', brow, brow_w))
    if lash: s += both(line('M78 87Q84 80 92 86', INK, 2.6))
    if wrinkle: s += both(line('M76 99Q80 102 85 101', shade, 2)) + line('M88 60Q100 57 112 60', shade, 2)
    s += line('M101 88Q106 101 102 105Q99 107 96 105', shade, 3)
    y = mouth_y
    s += (p(f'M89 {y - 2}Q100 {y - 5} 111 {y - 2}Q109 {y + 11} 100 {y + 11}T89 {y - 2}Z', '#5B1F1F') + p(f'M93 {y - 1.5}Q100 {y - 3.5} 107 {y - 1.5}L106 {y + 1.5}H94Z', '#FFFFFF')) if talk else line(f'M90 {y}Q100 {y + 5} 110 {y}', lip, 3.4)
    return s

def beard(color, long=0, light=None):
    """Barba con i baffi; la bocca si disegna dopo, sopra."""
    b = 138 + long
    s = p(f'M63 88C66 100 74 104 82 105Q100 98 118 105C126 104 134 100 137 88C139 118 130 {b} 100 {b + 10}C70 {b} 61 118 63 88Z', color)
    if light: s += line(f'M84 126Q88 {b - 6} 94 {b}', light, 2.5) + line(f'M116 126Q112 {b - 6} 106 {b}', light, 2.5) + line(f'M100 130V{b + 2}', light, 2.5)
    return s

def bearded(skin, shade, brow, talk, color, long, light, **k):
    # barba tra il volto e la bocca: si disegna il volto due volte, la seconda solo con occhi, naso e bocca
    full = face(skin, shade, brow, talk, **k); cut = full.index('<ellipse cx="85"')
    return full[:cut] + beard(color, long, light) + full[cut:]

def robe(color, fold): return p('M20 200C22 168 48 154 82 150Q100 164 118 150C152 154 178 168 180 200Z', color) + line('M74 153Q92 178 84 200', fold, 3) + line('M126 153Q132 176 120 200', fold, 3)
def jacket(color, lapel): return p('M20 200C22 168 48 154 82 150Q100 166 118 150C152 154 178 168 180 200Z', color) + both(p('M82 149L66 158L88 200H98Z', lapel))

def caesar(t):
    leaf = ''.join(f'<ellipse cx="{x}" cy="{y}" rx="9" ry="4.2" fill="{c}" transform="rotate({a} {x} {y})"/>' for x, y, a, c in
                   [(63, 76, -78, '#4E7A3E'), (66, 63, -60, '#6B9A55'), (73, 52, -42, '#4E7A3E'), (83, 44, -24, '#6B9A55')])
    return ('#C96A4E', robe('#F1ECE0', '#CFC6B2') + p('M20 200C22 168 48 154 78 151C70 170 96 186 132 200Z', '#A5281F')
            + face('#E3B48F', '#C99570', '#6E655C', t, wrinkle=True)
            + p('M63 82C60 50 80 36 100 36S140 50 137 82C134 72 130 66 126 62C120 66 114 58 108 63C102 57 96 64 90 60C84 66 78 60 74 64C69 68 66 74 63 82Z', '#8C8378') + both(leaf))

def cleopatra(t):
    s = p('M54 150C46 100 48 34 100 32S154 100 146 150H128V90H72V150Z', '#1C1A24') + robe('#F4EFE4', '#D8CFBC')
    s += p('M58 158Q100 196 142 158L136 150Q100 176 64 150Z', '#D9A93A') + p('M66 162Q100 189 134 162L131 157Q100 181 69 157Z', '#2C7F86')
    s += face('#CB9166', '#B0774F', '#1C1A24', t, lip='#A63A35', lash=True)
    s += both(line('M79 91Q73 92 69 89', INK, 2.6))
    s += p('M62 90C60 56 74 38 100 38S140 56 138 90C134 78 134 70 133 64H67C66 70 66 78 62 90Z', '#1C1A24')
    s += p('M61 66Q100 52 139 66V58Q100 44 61 58Z', '#D9A93A') + p('M96 56C92 44 95 34 101 31C108 33 107 40 102 41C100 45 103 50 105 56Z', '#D9A93A') + dot(102.5, 35, 1.5, '#A5281F')
    for y in (104, 120, 136): s += both(p(f'M52 {y}H70V{y + 5}H51Z', '#D9A93A'))
    return ('#2F7D83', s)

def socrates(t):
    return ('#7C8A6A', robe('#E9E2D0', '#C4BBA3') + bearded('#DDA883', '#C28C68', '#D9D4C8', t, '#E8E4DA', 14, '#C9C3B4', brow_w=6, wrinkle=True)
            + both(p('M62 90C56 78 58 64 68 58C68 68 66 78 66 88Z', '#E8E4DA')))

def hypatia(t):
    s = p('M58 120C44 84 56 34 100 34S156 84 142 120C140 140 132 148 126 150H74C68 148 60 140 58 120Z', '#5B3420') + robe('#3F6FA3', '#2F5680')
    s += p('M118 150C152 154 178 168 180 200H130Q140 172 118 150Z', '#E8DFC8')
    s += face('#E0AE88', '#C68F69', '#4A2A19', t, lip='#B24A43', lash=True)
    s += p('M62 88C58 54 76 38 100 38S142 54 138 88C134 72 122 60 100 54C78 60 66 72 62 88Z', '#6E4128') + line('M64 66Q100 42 136 66', '#D9A93A', 4)
    return ('#C9A24B', s + oval(100, 30, 17, 13, '#6E4128') + line('M88 33Q100 39 112 33', '#D9A93A', 3))

def archimedes(t):
    return ('#3C6E8F', robe('#D8B36A', '#B48F48') + bearded('#D9A27B', '#BD8460', '#A7A29A', t, '#B9B4AB', 6, '#98938A', brow_w=5)
            + p('M62 88C54 60 72 36 100 36S146 60 138 88C136 76 134 70 128 66C126 58 116 62 112 56C106 62 100 54 94 60C88 54 82 62 76 60C72 66 66 72 62 88Z', '#B9B4AB')
            + ''.join(dot(x, y, 7, '#C7C3BB') for x, y in [(68, 60), (78, 48), (92, 41), (108, 41), (122, 48), (132, 60)]))

def leonardo(t):
    s = p('M50 164C40 120 52 60 100 58S160 120 150 164C140 172 130 160 126 150H74C70 160 60 172 50 164Z', '#D8D2C4') + robe('#7A2E2A', '#5C201D')
    s += bearded('#E0B08C', '#C5916C', '#E5E0D4', t, '#E5E0D4', 26, '#C6BFAF', brow_w=5.5, wrinkle=True)
    return ('#8A6A45', s + p('M58 70C54 34 146 26 144 68C130 58 80 58 58 70Z', '#3A2A3E') + p('M58 72Q100 52 144 70L142 62Q100 44 58 64Z', '#54405A'))

def galileo(t):
    s = robe('#23262F', '#12141A') + both(p('M80 148L50 160L70 180L100 164Z', '#F3F0E8'))
    s += bearded('#DFAA84', '#C48C66', '#7B6A58', t, '#A08B74', 4, '#857159', brow_w=5)
    return ('#5D6B86', s + p('M64 78C64 52 80 38 100 38S136 52 136 78C132 66 124 58 112 56C104 60 94 60 86 57C76 60 68 68 64 78Z', '#8B775F')
            + both(p('M64 74C56 80 56 96 62 104C66 98 66 86 66 76Z', '#8B775F')))

def ada(t):
    s = p('M60 60C52 80 54 108 64 116H136C146 108 148 80 140 60Z', '#2E1D18') + p('M24 200C30 172 56 160 78 158Q100 178 122 158C144 160 170 172 176 200Z', '#6E3F86')
    s += p('M78 158Q100 178 122 158L118 150H82Z', '#EBC2A3') + line('M50 168Q100 198 150 168', '#F1E7F4', 6)
    s += face('#F0CBAE', '#D9A988', '#2E1D18', t, lip='#B6474C', lash=True)
    s += p('M61 92C54 56 78 38 100 38S146 56 139 92C140 74 124 62 100 46C76 62 60 74 61 92Z', '#3B2620')
    for y in (96, 108, 120): s += both(oval(60, y, 8, 7, '#3B2620') + line(f'M55 {y + 1}Q60 {y + 5} 65 {y + 1}', '#5E4034', 2))
    return ('#C58AA0', s + oval(100, 34, 20, 12, '#3B2620') + dot(84, 40, 5, '#E9E1D3') + dot(116, 40, 5, '#E9E1D3') + dot(100, 45, 5.5, '#D86A74'))

def newton(t):
    curls = ''.join(both(dot(x, y, r, c)) for x, y, r, c in [(56, 70, 15, '#CFC8BA'), (49, 94, 16, '#DDD7CA'), (47, 118, 17, '#CFC8BA'), (49, 142, 17, '#DDD7CA'), (56, 162, 14, '#CFC8BA')])
    s = p('M58 60H142V160H58Z', '#BDB5A5') + jacket('#6A3B2A', '#84503B') + p('M86 150H114L118 184L100 196L82 184Z', '#F6F3EC') + line('M92 160V186M100 162V190M108 160V186', '#D6D0C2', 2)
    s += curls + face('#EBC09F', '#D09D79', '#8A8172', t, brow_w=4.5)
    s += p('M60 92C54 52 78 34 100 34S146 52 140 92C136 72 122 58 100 54C78 58 64 72 60 92Z', '#DDD7CA') + line('M100 36V54', '#BDB5A5', 3)
    return ('#6F9A63', s + ''.join(both(line(d, '#BDB5A5', 2.4)) for d in ['M70 60Q80 48 94 44', 'M44 96Q50 102 57 97', 'M42 120Q49 126 56 121', 'M44 143Q50 149 57 144']))

def curie(t):
    s = robe('#262A36', '#161923') + p('M84 146H116L118 158Q100 168 82 158Z', '#353B4B') + dot(100, 163, 4.5, '#7FD0B0')
    s += ''.join(dot(x, y, r, '#A5937F') for x, y, r in [(64, 64, 13), (74, 48, 14), (90, 38, 14), (110, 38, 14), (126, 48, 14), (136, 64, 13), (60, 80, 9), (140, 80, 9)]) + oval(100, 28, 17, 12, '#94826F')
    s += face('#EBC5A8', '#D0A182', '#7C6B5B', t, lip='#A9554C', wrinkle=True)
    s += p('M62 86C60 56 78 44 100 44S140 56 138 86C134 70 122 60 108 58C98 64 84 60 76 66C68 70 65 78 62 86Z', '#A5937F')
    return ('#4F8F86', s + line('M72 62Q82 50 96 49', '#C4B5A3', 2.4) + line('M110 50Q122 54 129 64', '#C4B5A3', 2.4))

def shakespeare(t):
    s = robe('#2A2C38', '#171821') + line('M100 170V200', '#D9A93A', 3) + dot(100, 180, 2.6, '#D9A93A') + dot(100, 192, 2.6, '#D9A93A')
    s += p('M60 74C48 92 50 122 64 132H136C150 122 152 92 140 74Z', '#5A3A28')                       # capelli ai lati, fronte alta
    s += p('M52 158Q58 144 84 146Q100 152 116 146Q142 144 148 158Q128 178 100 178T52 158Z', '#F6F3EC')
    s += ''.join(line(f'M{100 + x * .55} 153L{100 + x} {176 - abs(x) * .28}', '#CFC9BC', 2) for x in (-40, -27, -13, 0, 13, 27, 40))
    f = face('#E8BD9A', '#CC9A76', '#5A3A28', t, wrinkle=True); cut = f.index('<ellipse cx="85"')
    s += f[:cut] + p('M90 124Q100 120 110 124Q109 142 100 146Q91 142 90 124Z', '#6B4630') + f[cut:]
    s += both(p('M100 107Q90 104 82 113Q91 114 100 111Z', '#6B4630')) + both(p('M64 62C56 74 58 98 64 106C68 98 67 80 70 66Z', '#6B4630'))
    return ('#8A5A78', s + dot(63, 106, 3.4, '#D9A93A'))

def suntzu(t):
    s = robe('#8E2F26', '#6B211A') + p('M118 150L82 200H104L132 154Z', '#23262F') + p('M82 150L112 200H94L68 154Z', '#33384A')
    s += bearded('#DDB08A', '#C08E68', '#2A2730', t, '#2A2730', 0, None, brow_w=5)
    s = s.replace(beard('#2A2730', 0, None), p('M90 128Q100 124 110 128Q108 160 100 178Q92 160 90 128Z', '#2A2730'))      # solo un pizzo lungo
    s += both(line('M98 110Q89 107 82 113', '#2A2730', 4.4))
    s += p('M62 86C58 52 78 38 100 38S142 52 138 86C134 70 124 60 100 58C76 60 66 70 62 86Z', '#2A2730')
    s += oval(100, 30, 13, 13, '#2A2730') + p('M88 38H112L110 45H90Z', '#D9A93A') + line('M78 30H122', '#D9A93A', 3.4) + dot(122, 30, 3.6, '#7FD0B0')
    return ('#C98B4A', s)

def unknown(t):
    # la Morte: cappuccio nero, teschio in ombra, la falce alle spalle
    s = line('M158 196L146 34', '#6B4A33', 6) + p('M150 36C120 10 84 10 56 34C88 26 122 34 148 52Z', '#B9C0CC') + line('M150 36C120 10 84 10 56 34', '#E3E7EE', 2)
    s += p('M14 200C18 160 42 142 58 132C46 84 62 36 100 28C138 36 154 84 142 132C158 142 182 160 186 200Z', '#14161F')
    s += p('M100 28C138 36 154 84 142 132C158 142 182 160 186 200H128C140 150 138 70 100 28Z', '#0B0C12')
    s += p('M100 48C70 54 62 90 68 124C76 148 90 156 100 158C110 156 124 148 132 124C138 90 130 54 100 48Z', '#05060A')
    j = 9 if t else 0                                                                     # la mandibola scende
    s += p(f'M82 {118 + j}Q84 {140 + j} 100 {142 + j}T118 {118 + j}Z', '#BDB7A6') + ''.join(line(f'M{x} {121 + j}V{127 + j}', '#5A564C', 1.8) for x in (90, 95, 100, 105, 110))
    s += p('M100 60C80 60 72 74 73 92C74 104 82 106 84 112L86 119H114L116 112C118 106 126 104 127 92C128 74 120 60 100 60Z', '#DAD4C3')
    s += p('M100 60C120 60 128 74 127 92C126 104 118 106 116 112L114 119H104C112 100 114 76 100 60Z', '#BDB7A6')
    s += both(oval(88, 91, 8, 8.5, '#0B0C12')) + both(dot(88.5, 91.5, 2.2, '#CF4429')) + p('M100 99L95.5 107H104.5Z', '#0B0C12')
    s += ''.join(line(f'M{x} 113V119', '#5A564C', 1.8) for x in (90, 95, 100, 105, 110))
    return ('#4A4E63', s + line('M62 128C56 88 70 50 100 42C130 50 144 88 138 128', '#2A2E3E', 4))

ALL = [('caesar', caesar), ('cleopatra', cleopatra), ('socrates', socrates), ('hypatia', hypatia), ('archimedes', archimedes),
       ('leonardo', leonardo), ('galileo', galileo), ('ada', ada), ('newton', newton), ('curie', curie), ('unknown', unknown), ('shakespeare', shakespeare), ('suntzu', suntzu)]

def main():
    os.makedirs(RES, exist_ok=True)
    cells = ''
    for i, (_, draw) in enumerate(ALL):
        for talk in (0, 1):
            bg, body = draw(bool(talk))
            cells += f'<svg x="{i % 5 * SIZE}" y="{(i // 5 * 2 + talk) * SIZE}" width="{SIZE}" height="{SIZE}" viewBox="0 0 200 200"><clipPath id="c"><circle cx="100" cy="100" r="99.5"/></clipPath><g clip-path="url(#c)"><rect width="200" height="200" fill="{bg}"/>{body}</g></svg>'
    w, h = 5 * SIZE, 6 * SIZE
    with tempfile.TemporaryDirectory() as d:
        page = os.path.join(d, 'p.html'); sheet = os.path.join(d, 's.png')
        open(page, 'w').write(f'<body style="margin:0"><svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" style="display:block">{cells}</svg>')
        subprocess.run([CHROME, '--headless=new', '--user-data-dir=' + d + '/u', '--default-background-color=00000000', '--hide-scrollbars', '--force-device-scale-factor=1',
                        f'--window-size={w},{h}', '--screenshot=' + sheet, 'file://' + page], check=True, capture_output=True, timeout=60)
        im = Image.open(sheet).convert('RGBA')
        for i, (name, _) in enumerate(ALL):
            for talk in (0, 1):
                x, y = i % 5 * SIZE, (i // 5 * 2 + talk) * SIZE
                im.crop((x, y, x + SIZE, y + SIZE)).quantize(128, method=Image.Quantize.FASTOCTREE).save(os.path.join(RES, name + ('_talk' if talk else '') + '.png'), optimize=True)

if __name__ == '__main__': main()
