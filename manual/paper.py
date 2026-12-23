"""책상 바탕과 쪽지 종이를 그린다. 길이는 모두 mm, 빛은 항상 왼쪽 위에서 온다."""
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, shift

DPI = 240
K = DPI / 25.4
LIGHT = np.array([0.52, 0.85])          # 그림자가 떨어지는 방향 (오른쪽 아래)
SHADOW = np.array([72, 66, 70]) / 255   # 책상색이 섞인 어두운 색
PAD = 16


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def rgb(h):
    return np.array([int(h[i:i + 2], 16) for i in (1, 3, 5)]) / 255


def noise(shape, sigma, seed):
    if np.isscalar(sigma) and sigma > 8:                       # 큰 얼룩은 작게 만들어 늘린다
        q = int(sigma // 4)
        lo = noise((shape[0] // q + 1, shape[1] // q + 1), sigma / q, seed)
        return np.asarray(Image.fromarray(lo.astype(np.float32), "F").resize(shape[::-1], Image.BICUBIC))
    n = gaussian_filter(np.random.default_rng(seed).standard_normal(shape), sigma, mode="wrap")
    return n / n.std()


def desk(w, h):
    H, W = round(h * K), round(w * K)
    y, x = np.mgrid[0:H, 0:W] / K
    v = 0.0045 * noise((H, W), 0.7, 1) + 0.0022 * noise((H, W), (1.0, 7), 2) + 0.003 * noise((H, W), 90, 3)
    v += 0.012 - 0.05 * smooth(0.25, 1.25, (x / w * 0.55 + y / h * 0.6))   # 왼쪽 위가 조금 밝다
    return np.clip(rgb("#E9E9E8")[None, None] * (1 + v[..., None]), 0, 1)


def over(page, layer, alpha, ox, oy):
    """layer(rgb) 를 alpha 로 page 위 (ox, oy)px 에 얹는다."""
    H, W = page.shape[:2]
    h, w = alpha.shape
    x0, y0, x1, y1 = max(ox, 0), max(oy, 0), min(ox + w, W), min(oy + h, H)
    if x1 <= x0 or y1 <= y0:
        return
    a = alpha[y0 - oy:y1 - oy, x0 - ox:x1 - ox, None]
    c = layer if layer.ndim == 1 else layer[y0 - oy:y1 - oy, x0 - ox:x1 - ox]
    page[y0:y1, x0:x1] = page[y0:y1, x0:x1] * (1 - a) + c * a


def turn(a, deg):
    if not deg:
        return a
    im = Image.fromarray(a.astype(np.float32), "F")
    return np.asarray(im.rotate(deg, Image.BICUBIC, expand=False))


def tone(base, v):
    """v>0 이면 흰빛을 섞어 밝게, v<0 이면 따뜻한 그늘색으로 어둡게."""
    v = v[..., None]
    return np.where(v > 0, base + (1 - base) * np.clip(v, 0, 1), base * (1 + np.minimum(v, 0) * np.array([0.75, 1.0, 1.25])))


def cast(m, L, dist, blur, q=4):
    """마스크 m 의 그림자. 부드러운 것이라 1/q 크기로 계산해 늘린다."""
    H, W = m.shape
    lo = np.asarray(Image.fromarray(m.astype(np.float32), "F").resize((W // q, H // q), Image.BOX))
    lo = shift(gaussian_filter(lo, blur * K / q), (L[1] * dist * K / q, L[0] * dist * K / q), order=1)
    return np.asarray(Image.fromarray(lo, "F").resize((W, H), Image.BICUBIC)).clip(0, 1)


def sheet(page, x, y, w, h, color, tilt=0, curl=1.0, seed=7, head=None):
    """쪽지 한 장. 위쪽은 붙어 있고 아래쪽, 특히 오른쪽 모서리가 말려 올라간다. tilt 는 시계 반대 방향 각도.
    head=(높이, 색) 을 주면 위쪽 접착 부분을 그 색으로 칠한다 (위젯 화면과 이어 보이게)."""
    H, W = round((h + 2 * PAD) * K), round((w + 2 * PAD) * K)
    Y, X = np.mgrid[0:H, 0:W].astype(np.float32) / K - PAD
    t = np.clip(X / w, 0, 1)
    side = 0.16 + 0.84 * t ** 2.4 + 0.22 * (1 - t) ** 3        # 오른쪽이 많이, 왼쪽은 조금 말린다
    R = min(24, 0.3 * h + 5) * (0.42 + 0.58 * side)            # 말리는 높이
    u = np.clip((h - Y) / R, 0, 1)                             # 0 = 아래 끝, 1 = 아직 붙어 있는 곳
    lift = curl * (3.2 * side * (1 - u) ** 2 + 0.35 * smooth(0.55, 1, Y / h))

    bottom = h - curl * (2.6 * t ** 4.5 + 0.7 * (1 - t) ** 5)
    right = w - curl * 0.8 * smooth(h - 20, h, Y) ** 2
    d = np.minimum.reduce([X, Y, right - X, bottom - Y])
    mask = np.clip(d * K + 0.5, 0, 1)

    # 그림자 1: 바짝 붙은 짧고 진한 그림자 / 그림자 2: 말린 아래쪽으로 넓게 퍼지는 그림자
    a = np.deg2rad(tilt)
    L = np.array([LIGHT[0] * np.cos(a) - LIGHT[1] * np.sin(a), LIGHT[0] * np.sin(a) + LIGHT[1] * np.cos(a)])
    near = cast(mask, L, 0.42, 0.34, 2) * 0.34 * (1 - 0.45 * np.clip(lift / 3, 0, 1))
    far = np.zeros_like(mask)
    for i in range(1, 9):
        z = 3.2 * curl * i / 8
        far = np.maximum(far, cast(mask * smooth(z * 0.7, z * 1.05, lift), L, 0.8 + z * 1.55, 1.0 + z * 0.8))
    base = cast(mask * (0.3 + 0.7 * smooth(0, 1, Y / h)), L, 1.6, 2.4) * 0.15
    shade = 1 - (1 - near) * (1 - far * 0.36) * (1 - base)

    # 종이: 접착면은 살짝 진하고 아래로 갈수록 아주 조금 밝아진다 + 종이결
    v = 0.0045 * noise((H, W), 0.8, seed) + 0.004 * noise((H, W), (0.9, 7), seed + 1) + 0.10 * smooth(0.55, 1, Y / h) - 0.004
    base_rgb = np.broadcast_to(rgb(color), (H, W, 3))
    if head:
        base_rgb = np.where((Y < head[0])[..., None], rgb(head[1]), base_rgb)
        v -= 0.022 * (1 - smooth(0, 3.2, Y))
    else:
        v -= 0.045 * (1 - smooth(min(9, h * .22) - 1.5, min(9, h * .22) + 1.5, Y))
    if head and len(head) > 2:                                 # 머리 아래 가는 선을 종이 끝까지 잇는다
        base_rgb = np.where((np.abs(Y - head[0]) < head[3] / 2)[..., None], rgb(head[2]), base_rgb)
    # 말린 부분: 꺾이는 곳은 안쪽 음영, 위로 올라온 면은 왼쪽 위의 빛을 받는다
    k = curl * np.clip(side * 1.15, 0, 1)
    v += k * (-0.062 * np.exp(-((u - 0.66) / 0.19) ** 2) + 0.42 * np.exp(-((u - 0.24) / 0.20) ** 2))
    v += k * 0.75 * np.exp(-((bottom - Y - 0.14) / 0.12) ** 2)             # 끝의 가는 하이라이트
    paper = np.clip(tone(base_rgb, v), 0, 1)

    if tilt:
        mask, shade = np.clip(turn(mask, tilt), 0, 1), np.clip(turn(shade, tilt), 0, 1)
        paper = np.stack([turn(paper[..., i], tilt) for i in range(3)], -1)
    ox, oy = round((x - PAD) * K), round((y - PAD) * K)
    over(page, SHADOW, shade * (1 - mask * 0.999), ox, oy)
    over(page, paper, mask, ox, oy)


def lens(page, cx, cy, r):
    """돋보기 테. 안쪽 화면은 HTML 에서 얹는다."""
    p = 12
    n = round((r + p) * 2 * K)
    Y, X = np.mgrid[0:n, 0:n] / K - r - p
    rim = 1.7
    m = np.clip((r + rim - np.hypot(X, Y)) * K + .5, 0, 1)
    s = 1 - (1 - cast(m, LIGHT, .5, .45, 2) * .30) * (1 - cast(m, LIGHT, 2.6, 2.4) * .22)
    o = round((cx - r - p) * K), round((cy - r - p) * K)
    over(page, SHADOW, s, *o)
    lit = 0.955 - 0.05 * (X * LIGHT[0] + Y * LIGHT[1]) / (r + rim)
    over(page, np.repeat(lit[..., None], 3, -1), m, *o)
