# -*- coding: utf-8 -*-
"""向 docs/_build/extra.css 追加「线性图标系统」（幂等，重复执行会替换旧段落）。"""
import io
import os
import re
from urllib.parse import quote

CSS_PATH = os.path.join(os.path.dirname(os.path.abspath(__file__)), "extra.css")

# 24×24 viewBox，1.7 描边、圆头圆角，统一 SF Symbols 气质。
# 只取 alpha（mask 用），黑色即"可见"，颜色由 currentColor 提供。
WRAP = ("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' "
        "stroke='black' stroke-width='1.7' stroke-linecap='round' "
        "stroke-linejoin='round'>{}</svg>")

PATHS = {
    # —— 导航 / 主结构 ——
    "home": "<path d='M3.4 10.9 12 3.5l8.6 7.4v8.2a1.3 1.3 0 0 1-1.3 1.3h-4.2v-6.3H8.9v6.3H4.7a1.3 1.3 0 0 1-1.3-1.3z'/>",
    "grid": ("<rect x='3.4' y='3.4' width='7.3' height='7.3' rx='2.2'/><rect x='13.3' y='3.4' width='7.3' height='7.3' rx='2.2'/>"
             "<rect x='3.4' y='13.3' width='7.3' height='7.3' rx='2.2'/><rect x='13.3' y='13.3' width='7.3' height='7.3' rx='2.2'/>"),
    "list": ("<circle cx='4.7' cy='6.4' r='1.1' fill='black' stroke='none'/><circle cx='4.7' cy='12' r='1.1' fill='black' stroke='none'/>"
             "<circle cx='4.7' cy='17.6' r='1.1' fill='black' stroke='none'/><path d='M8.8 6.4h11.8M8.8 12h11.8M8.8 17.6h11.8'/>"),
    "swap": "<path d='M3.8 9h12.4M12.6 5.4 16.2 9l-3.6 3.6'/><path d='M20.2 15H7.8M11.4 11.4 7.8 15l3.6 3.6'/>",
    "chart": "<path d='M3.8 20.4h16.4'/><path d='M7.4 20.4v-7.2M12 20.4V4.4M16.6 20.4v-9.4'/>",
    "gear": ("<path d='M10.4 3.4h3.2l.5 2.5c.7.3 1.3.7 1.9 1.2l2.4-.9 1.6 2.8-1.9 1.7c.1.4.1.9.1 1.3"
             "s0 .9-.1 1.3l1.9 1.7-1.6 2.8-2.4-.9c-.6.5-1.2.9-1.9 1.2l-.5 2.5h-3.2l-.5-2.5"
             "c-.7-.3-1.3-.7-1.9-1.2l-2.4.9L3 17.2l1.9-1.7c-.1-.4-.1-.9-.1-1.3s0-.9.1-1.3L3 11.2 4.6 8.4l2.4.9"
             "c.6-.5 1.2-.9 1.9-1.2z'/><circle cx='12' cy='12' r='2.9'/>"),
    "menu": "<path d='M3.8 6.6h16.4M3.8 12h16.4M3.8 17.4h16.4'/>",
    # —— 内容 / 卡片头部 ——
    "photo": ("<rect x='3.3' y='4.6' width='17.4' height='14.8' rx='2.6'/>"
              "<path d='M3.3 16.2 8.9 10.6l4.4 4.4 3.1-3.1 4.3 4.3'/><circle cx='8.2' cy='8.7' r='1.4'/>"),
    "clock": "<circle cx='12' cy='12' r='8.6'/><path d='M12 7.1V12l3.6 2.1'/>",
    "bars": "<path d='M4.2 8.4h15.6M4.2 12h10.4M4.2 15.6h7'/>",
    "doc": "<rect x='5.1' y='2.6' width='13.8' height='18.8' rx='2.4'/><path d='M8.5 7.4h7M8.5 12h7M8.5 16.6h4.4'/>",
    "chip": ("<rect x='6.6' y='6.6' width='10.8' height='10.8' rx='2.2'/>"
             "<path d='M9.6 3.2v3.4M14.4 3.2v3.4M9.6 17.4v3.4M14.4 17.4v3.4M3.2 9.6h3.4M3.2 14.4h3.4M17.4 9.6h3.4M17.4 14.4h3.4'/>"),
    "pie": "<path d='M12 3.4a8.6 8.6 0 1 0 8.6 8.6H12z'/><path d='M14.7 3.8a8.6 8.6 0 0 1 5.5 5.5h-5.5z'/>",
    "people": ("<circle cx='9' cy='8.3' r='3.3'/><path d='M2.7 20.2c0-3.6 2.8-5.9 6.3-5.9s6.3 2.3 6.3 5.9'/>"
               "<path d='M16.2 5.5a3.3 3.3 0 0 1 0 5.9'/><path d='M17.9 14.6c2.1.7 3.4 2.4 3.4 4.7'/>"),
    "warning": ("<path d='M12 3.6 21.4 20.2H2.6z'/><path d='M12 9.4v4.4'/>"
                "<circle cx='12' cy='17.1' r='.95' fill='black' stroke='none'/>"),
    "pencil": "<path d='M4.3 20.3v-3.6L15.7 5.3a2.3 2.3 0 0 1 3.2 3.2L7.5 19.9z'/><path d='M13.9 7.1l3.2 3.2'/>",
    "info": ("<circle cx='12' cy='12' r='8.6'/><path d='M12 10.9v5.5'/>"
             "<circle cx='12' cy='7.5' r='.95' fill='black' stroke='none'/>"),
    "ellipsis": ("<circle cx='5.6' cy='12' r='1.5' fill='black' stroke='none'/><circle cx='12' cy='12' r='1.5' fill='black' stroke='none'/>"
                 "<circle cx='18.4' cy='12' r='1.5' fill='black' stroke='none'/>"),
    # —— 表单 / 交互 ——
    "person": "<circle cx='12' cy='8.1' r='3.7'/><path d='M4.8 20.4c0-4 3.2-6.6 7.2-6.6s7.2 2.6 7.2 6.6'/>",
    "lock": ("<rect x='4.9' y='10.4' width='14.2' height='10.1' rx='2.6'/>"
             "<path d='M8.2 10.4V7.7a3.8 3.8 0 0 1 7.6 0v2.7'/><path d='M12 14.4v2.4'/>"),
    "search": "<circle cx='10.6' cy='10.6' r='6.4'/><path d='M15.4 15.4 20.4 20.4'/>",
    "keyboard": ("<rect x='2.5' y='6.3' width='19' height='11.4' rx='2.4'/>"
                 "<path d='M6 10h.01M9.4 10h.01M12.8 10h.01M16.2 10h.01M6 13.4h.01M9.4 13.4h.01M12.8 13.4h.01M16.2 13.4h.01M7.6 16.4h8.8'/>"),
    "plus": "<path d='M12 4.7v14.6M4.7 12h14.6'/>",
    "check": "<path d='M4.8 12.6 9.4 17.2 19.2 6.4'/>",
    "xmark": "<path d='M6.2 6.2 17.8 17.8M17.8 6.2 6.2 17.8'/>",
    "chevleft": "<path d='M14.6 5.2 7.8 12l6.8 6.8'/>",
    "chevright": "<path d='M9.4 5.2 16.2 12l-6.8 6.8'/>",
    "chevdown": "<path d='M5.6 9.2 12 15.6 18.4 9.2'/>",
    "dotfill": "<circle cx='12' cy='12' r='4.2' fill='black' stroke='none'/>",
    "dotline": "<circle cx='12' cy='12' r='8.2'/>",
    "arrowup": "<path d='M12 20V5.2M6.4 10.8 12 5.2l5.6 5.6'/>",
    "arrowright": "<path d='M3.6 12h16.6M14.6 6.4 20.2 12l-5.6 5.6'/>",
    "arrowleft": "<path d='M20.4 12H3.8M9.4 5.6 3.8 12l5.6 6.4'/>",
    # —— 数据交换 / 设备 ——
    "import": ("<path d='M12 3.6v10.4M7.9 10 12 14.1 16.1 10'/>"
               "<path d='M4.6 16.4v2.2a1.5 1.5 0 0 0 1.5 1.5h11.8a1.5 1.5 0 0 0 1.5-1.5v-2.2'/>"),
    "sync": "<path d='M12 4.4v15.2M7.9 8.5 12 4.4l4.1 4.1M7.9 15.5 12 19.6l4.1-4.1'/>",
    "qrcode": ("<rect x='3.4' y='3.4' width='6.6' height='6.6' rx='1.8'/><rect x='14' y='3.4' width='6.6' height='6.6' rx='1.8'/>"
               "<rect x='3.4' y='14' width='6.6' height='6.6' rx='1.8'/>"
               "<rect x='14' y='14' width='2.8' height='2.8' rx='.6' fill='black' stroke='none'/>"
               "<rect x='17.8' y='17.8' width='2.8' height='2.8' rx='.6' fill='black' stroke='none'/>"
               "<path d='M14 20.6h1.5M20.6 14v1.5'/>"),
    "phone": "<rect x='6.7' y='2.5' width='10.6' height='19' rx='2.7'/><path d='M10.6 5.1h2.8'/><path d='M10.3 18.7h3.4'/>",
    "camera": ("<path d='M3 9h3.2l1.9-2.7h7.8L17.8 9H21a1.4 1.4 0 0 1 1.4 1.4v7.4A1.4 1.4 0 0 1 21 19.2H3"
               "a1.4 1.4 0 0 1-1.4-1.4v-7.4A1.4 1.4 0 0 1 3 9z'/><circle cx='12' cy='13.8' r='3.5'/>"),
    "copy": ("<rect x='8.6' y='8.6' width='11.8' height='11.8' rx='2.6'/>"
             "<path d='M15.4 8.6V5.8a2.2 2.2 0 0 0-2.2-2.2H5.8a2.2 2.2 0 0 0-2.2 2.2v7.4a2.2 2.2 0 0 0 2.2 2.2h2.8'/>"),
    "split": "<rect x='3.4' y='5.4' width='17.2' height='13.2' rx='2.4'/><path d='M12 5.4v13.2'/>",
    "signal": "<path d='M4 19v-3M8.7 19v-6.4M13.4 19v-9.8M18.1 19v-13'/>",
    # —— 主题切换 ——
    "moon": "<path d='M20.6 14.8A8.9 8.9 0 0 1 9.2 3.4a8.9 8.9 0 1 0 11.4 11.4z'/>",
    "sun": ("<circle cx='12' cy='12' r='4.1'/><path d='M12 2.5v2.2M12 19.3v2.2M2.5 12h2.2M19.3 12h2.2"
            "M5.3 5.3l1.6 1.6M17.1 17.1l1.6 1.6M18.7 5.3l-1.6 1.6M6.9 17.1l-1.6 1.6'/>"),
    # —— 窗口控制（自绘标题栏的最小化 / 最大化按钮） ——
    "minus": "<path d='M5 12h14'/>",
    "square": "<rect x='5.2' y='5.2' width='13.6' height='13.6' rx='2.2'/>",
}

