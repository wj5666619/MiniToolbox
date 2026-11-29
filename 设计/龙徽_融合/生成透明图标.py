# 从 B_玄绿赤印.png 生成透明圆形 ICO（16–256 px，十档）
# 用法：python 生成透明图标.py
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent
SRC = ROOT / "B_玄绿赤印.png"
OUT_ICO = ROOT / "B_玄绿赤印_透明.ico"
OUT_PNG = ROOT / "B_玄绿赤印_透明512.png"

# 1536×1536 母图：圆心 (767.5, 767.5)，金边外缘半径 606 px
CENTER = 767.5
RADIUS = 606
SIZES = [16, 20, 24, 32, 40, 48, 64, 96, 128, 256]


def circle_art(size: int) -> Image.Image:
    src = Image.open(SRC).convert("RGB")
    box = (
        int(CENTER - RADIUS),
        int(CENTER - RADIUS),
        int(CENTER + RADIUS),
        int(CENTER + RADIUS),
    )
    art = src.crop(box).resize((size, size), Image.Resampling.LANCZOS).convert("RGBA")
    # 8× 超采样蒙版，内缩 1.2 px，去掉金边外的暗色残留
    ss = 8
    mask = Image.new("L", (size * ss, size * ss), 0)
    inset = 1.2 * ss
    ImageDraw.Draw(mask).ellipse(
        (inset, inset, size * ss - 1 - inset, size * ss - 1 - inset),
        fill=255,
    )
    art.putalpha(mask.resize((size, size), Image.Resampling.LANCZOS))
    return art


def main() -> None:
    arts = [circle_art(s) for s in SIZES]
    arts[-1].save(OUT_ICO, sizes=[(s, s) for s in SIZES], append_images=arts[:-1])
    circle_art(512).save(OUT_PNG)
    print(f"saved {OUT_ICO} ({OUT_ICO.stat().st_size} bytes), {OUT_PNG}")


if __name__ == "__main__":
    main()
