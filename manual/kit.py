"""설명서의 공통 부품: 쪽지, 화면, 돋보기, 동작 표시, 글. 길이는 mm, 화면 안의 자리는 앱의 px."""
from pathlib import Path
import numpy as np
from PIL import Image
import paper

ROOT = Path(__file__).resolve().parent
SHOTS, OUT = ROOT / "shots", ROOT / "out"
W, H, M, COL, GUT, TOP, END = 297, 210, 16, 17.5, 5, 48, 194     # 12칸 격자, 본문은 TOP~END
BODY, HEAD, RULE = "#FFF4CF", "#FFE9A3", "#E2D29A"               # 노란 위젯의 바탕, 머리, 선 색 그대로
SKY, AMBER = "#D3E4EC", "#F9DF7E"
RAW = 12                # 캡처 배율. 화면은 3배로 줄여 쓰고, 돋보기는 그대로 써서 확대해도 또렷하다
MARK = "#2440E0"        # 동작 표시는 이 색 하나만 쓴다


def col(n):
    return M + (n - 1) * (COL + GUT)


def span(n):
    return n * COL + (n - 1) * GUT


class Shot:
    """종이 위에 놓인 화면. at(px, py) 는 종이 좌표, at.el(이름) 은 그 요소의 가운데."""
    def __init__(self, name, ix, iy, k, sx=0, sy=0):
        self.name, self.ix, self.iy, self.k, self.sx, self.sy = name, ix, iy, k, sx, sy

    def __call__(self, px, py):
        return self.ix + (px - self.sx) * self.k, self.iy + (py - self.sy) * self.k

    def box(self, aid, name=None, n=0):
        return find(self.name, aid, name, n)

    def el(self, aid, name=None, n=0):
        x, y, w, h = self.box(aid, name, n)
        return self(x + w / 2, y + h / 2)


def find(shot, aid, name=None, n=0):
    hits = []
    for line in (SHOTS / f"{shot}.png.tsv").read_text("utf-8-sig").splitlines():
        a, b, *v = line.split("\t")
        if a == aid and name in (None, b):
            hits.append([float(q) for q in v])
    return hits[n]


