# -*- coding: utf-8 -*-
"""生成手机端启动器图标（与 splash 页 BrandMark 同一枚图形）。

背景：客户 2026-11-29 反馈"打包出来的 APK 图标要和 splash 页面一样"。此前
`mipmap-*/ic_launcher.png` 用的是 `docs/branding/logo-2-ladle.svg` 的圆角方块渐变版，
与 App 内 `BrandMark`（圆形纯色地盘）不一致。

几何以 `mobile/lib/widgets/brand_mark.dart` 的 `LadleMarkPainter` 为准（128 设计坐标）：
- 地盘：半径 64 实心圆，纯色 #0071E3（= colors.xml 的 ic_launcher_background，2026-12 改系统蓝）
- 圆环：半径 36，线宽 5，白色 45% 叠在蓝底上
- 磁勺：绕 (64,64) 逆时针 38°，勺头圆 (64,44) r=15 + 上宽下尖柄（与 logo-2-ladle.svg / ic_launcher_foreground.xml 同源）

输出五档 legacy mipmap PNG（48/72/96/144/192），圆外透明。Android 8+ 走
`mipmap-anydpi-v26/ic_launcher.xml`（蓝色底 + 矢量前景），本脚本不覆盖它。

用法：`python tools/make_mobile_icons.py`（需要 Pillow）。
"""

import math
import os

from PIL import Image, ImageDraw

REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT_ROOT = os.path.join(REPO, "mobile", "android", "app", "src", "main", "res")
SIZES = {"mdpi": 48, "hdpi": 72, "xhdpi": 96, "xxhdpi": 144, "xxxhdpi": 192}
SUPERSAMPLE = 8
PLATE = (0, 113, 227, 255)  # #0071E3，与 colors.xml / BrandMark 同色


def _rot(point, pivot=(64.0, 64.0), degrees=-38.0):
    """绕 pivot 旋转（度；-38° 与 SVG rotate(-38 64 64) / Flutter canvas.rotate 一致）。"""
    rad = math.radians(degrees)
    cos_a, sin_a = math.cos(rad), math.sin(rad)
    x, y = point[0] - pivot[0], point[1] - pivot[1]
    return pivot[0] + x * cos_a - y * sin_a, pivot[1] + x * sin_a + y * cos_a


def draw_mark(size):
    """按 128 设计坐标绘制一枚图标，返回 RGBA 图。"""
    canvas = size * SUPERSAMPLE
    k = canvas / 128.0  # 设计坐标 -> 画布坐标
    img = Image.new("RGBA", (canvas, canvas), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)

    # 地盘实心圆（半径 64，整枚图标就是一个圆）
    draw.ellipse([0, 0, canvas - 1, canvas - 1], fill=PLATE)

    # 地盘圆环：白色 45% 覆盖在蓝色地盘上（与 BrandMark / 矢量前景同一透明度）。
    # ImageDraw 不做 alpha 合成，直接写半透明白会把底下蓝色挖成半透明
    # （启动器深色壁纸下圆环发灰）；这里手工混合成不透明色，与 Flutter 绘制同观感。
    ring_color = tuple(round(c * 0.55 + 255 * 0.45) for c in PLATE[:3]) + (255,)
    ring_r = 36 * k
    ring_w = max(1, round(5 * k))
    cx = cy = canvas / 2.0
    draw.ellipse(
        [cx - ring_r, cy - ring_r, cx + ring_r, cy + ring_r],
        outline=ring_color,
        width=ring_w,
    )

    white = (255, 255, 255, 255)

    # 勺头：圆心 (64,44) 半径 15（旋转后仍是圆，圆心随旋转移动）
    hx, hy = _rot((64.0, 44.0))
    draw.ellipse(
        [(hx - 15) * k, (hy - 15) * k, (hx + 15) * k, (hy + 15) * k],
        fill=white,
    )

    # 勺柄：上宽下尖的多边形，顶点逐个旋转（与 SVG / BrandMark 同一组坐标）
    stem = [(56, 51), (72, 51), (67, 82), (64, 90), (61, 82)]
    pts = [_rot(p) for p in stem]
    draw.polygon([(x * k, y * k) for x, y in pts], fill=white)

    return img.resize((size, size), Image.LANCZOS)


def main():
    for folder, size in SIZES.items():
        path = os.path.join(OUT_ROOT, f"mipmap-{folder}", "ic_launcher.png")
        draw_mark(size).save(path, "PNG", optimize=True)
        print(f"{path}  {size}x{size}")


if __name__ == "__main__":
    main()
