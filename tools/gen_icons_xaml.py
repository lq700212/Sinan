# -*- coding: utf-8 -*-
"""把设计稿的图标几何（docs/_build/make_icons.py）转成 WPF Geometry 资源字典。"""
import io
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BUILD = os.path.join(ROOT, "docs", "_build")
sys.path.insert(0, os.path.abspath(BUILD))
import make_icons  # noqa: E402

OUT = os.path.join(ROOT, "desktop", "src", "Sinan.App", "Themes", "Sinan.Icons.xaml")

NAMES = {
    "home": "Home", "grid": "Grid", "list": "List", "swap": "Swap", "chart": "Chart",
    "gear": "Gear", "menu": "Menu", "photo": "Photo", "clock": "Clock", "bars": "Bars",
    "doc": "Doc", "chip": "Chip", "pie": "Pie", "people": "People", "warning": "Warning",
    "pencil": "Pencil", "info": "Info", "ellipsis": "Ellipsis", "person": "Person",
    "lock": "Lock", "search": "Search", "keyboard": "Keyboard", "plus": "Plus",
    "check": "Check", "xmark": "Xmark", "chevleft": "ChevLeft", "chevright": "ChevRight",
    "chevdown": "ChevDown", "dotfill": "DotFill", "dotline": "DotLine",
    "arrowup": "ArrowUp", "arrowright": "ArrowRight", "arrowleft": "ArrowLeft",
    "import": "Import", "sync": "Sync", "qrcode": "QrCode", "phone": "Phone",
    "camera": "Camera", "copy": "Copy", "split": "Split", "signal": "Signal",
    "moon": "Moon", "sun": "Sun",
    "minus": "Minus", "square": "Square",
}

# 弹窗标题栏（Kaleidoscope TitleBar.TitleIcon）用填充渲染（Path.Fill，12×12），
# 与页面里的描边图标分开维护：这里是 24×24 的实心版，对应设计稿弹窗标题图标语义。
FILLED = {
    "Plus": "F1 M10.6,4 H13.4 V10.6 H20 V13.4 H13.4 V20 H10.6 V13.4 H4 V10.6 H10.6 Z",
    "Swap": ("F1 M3.8,9.6 L10.2,5.4 V8.2 H20 V11 H10.2 V13.8 Z "
             "M20.2,14.4 L13.8,18.6 V15.8 H4 V13 H13.8 V10.2 Z"),
    "Import": ("F1 M10.9,3.4 H13.1 V10.4 H16.4 L12,15.2 L7.6,10.4 H10.9 Z "
               "M4.4,15.4 H6.8 V18.4 H17.2 V15.4 H19.6 V20.6 H4.4 Z"),
    "Clock": ("F0 M12,3 A9,9 0 1 0 12,21 A9,9 0 1 0 12,3 Z "
              "M12,5.4 A6.6,6.6 0 1 1 12,18.6 A6.6,6.6 0 1 1 12,5.4 Z "
              "M11,6.8 H13 V11.8 L16.6,14 L15.6,15.7 L11,13.1 Z"),
    "Lock": ("F0 M6,10.4 H18 A2,2 0 0 1 20,12.4 V19 A2,2 0 0 1 18,21 H6 A2,2 0 0 1 4,19 V12.4 A2,2 0 0 1 6,10.4 Z "
             "M8,10.4 V7.2 A4,4 0 0 1 16,7.2 V10.4 H13.8 V7.2 A1.8,1.8 0 0 0 10.2,7.2 V10.4 Z "
             "M11.2,13.2 H12.8 V17.6 H11.2 Z"),
    "Pencil": ("F1 M15.6,5.2 L18.8,8.4 L20.4,6.8 A1.1,1.1 0 0 0 20.4,5.2 L18.8,3.6 A1.1,1.1 0 0 0 17.2,3.6 Z "
               "M14.4,6.4 L3.8,17 L3,21 L7,20.2 L17.6,9.6 Z"),
    "Warning": ("F0 M11,4.1 A1.2,1.2 0 0 1 13,4.1 L21.4,19.2 A1.2,1.2 0 0 1 20.4,21 H3.6 A1.2,1.2 0 0 1 2.6,19.2 Z "
                "M11,9 H13 V14.6 H11 Z M11,15.8 H13 V17.8 H11 Z"),
    "QrCode": ("F0 M3.5,3.5 H11 V11 H3.5 Z M5.3,5.3 V9.2 H9.2 V5.3 Z M6.5,6.5 H8 V8 H6.5 Z "
               "M13,3.5 H20.5 V11 H13 Z M14.8,5.3 V9.2 H18.7 V5.3 Z M16,6.5 H17.5 V8 H16 Z "
               "M3.5,13 H11 V20.5 H3.5 Z M5.3,14.8 V18.7 H9.2 V14.8 Z M6.5,16 H8 V17.5 H6.5 Z "
               "M13,13 H15.2 V15.2 H13 Z M16.8,13 H18.6 V14.6 H16.8 Z M19,13 H20.5 V15.5 H19 Z "
               "M13,16.4 H14.6 V18 H13 Z M15.8,16.6 H18.2 V18.8 H15.8 Z M19,17 H20.5 V20.5 H19 Z "
               "M13.2,19 H16.8 V20.5 H13.2 Z"),
    "Photo": ("F0 M5.8,4.6 H18.2 A2.6,2.6 0 0 1 20.8,7.2 V16.8 A2.6,2.6 0 0 1 18.2,19.4 H5.8 A2.6,2.6 0 0 1 3.2,16.8 V7.2 A2.6,2.6 0 0 1 5.8,4.6 Z "
              "M8.4,7.6 A1.7,1.7 0 1 0 8.4,11 A1.7,1.7 0 1 0 8.4,7.6 Z "
              "M4.8,17.2 L9.6,11.6 L12.8,15 L15.4,12.4 L19.4,17.2 Z"),
    "Copy": ("F0 M6.0,3.8 H14.2 A2.2,2.2 0 0 1 16.4,6.0 H6.0 V14.2 A2.2,2.2 0 0 1 3.8,16.4 V6.0 A2.2,2.2 0 0 1 6.0,3.8 Z "
             "M10.4,8.2 H18.2 A2.2,2.2 0 0 1 20.4,10.4 V18.2 A2.2,2.2 0 0 1 18.2,20.4 H10.4 A2.2,2.2 0 0 1 8.2,18.2 V10.4 A2.2,2.2 0 0 1 10.4,8.2 Z"),
    "Info": ("F0 M12,3 A9,9 0 1 0 12,21 A9,9 0 1 0 12,3 Z "
             "M11,10 H13 V17.4 H11 Z M11,6.6 H13 V8.8 H11 Z"),
    "Camera": ("F0 M8.4,4.6 H15.6 L17.2,7.2 H19.4 A2.4,2.4 0 0 1 21.8,9.6 V17.8 A2.4,2.4 0 0 1 19.4,20.2 H4.6 A2.4,2.4 0 0 1 2.2,17.8 V9.6 A2.4,2.4 0 0 1 4.6,7.2 H6.8 Z "
               "M12,9.4 A4,4 0 1 0 12,17.4 A4,4 0 1 0 12,9.4 Z"),
}