class Page:
    def __init__(self, no):
        self.no, self.bg, self.body, self.svg = no, paper.desk(W, H), [], []

    def seed(self):
        return 11 + len(self.body) * 5 + self.no * 100

    def sheet(self, x, y, w, h, color=BODY, tilt=0, curl=1.0, head=None):
        paper.sheet(self.bg, x, y, w, h, color, tilt, curl, self.seed(), head)

    def image(self, name, x, y, w, crop=None, style=""):
        im = Image.open(SHOTS / f"{name}.png")
        sx, sy, sw, sh = crop or (0, 0, im.width / RAW, im.height / RAW)
        k = w / sw
        f = f"p{self.no}-{len(self.body)}-{name}.png"
        im.crop([round(v * RAW) for v in (sx, sy, sx + sw, sy + sh)]).resize((round(sw * 3), round(sh * 3)), Image.BOX).save(OUT / f, optimize=True)
        self.body.append(f'<img src="{f}" style="left:{x}mm;top:{y}mm;width:{w}mm;height:{sh * k}mm;{style}">')
        at = Shot(name, x, y, k, sx, sy)
        at.h = sh * k
        return at

    # 위젯 화면을 한 장의 쪽지로. 화면의 색과 글자는 그대로 두고 바깥 여백과 그림자만 더한다. foot 은 화면 아래 글 자리
    def note(self, name, x, y, w, foot, crop=None, curl=1.0, gap=0):
        """gap: 화면과 글 사이의 여유. 커서가 글을 가리지 않게."""
        edge = 1.6
        im = Image.open(SHOTS / f"{name}.png")
        sx, sy, sw, sh = crop or (0, 0, im.width / RAW, im.height / RAW)
        k = (w - 2 * edge) / sw
        top = sy == 0                                   # 위젯의 머리 부분이 보이는 화면
        pad = edge * 1.6 if top else 6.5
        if 0 < sy < 90:
            head = (pad + (95.67 - sy) * k, HEAD, RULE, k / 2)
        elif not top:
            head = (5, HEAD)
        elif sh > 96:
            head = (pad + 95.67 * k, HEAD, RULE, k / 2)
        else:
            head = (pad + sh * k, HEAD)
        h = pad + sh * k + gap + foot
        self.sheet(x, y, w, h, BODY, 0, curl, head)
        at = self.image(name, x + edge, y + pad, w - 2 * edge, crop)
        at.x, at.y, at.w, at.foot, at.end, at.mid = x, y, w, y + pad + sh * k + gap, y + h, y + h / 2
        return at

    def cap(self, at, bold, s):
        self.text("cap", (f"<b>{bold}</b><br>" if bold else "") + s, at.x + 5, at.foot + 1.5, at.w - 9)

    # 돋보기: 요소를 가운데 두고 반지름 r 로 확대. see 는 보이는 폭(px)
    def lens(self, name, px, py, cx, cy, r, see):
        paper.lens(self.bg, cx, cy, r)
        im = Image.open(SHOTS / f"{name}.png").convert("RGBA")
        f = f"p{self.no}-{len(self.body)}-lens.png"
        im.crop([round(v * RAW) for v in (px - see / 2, py - see / 2, px + see / 2, py + see / 2)]).save(OUT / f, optimize=True)
        self.body.append(f'<img src="{f}" style="left:{cx - r}mm;top:{cy - r}mm;width:{2 * r}mm;height:{2 * r}mm;border-radius:50%">')

    # ---- 글 ----
    def text(self, cls, s, x, y, w, extra=""):
        self.body.append(f'<div class="{cls}" style="left:{x}mm;top:{y}mm;width:{w}mm;{extra}">{s}</div>')

    def head(self, title, sub):
        self.text("h1", title, M, 9.2, span(12))
        self.text("sub", sub, M, 28.5, span(9))
        self.text("folio", str(self.no), W - M - 20, H - 12.5, 20)

    def tip(self, x, y, w, h, s, tilt=1.5):
        self.sheet(x, y, w, h, SKY, tilt, .8)
        self.body.append(f'<div class="tip" style="left:{x}mm;top:{y}mm;width:{w}mm;height:{h}mm;transform:rotate({-tilt}deg)"><b>팁</b>{s}</div>')

    # ---- 동작 표시. 색 없이도 모양으로 구분된다 ----
    #   한 번 클릭: 고리 1개 / 더블클릭: 고리 2개 / 우클릭: 네모 / 끌기: 점에서 시작하는 굵은 화살표
    def ring(self, x, y, r=4, n=1, gap=2.6):
        self.svg += [f'<circle cx="{x}" cy="{y}" r="{r + i * gap}" class="ring"/>' for i in range(n)]

    def oval(self, at, aid, name=None, n=0, pad=1.2):
        """넓은 버튼을 한 번 클릭: 버튼을 따라가는 둥근 고리."""
        x, y, w, h = at.box(aid, name, n)
        (a, b), k = at(x, y), at.k
        self.svg.append(f'<rect x="{a - pad}" y="{b - pad}" width="{w * k + 2 * pad}" height="{h * k + 2 * pad}" rx="{(h * k + 2 * pad) / 2}" class="ring"/>')
        return a + w * k, b + h * k

    def square(self, x, y, r=4):
        self.svg.append(f'<rect x="{x - r}" y="{y - r}" width="{2 * r}" height="{2 * r}" rx=".6" class="ring"/>')

    def drag(self, x1, y1, x2, y2, s=1.0, bend=0):
        mx, my = (x1 + x2) / 2 + bend, (y1 + y2) / 2
        self.svg.append(f'<circle cx="{x1}" cy="{y1}" r="{1.9 * s}" fill="{MARK}"/><path d="M{x1} {y1}Q{mx} {my} {x2} {y2}" class="drag" style="stroke-width:{1.7 * s}" marker-end="url(#big)"/>')

    def cursor(self, x, y, s=1.0):
        self.svg.append(f'<use href="#cursor" transform="translate({x} {y}) scale({s})"/>')

    def mouse(self, x, y, kind, s=1.0):
        self.svg.append(f'<use href="#m-{kind}" transform="translate({x} {y}) scale({s})"/>')

    def flow(self, d):
        self.svg.append(f'<path d="{d}" class="flow" marker-end="url(#tip)"/>')

    def key(self, x, y, label, w, h=8.5):
        """키보드 글쇠. (x, y) 는 왼쪽 위."""
        self.svg.append(f'<rect x="{x}" y="{y + 1}" width="{w}" height="{h}" rx="1.6" fill="#8d8a86"/><rect x="{x}" y="{y}" width="{w}" height="{h}" rx="1.6" fill="#fff" stroke="#55524e" stroke-width=".35"/>'
                        f'<text x="{x + w / 2}" y="{y + h / 2 + 1.45}" text-anchor="middle" class="key">{label}</text>')

    def render(self):
        f = f"bg{self.no}.jpg"
        Image.fromarray((np.clip(self.bg, 0, 1) * 255 + .5).astype(np.uint8)).save(OUT / f, quality=90, subsampling=0, dpi=(paper.DPI,) * 2)
        return f'<section><img class="bg" src="{f}">{"".join(self.body)}<svg viewBox="0 0 {W} {H}">{"".join(self.svg)}</svg></section>'


