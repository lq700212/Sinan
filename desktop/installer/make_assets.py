#!/usr/bin/env python3
"""生成司南安装向导的品牌图片（欢迎页大图 + 右上角小图）。

Inno Setup 的现代向导（WizardStyle=modern）支持 PNG：
- WizardImageFile      164×314，欢迎/完成页左侧大图；
- WizardSmallImageFile 55×55，内页右上角小图。
图片用 4 倍超采样再缩放，保证圆角与文字边缘干净；色板与桌面端主题一致
（主色 #0071E3，渐变 #3FA2FF → #0061D5，与品牌磁勺图标同源）。改完运行本脚本重新生成即可：

    python desktop/installer/make_assets.py
"""
from __future__ import annotations

import math
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parent
ASSETS = ROOT / "assets"
FONT_BOLD = Path(r"C:\Windows\Fonts\msyhbd.ttc")
FONT_REGULAR = Path(r"C:\Windows\Fonts\msyh.ttc")

SS = 4  # 超采样倍数
BLUE = (0, 113, 227)      # #0071E3 系统蓝（主色）
SKY = (63, 162, 255)      # #3FA2FF 渐变亮端
DEEP = (0, 97, 213)       # #0061D5 渐变深端
CREAM = (245, 245, 247)   # #F5F5F7 中性底（保留给后续扩展）


def font(path: Path, size: int) -> ImageFont.FreeTypeFont:
    if not path.exists():
        raise SystemExit(f"缺少字体：{path}")
    return ImageFont.truetype(str(path), size)


def vertical_gradient(size: tuple[int, int], top: tuple[int, int, int],
                      bottom: tuple[int, int, int]) -> Image.Image:
    w, h = size
    image = Image.new("RGB", size)
    draw = ImageDraw.Draw(image)
    for y in range(h):
        t = y / max(1, h - 1)
        color = tuple(round(top[i] + (bottom[i] - top[i]) * t) for i in range(3))
        draw.line([(0, y), (w, y)], fill=color)
    return image


def add_glow(image: Image.Image, center: tuple[float, float], radius: float,
             alpha: int) -> None:
    """叠一团柔光：白色径向渐变，用高斯模糊抹掉硬边。"""
    w, h = image.size
    glow = Image.new("L", (w, h), 0)
    draw = ImageDraw.Draw(glow)
    cx, cy = center
    steps = 28
    for i in range(steps, 0, -1):
        t = i / steps
        r = radius * t
        value = int(alpha * (1 - t) ** 2)
        draw.ellipse([cx - r, cy - r, cx + r, cy + r], fill=value)
    glow = glow.filter(ImageFilter.GaussianBlur(radius * 0.12))
    # 用 alpha_composite 而不是 paste：小图在圆角裁切后才加光，paste 会把
    # 圆角外的透明像素刷成不透明白底，破坏圆角。
    white = Image.new("RGBA", (w, h), (255, 255, 255, 0))
    white.putalpha(glow)
    image.alpha_composite(white)


def draw_ladle(image: Image.Image, cx: float, cy: float, scale: float,
               color: tuple[int, int, int, int] = (255, 255, 255, 255)) -> None:
    """画「司南磁勺」符号：圆形勺头 + 细柄，整体旋转 -38°（与 logo 同角度）。"""
    layer = Image.new("RGBA", image.size, (0, 0, 0, 0))
    draw = ImageDraw.Draw(layer)
    angle = math.radians(-38)
    # 勺头
    bowl_r = 13 * scale
    draw.ellipse([cx - bowl_r, cy - bowl_r, cx + bowl_r, cy + bowl_r], fill=color)
    # 勺柄：从勺心沿旋转方向延伸的细长梯形
    length = 34 * scale
    half_w = 3.2 * scale
    dx, dy = math.cos(angle), math.sin(angle)
    px, py = -dy, dx
    points = [
        (cx + px * half_w, cy + py * half_w),
        (cx + dx * length + px * half_w * 0.55, cy + dy * length + py * half_w * 0.55),
        (cx + dx * length - px * half_w * 0.55, cy + dy * length - py * half_w * 0.55),
        (cx - px * half_w, cy - py * half_w),
    ]
    draw.polygon(points, fill=color)
    image.alpha_composite(layer)