def n(v):
    """数字保留两位小数并去掉尾零，避免 18.400000000000002 这类长尾。"""
    s = f"{v:.2f}".rstrip("0").rstrip(".")
    return "0" if s in ("", "-0") else s


def circle_path(cx, cy, r):
    return (f"M{n(cx - r)},{n(cy)} A{n(r)},{n(r)} 0 1 0 {n(cx + r)},{n(cy)} "
            f"A{n(r)},{n(r)} 0 1 0 {n(cx - r)},{n(cy)} Z")


def rect_path(x, y, w, h, rx=0.0):
    if rx <= 0:
        return f"M{n(x)},{n(y)} H{n(x + w)} V{n(y + h)} H{n(x)} Z"
    rx = min(rx, w / 2, h / 2)
    return (f"M{n(x + rx)},{n(y)} H{n(x + w - rx)} A{n(rx)},{n(rx)} 0 0 1 {n(x + w)},{n(y + rx)} "
            f"V{n(y + h - rx)} A{n(rx)},{n(rx)} 0 0 1 {n(x + w - rx)},{n(y + h)} "
            f"H{n(x + rx)} A{n(rx)},{n(rx)} 0 0 1 {n(x)},{n(y + h - rx)} "
            f"V{n(y + rx)} A{n(rx)},{n(rx)} 0 0 1 {n(x + rx)},{n(y)} Z")


def svg_to_wpf(body):
    """把设计稿 SVG 片段转成单条 WPF path 字符串（只保留描边几何）。"""
    parts = []
    for m in re.finditer(r"<(path|circle|rect)\b([^>]*?)/>", body):
        tag, attrs = m.group(1), m.group(2)
        a = dict(re.findall(r"(\w[\w-]*)='([^']*)'", attrs))
        if tag == "path":
            parts.append(a["d"].strip())
        elif tag == "circle":
            parts.append(circle_path(float(a["cx"]), float(a["cy"]), float(a["r"])))
        elif tag == "rect":
            x, y = float(a["x"]), float(a["y"])
            w, h = float(a["width"]), float(a["height"])
            rx = float(a.get("rx", 0) or 0)
            parts.append(rect_path(x, y, w, h, rx))
    return " ".join(parts)


def main():
    lines = [
        "<!--",
        "  ============================================================================",
        "  司南 · 线性图标几何（WPF Geometry 资源）",
        "  ············································································",
        "  24×24 网格，与设计稿 docs/_build/make_icons.py 的 SVG 路径逐点同源。",
        "  由 GlyphIcon 控件按描边渲染（PenLineCap=Round），颜色继承父级 TextElement.Foreground。",
        "  本文件由 tools/gen_icons_xaml.py 生成，改图标请改设计稿脚本后重新生成。",
        "  ============================================================================",
        "-->",
        '<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"',
        '                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">',
        "",
    ]
    for key, body in make_icons.PATHS.items():
        name = NAMES.get(key, key.capitalize())
        d = svg_to_wpf(body)
        lines.append(f'    <Geometry x:Key="Ico.{name}">{d}</Geometry>')
    lines.append("")
    lines.append("    <!-- 弹窗标题栏用实心图标（TitleIcon 走 Path.Fill，12×12） -->")
    for name, d in FILLED.items():
        lines.append(f'    <Geometry x:Key="Ico.Fill.{name}">{d}</Geometry>')
    lines.append("")
    lines.append("</ResourceDictionary>")
    lines.append("")
    io.open(OUT, "w", encoding="utf-8", newline="\n").write("\n".join(lines))
    print("wrote", OUT, len(make_icons.PATHS), "icons")


if __name__ == "__main__":
    main()
