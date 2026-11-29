"""设置模块：账号菜单 → 系统设置 → 分组标题齐全。

入口不写死用户名（现场可能换人），按「右上角 Button」定位：
刷新按钮在它左边，x 起点更小，用 min_x 排除。
"""

from __future__ import annotations

from ..runner import Context, case


@case('settings.open', module='settings', desc='账号菜单进入系统设置', order=130)
def settings_open(ctx: Context) -> None:
    ctx.ensure_shell()
    width, height = ctx.ui.screen
    # 顶栏最右侧的账号药丸（PopupMenuButton）。退出按钮删除后它就是最右可点元素，
    # 但药丸右缘留了窗口按钮间距，x1 落在 0.79*width 附近，阈值放到 0.75。
    account = ctx.ui.find(cls='Button', min_x=int(width * 0.75), max_y=int(height * 0.2))
    ctx.ui.tap(node=account)

    ctx.expect_text('系统设置')
    ctx.ui.tap('系统设置', contains=False)
    for title in ('关于', '外观', '数据', '演示数据', '本地数据库', '修改密码', '编辑资料'):
        ctx.expect_text(title)

    ctx.ui.press_back()
    ctx.ensure_shell()