CSS = """
@font-face{font-family:T;src:url(../fonts/NanumPenScript-Regular.ttf)}
@font-face{font-family:P;font-weight:400;src:url(../fonts/GowunDodum-Regular.ttf)}
@font-face{font-family:P;font-weight:700;src:url(../fonts/NanumGothic-Bold.ttf)}
@page{size:297mm 210mm;margin:0}
*{box-sizing:border-box;margin:0;padding:0}
body{font-family:P;color:#211E1A;word-break:keep-all;-webkit-print-color-adjust:exact}
section{position:relative;width:297mm;height:210mm;overflow:hidden;break-after:page}
section:last-child{break-after:auto}
section>*{position:absolute}
.bg,svg{left:0;top:0;width:297mm;height:210mm}
.h1{font-family:T;font-size:45pt;line-height:1}
.sub{font-size:12.5pt;line-height:1.5}
.folio{font-size:11pt;text-align:right}
.lead{font-family:T;font-size:27pt;line-height:10mm}
.cap{font-size:12pt;line-height:1.45}
.lab{font-size:11pt;line-height:1.4}
.lab b{font-size:12.5pt}
.tip{padding:4mm 6mm;font-size:11.5pt;line-height:1.5}
.tip b{display:block;font-family:T;font-weight:400;font-size:27pt;line-height:.95;margin-bottom:.8mm}
.t0{font-family:T;font-size:69pt;line-height:1.02}
.t1{font-size:14pt;line-height:1.6}
.print{font-size:11pt;line-height:2.15;color:#8b867e}
.num{font-family:P;font-weight:700;font-size:8px;fill:MARK}
.clock{font-family:P;font-size:3.9px;fill:#333}
.key{font-family:P;font-weight:700;font-size:3.9px;fill:#211E1A}
.ring{fill:none;stroke:MARK;stroke-width:1.15}
.flow{fill:none;stroke:MARK;stroke-width:.8;stroke-linecap:round;stroke-linejoin:round}
.drag{fill:none;stroke:MARK;stroke-linecap:round}
.lead-line{fill:none;stroke:#55524e;stroke-width:.35}
""".replace("MARK", MARK)

# 커서의 끝점이 (0,0). 마우스 그림은 가운데가 (0,0).
DEFS = f"""<svg style="position:absolute;width:0;height:0"><defs>
<marker id="tip" viewBox="0 0 10 10" refX="8" refY="5" markerWidth="5.2" markerHeight="5.2" orient="auto"><path d="M1.5 1.2 8.5 5 1.5 8.8" fill="none" stroke="{MARK}" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"/></marker>
<marker id="big" viewBox="0 0 10 10" refX="4" refY="5" markerWidth="4" markerHeight="4" orient="auto"><path d="M1 .6 9.5 5 1 9.4Z" fill="{MARK}"/></marker>
<g id="cursor"><path d="M0 0 0 12.6 3.1 9.8 5.2 14.6 7.5 13.6 5.4 8.9 9.5 8.6Z" fill="#fff" stroke="#1E1C1A" stroke-width=".85" stroke-linejoin="round"/></g>
<g id="mouse"><rect x="-4" y="-6" width="8" height="12" rx="4" fill="#fff" stroke="{MARK}" stroke-width=".9"/><path d="M0-6V-1M-4-1H4" stroke="{MARK}" stroke-width=".7"/></g>
<g id="left"><use href="#mouse"/><path d="M-.35-5.6V-1.3H-3.6V-2A3.6 3.6 0 0 1-.35-5.6Z" fill="{MARK}"/></g>
<g id="m-one"><use href="#left"/><path d="M-7.2-4A5.4 5.4 0 0 1-1.8-9.4" class="ring"/></g>
<g id="m-two"><use href="#m-one"/><path d="M-9.8-4A8 8 0 0 1-1.8-12" class="ring"/></g>
<g id="m-right"><use href="#mouse"/><path d="M.35-5.6V-1.3H3.6V-2A3.6 3.6 0 0 0 .35-5.6Z" fill="{MARK}"/><path d="M2.6-8.8H7.2V-4.2" class="ring"/></g>
<g id="m-drag"><use href="#left"/><path d="M-4 9.4H3" class="drag" style="stroke-width:1.5" marker-end="url(#big)"/></g>
</defs></svg>"""