HEAD = """/* ==========================================================================
   线性图标系统（SF Symbols 风格）
   - 纯 CSS mask + currentColor：图标颜色自动跟随父级 color，
     明暗主题、选中态、状态色（ok/warn/ng）都不用出第二套资源。
   - 尺寸 = 1em，随 font-size 缩放；小容器（.ci/.pt-ico/.sd）单独校准。
   - 用法：<i class="ico i-home"></i>；页面里不再使用 ⌂ ◈ ▤ 这类几何字符。
   ========================================================================== */
i.ico{
  display:inline-block;width:1em;height:1em;flex:0 0 auto;vertical-align:-.14em;
  background:currentColor;border:0;border-radius:0;
  -webkit-mask:var(--ico) center/contain no-repeat;
          mask:var(--ico) center/contain no-repeat;
}
i.ico.i-plus{vertical-align:-.13em}
/* 导航/卡片头/手机底栏：字符原来按字号渲染，这里补半档，避免线性图标显得偏小 */
.page .nav-i i.ico{width:14px;height:14px;vertical-align:-.18em}
.page .card-h .ci i.ico{width:13px;height:13px;vertical-align:0}
.page .ph-tab .ic i.ico{width:17px;height:17px;vertical-align:0}
.page .ph-tab .fab i.ico{width:19px;height:19px;vertical-align:0}
.page .ph-input i.ico{width:13px;height:13px;vertical-align:0}
.page .dlg-title .ic i.ico{width:15px;height:15px;vertical-align:0}
.page .focus-ico i.ico{width:17px;height:17px;vertical-align:0}
.page .empty-ico i.ico{width:22px;height:22px;vertical-align:0}
.page .pt-ico i.ico{width:9px;height:9px;vertical-align:0}
.page .btn i.ico{width:13px;height:13px;vertical-align:-.16em;margin-right:5px}
.page .pg i.ico{width:10px;height:10px;vertical-align:0}
/* 小圆点里的对勾：14px 圆内只有 9px 可用，字符与图标都按 9px 校准 */
.page .stageitem .sd i.ico{width:9px;height:9px;vertical-align:0}
.page .ph-stage .dot i.ico{width:9px;height:9px;vertical-align:0}
/* 下拉选择器：chevron 靠右收尾 */
.page .tin.sel i.ico{margin-left:auto;width:11px;height:11px;color:var(--muted)}
/* 手机状态栏信号：两格/三格用透明度区分，不再用 ▮ 方块 */
.page .ph-status i.ico.i-signal{width:13px;height:11px;opacity:.9}
.page .ph-status i.ico.i-signal.s2{opacity:.55}

/* —— 图标数据（data URI 由 make_icons.py 生成；改图标改脚本，不手改这里） —— */
"""