def make_large() -> Image.Image:
    """欢迎页左侧大图：164×314，系统蓝渐变 + 磁勺 + 司南。"""
    target = (164, 314)
    size = (target[0] * SS, target[1] * SS)
    image = vertical_gradient(size, SKY, DEEP).convert("RGBA")

    # 柔光与同心环：呼应"司南"转盘，也避免大图看起来只是纯色块。
    add_glow(image, (size[0] * 0.22, size[1] * 0.20), size[0] * 0.55, 92)
    add_glow(image, (size[0] * 0.86, size[1] * 0.72), size[0] * 0.42, 54)
    ring = Image.new("RGBA", size, (0, 0, 0, 0))
    ring_draw = ImageDraw.Draw(ring)
    cx, cy = size[0] / 2, size[1] * 0.36
    for radius, alpha in ((118 * SS, 46), (152 * SS, 30), (186 * SS, 18)):
        ring_draw.ellipse([cx - radius, cy - radius, cx + radius, cy + radius],
                          outline=(255, 255, 255, alpha), width=1 * SS)
    image.alpha_composite(ring)

    # 顶部品牌字 + 磁勺
    draw_ladle(image, cx, size[1] * 0.22, SS * 1.05, (255, 255, 255, 235))

    title_font = font(FONT_BOLD, int(30 * SS))
    subtitle_font = font(FONT_REGULAR, int(9.2 * SS))
    caption_font = font(FONT_REGULAR, int(7.6 * SS))

    draw = ImageDraw.Draw(image)
    title = "司南"
    box = draw.textbbox((0, 0), title, font=title_font)
    draw.text((cx - (box[2] - box[0]) / 2, size[1] * 0.40), title,
              font=title_font, fill=(255, 255, 255, 250))

    line_y = size[1] * 0.52
    draw.line([(size[0] * 0.24, line_y), (size[0] * 0.76, line_y)],
              fill=(255, 255, 255, 90), width=1 * SS)

    subtitle = "安装调试问题闭环系统"
    box = draw.textbbox((0, 0), subtitle, font=subtitle_font)
    draw.text((cx - (box[2] - box[0]) / 2, size[1] * 0.56), subtitle,
              font=subtitle_font, fill=(255, 255, 255, 225))

    hint = "P7391 · 现场问题闭环"
    box = draw.textbbox((0, 0), hint, font=caption_font)
    draw.text((cx - (box[2] - box[0]) / 2, size[1] * 0.62), hint,
              font=caption_font, fill=(255, 255, 255, 150))

    # 底部一条白色细线，收住大图下沿（中性，不再用暖金）
    draw.line([(0, size[1] - 3 * SS), (size[0], size[1] - 3 * SS)],
              fill=(255, 255, 255, 90), width=2 * SS)

    # 圆角裁切（与安装器卡片观感一致）
    mask = Image.new("L", size, 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, size[0] - 1, size[1] - 1],
                                           radius=10 * SS, fill=255)
    image.putalpha(mask)
    return image.resize(target, Image.LANCZOS)


def make_small() -> Image.Image:
    """右上角小图：55×55，系统蓝底圆角 + 白色磁勺。"""
    target = (55, 55)
    size = (target[0] * SS, target[1] * SS)
    image = Image.new("RGBA", size, (0, 0, 0, 0))
    draw = ImageDraw.Draw(image)
    draw.rounded_rectangle([0, 0, size[0] - 1, size[1] - 1],
                           radius=13 * SS, fill=(*BLUE, 255))
    add_glow(image, (size[0] * 0.28, size[1] * 0.22), size[0] * 0.55, 110)
    draw_ladle(image, size[0] / 2, size[1] / 2, SS * 0.78, (255, 255, 255, 255))

    mask = Image.new("L", size, 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, size[0] - 1, size[1] - 1],
                                           radius=13 * SS, fill=255)
    image.putalpha(mask)
    return image.resize(target, Image.LANCZOS)


def main() -> None:
    ASSETS.mkdir(parents=True, exist_ok=True)
    large = make_large()
    small = make_small()
    large.save(ASSETS / "wizard-large.png")
    small.save(ASSETS / "wizard-small.png")
    print(f"[installer] {ASSETS / 'wizard-large.png'}  {large.size}")
    print(f"[installer] {ASSETS / 'wizard-small.png'}  {small.size}")


if __name__ == "__main__":
    main()
