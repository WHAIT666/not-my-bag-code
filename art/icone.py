"""O icone do jogo, nas cores de Look.cs: uma mala com queijo a espreitar. Uso: python -X utf8 art/icone.py"""
import os
from PIL import Image, ImageDraw, ImageFilter
S = 2048; root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
GREEN, BORDEAUX, WALNUT, BRASS, CREAM, NIGHT = '#1F3A34', '#6B1F2A', '#5A3A26', '#B08D4A', '#E6D9BC', '#0E1626'
LEATHER, LEATHER_LOW, CHEESE, CHEESE_LOW, HOLE, SHINE = '#8A2B36', '#6B1F2A', '#E9B84A', '#C98F2B', '#A8711E', '#D9B66C'
im = Image.new('RGBA', (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
def r(x0, y0, x1, y1, q, c): d.rounded_rectangle([x0 * S, y0 * S, x1 * S, y1 * S], q * S, fill=c)
def p(pts, c): d.polygon([(x * S, y * S) for x, y in pts], fill=c)
def o(x, y, q, c, k=1): d.ellipse([(x - q) * S, (y - q * k) * S, (x + q) * S, (y + q * k) * S], fill=c)
r(.02, .02, .98, .98, .2, BRASS); r(.045, .045, .955, .955, .178, GREEN)
# The moon of a night train, low enough to stay behind the bag.
o(.5, .47, .345, '#2C5047')
# Handle.
d.arc([.36 * S, .175 * S, .64 * S, .5 * S], 180, 360, fill=WALNUT, width=int(.05 * S))
r(.36, .33, .41, .42, 0, WALNUT); r(.59, .33, .64, .42, 0, WALNUT)
# The cheese leans out of the bag, and the lid closes on it.
p([(.50, .43), (.785, .205), (.82, .43)], CHEESE); p([(.785, .205), (.82, .43), (.86, .43), (.825, .235)], CHEESE_LOW)
o(.705, .35, .032, HOLE); o(.768, .295, .02, HOLE); o(.632, .385, .018, HOLE)
# The bag: body, lid, seam.
r(.115, .40, .885, .83, .06, LEATHER_LOW); r(.115, .385, .885, .80, .06, LEATHER)
r(.115, .52, .885, .55, 0, NIGHT)
for x in (.115, .775):
    for y in (.385, .69): r(x, y, x + .11, y + .11, .035, BRASS)
for x in (.30, .70): r(x - .045, .47, x + .045, .625, .018, BRASS); r(x - .045, .47, x + .045, .50, .015, SHINE); o(x, .575, .014, NIGHT)
# The label with no name on it.
r(.43, .605, .57, .725, .014, CREAM); r(.452, .64, .548, .655, .004, WALNUT); r(.452, .675, .525, .69, .004, WALNUT)
out = os.path.join(root, 'unity/Assets/Game/Icon'); os.makedirs(out, exist_ok=True)
im.resize((1024, 1024), Image.LANCZOS).save(os.path.join(out, 'icon.png'))
sheet = Image.new('RGBA', (1024 + 300, 1024), '#2b2b2b'); sheet.paste(im.resize((1000, 1000), Image.LANCZOS), (12, 12)); y = 20
for n in (256, 128, 64, 48, 32, 24, 16): i = im.resize((n, n), Image.LANCZOS); sheet.paste(i, (1040, y), i); y += n + 16
i = im.resize((16, 16), Image.LANCZOS).resize((160, 160), Image.NEAREST); sheet.paste(i, (1040, 800), i)
os.makedirs(os.path.join(root, 'artifacts'), exist_ok=True); sheet.save(os.path.join(root, 'artifacts/icone.png'))