def main():
    css = io.open(CSS_PATH, encoding="utf-8").read()
    # 幂等：先移除上一次生成的段落
    marker = "/* ==========================================================================\n   线性图标系统（SF Symbols 风格）"
    idx = css.find(marker)
    if idx >= 0:
        css = css[:idx].rstrip() + "\n"
    parts = [HEAD]
    for name, body in PATHS.items():
        svg = WRAP.format(body)
        uri = "data:image/svg+xml," + quote(svg, safe="")
        parts.append(f"i.ico.i-{name}{{--ico:url(\"{uri}\")}}\n")
    # 品牌图标与下拉箭头：顶栏 app-logo 统一为磁勺 SVG（与 app.ico / Android 同源），
    # .sel 的下拉箭头从 ▾ 字符换成同描边的线性 chevron。
    chev = quote(WRAP.format("<path d='M5.4 9.2 12 15.8 18.6 9.2'/>"), safe="")
    trailer = (
        "\n/* ==========================================================================\n"
        "   品牌图标与下拉箭头（2026-12 主色重设计）\n"
        "   - 顶栏 app-logo 原来是字符（司 / ▤ / ⇤ / ◱），统一成磁勺 SVG，\n"
        "     与 Android 启动图标、桌面 app.ico 同一几何、同一系统蓝。\n"
        "   - .sel 的箭头原来是 content:\"▾\" 字符，换成线性 chevron，与图标系统同描边。\n"
        "   ========================================================================== */\n"
        ".page .app-logo .app-brand{width:100%;height:100%;display:block;border-radius:7px}\n"
        ".sel::after{\n"
        "  content:\"\";position:absolute;right:8px;top:50%;width:9px;height:9px;\n"
        "  transform:translateY(-50%);background:currentColor;color:var(--muted);\n"
        "  -webkit-mask:url(\"@URI@\") center/contain no-repeat;\n"
        "          mask:url(\"@URI@\") center/contain no-repeat;\n"
        "  pointer-events:none;\n"
        "}\n"
    ).replace("@URI@", chev)
    css = css.rstrip() + "\n\n" + "".join(parts) + trailer
    io.open(CSS_PATH, "w", encoding="utf-8", newline="\n").write(css)
    print("icons", len(PATHS), "css lines", css.count("\n") + 1)


if __name__ == "__main__":
    main()
