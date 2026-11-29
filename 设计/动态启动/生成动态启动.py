"""
生成“单龙横贯”动态启动帧。
输入：Src/SplashArt.jpg（1200×720 静态母图）
输出：Src/SplashFrames.jpg（600×360×30 帧，6×5 精灵表，JPEG）
     设计/动态启动/SplashPreview.gif（12/15fps 预览）
     设计/动态启动/SplashContact.png（6 个关键帧对照）

动效构成：
- 龙身与云气沿横向正弦波缓慢起伏，幅度向上大、向下收，避免文字区抖动
- 1.5% 级呼吸推拉，镜头只做极轻的靠近/回落
- 金色龙门呼吸光、工具箱龙珠脉冲光
- 亮部沿龙脊扫过的高光，星点按不同相位闪烁
- 金尘粒子从工具箱与龙门之间上升，速度、大小、相位各自错开
"""

from PIL import Image, ImageDraw, ImageFilter, ImageChops, ImageStat
import math, random, os

ROOT = r"D:\myq\A1"
SRC = os.path.join(ROOT, "Src", "SplashArt.jpg")
OUT_SHEET = os.path.join(ROOT, "Src", "SplashFrames.jpg")
OUT_DIR = os.path.join(ROOT, "设计", "动态启动")
os.makedirs(OUT_DIR, exist_ok=True)

W, H = 600, 360
COLS, ROWS = 6, 5
COUNT = COLS * ROWS          # 30 帧
FPS = 15
DUR = COUNT / FPS            # 2.0 秒循环
GRID_X, GRID_Y = 24, 14


def smoothstep(a, b, x):
    if a == b:
        return 0.0 if x < a else 1.0
    k = max(0.0, min(1.0, (x - a) / (b - a)))
    return k * k * (3 - 2 * k)


def ellipse_weight(nx, ny, cx, cy, rx, ry):
    d = ((nx - cx) / rx) ** 2 + ((ny - cy) / ry) ** 2
    return 1.0 - smoothstep(0.55, 1.0, d)


def source_point(x, y, t):
    nx, ny = x / W, y / H
    # 呼吸推拉：围绕龙门与龙身交点，幅度 0.4%–1.0%
    scale = 1.004 + 0.006 * math.sin(2 * math.pi * t)
    cx, cy = 0.535 * W, 0.355 * H
    sx = cx + (x - cx) / scale
    sy = cy + (y - cy) / scale

    # 上方保留完整波动，落到文字区前收干净
    my = 1.0 - smoothstep(0.66, 0.78, ny)
    mx = smoothstep(0.0, 0.075, nx) * (1.0 - smoothstep(0.925, 1.0, nx))
    amp = 5.2 * my * mx

    wave = math.sin(2 * math.pi * (nx * 1.08 - t))
    wave += 0.32 * math.sin(2 * math.pi * (nx * 2.16 + 2 * t) + 0.8)
    dy = amp * wave
    dx = amp * 0.30 * math.cos(2 * math.pi * (nx * 1.08 - t) + 0.4)

    # 龙头与龙尾各自偏相，形成真正的“游动”而不只是整张图呼吸
    head = ellipse_weight(nx, ny, 0.425, 0.275, 0.115, 0.145)
    dx += head * 3.6 * math.sin(2 * math.pi * t + 0.35)
    dy += head * 2.8 * math.sin(2 * math.pi * 1.5 * t + 1.05)
    tail = ellipse_weight(nx, ny, 0.790, 0.475, 0.155, 0.115)
    dx += tail * 4.2 * math.sin(2 * math.pi * t + 1.25)
    dy += tail * 3.2 * math.sin(2 * math.pi * 0.85 * t + 0.45)

    return sx + dx, sy + dy


def warp(art, t):
    mesh = []
    bw, bh = W / GRID_X, H / GRID_Y
    for gy in range(GRID_Y):
        for gx in range(GRID_X):
            x0, y0 = gx * bw, gy * bh
            x1, y1 = x0 + bw, y0 + bh
            p0 = source_point(x0, y0, t)   # upper-left
            p1 = source_point(x0, y1, t)   # lower-left
            p2 = source_point(x1, y1, t)   # lower-right
            p3 = source_point(x1, y0, t)   # upper-right
            mesh.append(((int(x0), int(y0), int(x1), int(y1)),
                         (int(p0[0]), int(p0[1]), int(p1[0]), int(p1[1]),
                          int(p2[0]), int(p2[1]), int(p3[0]), int(p3[1]))))
    return art.transform((W, H), Image.MESH, mesh, resample=Image.BICUBIC)


def glow_ellipse(size, center, radius, color, strength=1.0):
    layer = Image.new("RGB", size, (0, 0, 0))
    d = ImageDraw.Draw(layer)
    cx, cy = center
    steps = 14
    for i in range(steps, 0, -1):
        r = radius * (i / steps)
        k = (1 - i / steps) ** 2.1 * strength
        box = (cx - r, cy - r * 0.72, cx + r, cy + r * 0.72)
        col = tuple(int(c * k) for c in color)
        d.ellipse(box, fill=col)
    return layer.filter(ImageFilter.GaussianBlur(radius * 0.16))


def make_bright_mask(frame):
    g = frame.convert("L")
    return g.point(lambda v: max(0, min(255, int((v - 165) * 3.2)))).filter(ImageFilter.GaussianBlur(1.4))


def shimmer_layer(frame, t):
    mask = make_bright_mask(frame)
    band = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(band)
    x = (-0.35 + 1.7 * ((t + 0.15) % 1.0)) * W
    w = 105
    d.polygon([(x, 0), (x + w, 0), (x + w - 95, H), (x - 95, H)], fill=190)
    band = band.filter(ImageFilter.GaussianBlur(42))
    mix = ImageChops.multiply(mask, band)
    gold = Image.new("RGB", (W, H), (208, 166, 92))
    black = Image.new("RGB", (W, H), (0, 0, 0))
    return Image.composite(gold, black, mix)


def particles_layer(t):
    layer = Image.new("RGB", (W, H), (0, 0, 0))
    d = ImageDraw.Draw(layer)
    rnd = random.Random(20261129)
    for i in range(72):
        bx = rnd.uniform(0.12, 0.92) * W
        by = rnd.uniform(0.10, 0.66) * H
        speed = rnd.uniform(0.035, 0.085)
        phase = rnd.uniform(0, 1)
        size = rnd.choice([1, 1, 1, 2, 2, 3])
        y = (by - speed * H * (t + phase)) % (0.68 * H)
        x = bx + math.sin(2 * math.pi * (t * 1.4 + phase)) * rnd.uniform(2, 8)
        tw = 0.35 + 0.65 * (0.5 + 0.5 * math.sin(2 * math.pi * (t * 2.2 + phase)))
        alpha = int(170 * tw)
        col = (int(214 * tw), int(172 * tw), int(96 * tw)) if i % 5 else (int(238 * tw), int(222 * tw), int(186 * tw))
        d.ellipse((x - size, y - size, x + size, y + size), fill=col)
    soft = layer.filter(ImageFilter.GaussianBlur(2.0))
    layer = ImageChops.add(layer, soft, scale=1.0, offset=0)
    return layer


def star_layer(t):
    layer = Image.new("RGB", (W, H), (0, 0, 0))
    d = ImageDraw.Draw(layer)
    rnd = random.Random(7719)
    for i in range(46):
        x = rnd.uniform(0.35, 0.99) * W
        y = rnd.uniform(0.04, 0.48) * H
        phase = rnd.uniform(0, 1)
        k = 0.25 + 0.75 * (0.5 + 0.5 * math.sin(2 * math.pi * (t * 1.15 + phase)))
        r = rnd.choice([0, 0, 1, 1, 2])
        col = (int(150 * k), int(165 * k), int(190 * k))
        d.ellipse((x - r, y - r, x + r, y + r), fill=col)
    return layer.filter(ImageFilter.GaussianBlur(0.55))


def build_frame(art, idx):
    t = idx / COUNT
    f = warp(art, t)

    # 龙门呼吸光
    gpulse = 0.55 + 0.45 * (0.5 + 0.5 * math.sin(2 * math.pi * (t * 1.0 + 0.2)))
    f = ImageChops.add(f, glow_ellipse((W, H), (0.535 * W, 0.305 * H), 86, (118, 82, 26), gpulse))
    # 工具箱龙珠脉冲
    opulse = 0.55 + 0.45 * (0.5 + 0.5 * math.sin(2 * math.pi * (t * 1.5 + 0.62)))
    f = ImageChops.add(f, glow_ellipse((W, H), (0.575 * W, 0.566 * H), 44, (150, 104, 30), opulse))
    # 龙眼微光：只在近景细节上轻轻闪，不做整块发光
    epulse = 0.30 + 0.70 * (0.5 + 0.5 * math.sin(2 * math.pi * (t * 2.0 + 0.18)))
    f = ImageChops.add(f, glow_ellipse((W, H), (0.462 * W, 0.266 * H), 9, (168, 128, 58), epulse))

    # 龙脊高光、星点、金尘
    sh = shimmer_layer(f, t)
    f = ImageChops.add(f, Image.blend(Image.new("RGB", (W, H), (0, 0, 0)), sh, 0.34))
    f = ImageChops.add(f, star_layer(t))
    f = ImageChops.add(f, particles_layer(t))

    # 底部文字区固定压暗，避免动态影响到可读性
    scrim = Image.new("L", (W, H), 0)
    sd = ImageDraw.Draw(scrim)
    for y in range(int(0.62 * H), H):
        k = int(255 * min(1.0, (y - 0.62 * H) / (0.18 * H)) * 0.24)
        sd.line((0, y, W, y), fill=k)
    dark = Image.new("RGB", (W, H), (0, 0, 0))
    f = Image.composite(dark, f, scrim)
    return f


def main():
    art = Image.open(SRC).convert("RGB").resize((W, H), Image.LANCZOS)
    frames = [build_frame(art, i) for i in range(COUNT)]

    sheet = Image.new("RGB", (COLS * W, ROWS * H), (0, 0, 0))
    for i, fr in enumerate(frames):
        sheet.paste(fr, ((i % COLS) * W, (i // COLS) * H))
    sheet.save(OUT_SHEET, quality=86, subsampling=2, optimize=True)
    print("sheet", sheet.size, os.path.getsize(OUT_SHEET))

    gif_frames = [fr.convert("P", palette=Image.ADAPTIVE, colors=96) for fr in frames]
    gif_frames[0].save(os.path.join(OUT_DIR, "SplashPreview.gif"), save_all=True,
                       append_images=gif_frames[1:], duration=int(1000 / FPS), loop=0, optimize=True)
    print("gif", os.path.getsize(os.path.join(OUT_DIR, "SplashPreview.gif")))

    picks = [0, 5, 10, 15, 20, 25]
    contact = Image.new("RGB", (3 * 400, 2 * 240), (0, 0, 0))
    for i, p in enumerate(picks):
        contact.paste(frames[p].resize((400, 240), Image.LANCZOS), ((i % 3) * 400, (i // 3) * 240))
    contact.save(os.path.join(OUT_DIR, "SplashContact.png"))
    print("contact", contact.size)


if __name__ == "__main__":
    main()
