#!/usr/bin/env python3
"""版本号同步：把仓库根 `version.props` 的唯一真源刷到手机端派生文件与文档。

为什么需要它：Flutter 的 `pubspec.yaml` 不允许 `version:` 引用外部文件，Dart 源码
也无法在运行时读 XML；所以手机端保留两个生成物——
`mobile/pubspec.yaml` 的 `version:` 行与 `mobile/lib/app_info.dart` 的 version 常量。
本脚本负责把 `version.props` 写进这两处，并刷新 README / mobile README 的版本展示。
桌面端不需要同步：`desktop/src/Directory.Build.props` 直接 Import `version.props`。

用法（仓库根目录）：
    python tools/sync_version.py          # 写入（改动后打印命中项）
    python tools/sync_version.py --check  # 只校验，不一致返回 1（发版脚本/CI 用）
"""
from __future__ import annotations

import re
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

REPO = Path(__file__).resolve().parent.parent
VERSION_PROPS = REPO / "version.props"
PUBSPEC = REPO / "mobile" / "pubspec.yaml"
APP_INFO = REPO / "mobile" / "lib" / "app_info.dart"
README = REPO / "README.md"
MOBILE_README = REPO / "mobile" / "README.md"

APP_INFO_TEMPLATE = """/// 应用版本（生成文件，勿手改）。
///
/// 唯一真源：仓库根 `version.props` 的 `MobileVersion` / `MobileBuildNumber`。
/// 改版本后运行 `python tools/sync_version.py`（`tools/build_release.py` 会自动调用）；
/// `pubspec.yaml` 的 `version:` 行与本文件由同一脚本生成，两处永远一致。
/// 手机端不发版号给用户看，但登录页和设置页必须显示同一个值，
/// 不允许两处各写一个对不上——桌面端 `AppInfo` 同一条纪律。
class AppInfo {{
  const AppInfo._();

  static const String version = '{version}';
  static const String label = 'v$version';
  static const String productLabel = '司南 $label';
}}
"""


def read_versions() -> tuple[str, str, int]:
    """读 version.props，返回 (桌面版本, 手机版本, 手机 build number)。"""
    if not VERSION_PROPS.exists():
        raise SystemExit(f"找不到唯一版本源：{VERSION_PROPS}")
    root = ET.parse(VERSION_PROPS).getroot()
    props = root.find("PropertyGroup")
    if props is None:
        raise SystemExit("version.props 缺少 <PropertyGroup>")

    def value(name: str) -> str:
        node = props.find(name)
        if node is None or not (node.text or "").strip():
            raise SystemExit(f"version.props 缺少 <{name}>")
        return node.text.strip()

    desktop = value("DesktopVersion")
    mobile = value("MobileVersion")
    build = value("MobileBuildNumber")
    if not re.fullmatch(r"\d+\.\d+\.\d+", desktop):
        raise SystemExit(f"DesktopVersion 不是三段式版本号：{desktop}")
    if not re.fullmatch(r"\d+\.\d+\.\d+", mobile):
        raise SystemExit(f"MobileVersion 不是三段式版本号：{mobile}")
    if not build.isdigit():
        raise SystemExit(f"MobileBuildNumber 必须是整数：{build}")
    return desktop, mobile, int(build)


def replace_in_text(text: str, label: str, pattern: str, replacement: str,
                    expected: str, hits: list[str]) -> str:
    """按正则替换一段文本；expected 校验替换后确实出现目标值。"""
    new_text, count = re.subn(pattern, replacement, text, flags=re.MULTILINE)
    if count == 0:
        raise SystemExit(f"{label} 中找不到版本占位：{pattern}")
    if expected not in new_text:
        raise SystemExit(f"{label} 替换后未出现 {expected}")
    if expected not in text:
        hits.append(f"{label} → {expected}")
    return new_text


def plan(desktop: str, mobile: str, build: int) -> tuple[dict[Path, str], list[str]]:
    """计算所有派生文件的目标内容（不落盘，便于 --check 复用）。"""
    hits: list[str] = []
    files: dict[Path, str] = {}

    pubspec = PUBSPEC.read_text(encoding="utf-8")
    files[PUBSPEC] = replace_in_text(
        pubspec, "mobile/pubspec.yaml",
        r"^version:\s*\d+\.\d+\.\d+\+\d+\s*$",
        f"version: {mobile}+{build}",
        f"version: {mobile}+{build}", hits)

    current_app = APP_INFO.read_text(encoding="utf-8")
    target_app = APP_INFO_TEMPLATE.format(version=mobile)
    if current_app != target_app:
        hits.append(f"mobile/lib/app_info.dart → {mobile}")
    files[APP_INFO] = target_app

    readme = README.read_text(encoding="utf-8")
    readme = replace_in_text(
        readme, "README.md",
        r"version-v\d+\.\d+\.\d+-[0-9A-Fa-f]{6}",
        f"version-v{desktop}-0071E3",
        f"version-v{desktop}-0071E3", hits)
    readme = replace_in_text(
        readme, "README.md",
        r"司南_\d+\.\d+\.\d+_win-x64\.zip",
        f"司南_{desktop}_win-x64.zip",
        f"司南_{desktop}_win-x64.zip", hits)
    readme = replace_in_text(
        readme, "README.md",
        r"司南_\d+\.\d+\.\d+_安装包\.exe",
        f"司南_{desktop}_安装包.exe",
        f"司南_{desktop}_安装包.exe", hits)
    readme = replace_in_text(
        readme, "README.md",
        r"手机端版本 v\d+\.\d+\.\d+",
        f"手机端版本 v{mobile}",
        f"手机端版本 v{mobile}", hits)
    for pattern, target in (
        (r"司南_\d+\.\d+\.\d+_arm64-v8a\.apk", f"司南_{mobile}_arm64-v8a.apk"),
        (r"司南_\d+\.\d+\.\d+_armeabi-v7a\.apk", f"司南_{mobile}_armeabi-v7a.apk"),
        (r"司南_\d+\.\d+\.\d+\.apk", f"司南_{mobile}.apk"),
    ):
        readme = replace_in_text(readme, "README.md", pattern, target, target, hits)
    files[README] = readme

    mobile_readme = MOBILE_README.read_text(encoding="utf-8")
    mobile_readme = replace_in_text(
        mobile_readme, "mobile/README.md",
        r"`\d+\.\d+\.\d+\+\d+`",
        f"`{mobile}+{build}`",
        f"`{mobile}+{build}`", hits)
    for pattern, target in (
        (r"司南_\d+\.\d+\.\d+_arm64-v8a\.apk", f"司南_{mobile}_arm64-v8a.apk"),
        (r"司南_\d+\.\d+\.\d+_armeabi-v7a\.apk", f"司南_{mobile}_armeabi-v7a.apk"),
        (r"司南_\d+\.\d+\.\d+\.apk", f"司南_{mobile}.apk"),
    ):
        mobile_readme = replace_in_text(
            mobile_readme, "mobile/README.md", pattern, target, target, hits)
    files[MOBILE_README] = mobile_readme

    return files, hits


def sync(verbose: bool = True) -> list[str]:
    """写入所有派生文件，返回变更摘要。发版脚本直接调用本函数。"""
    desktop, mobile, build = read_versions()
    files, hits = plan(desktop, mobile, build)
    for path, content in files.items():
        old = path.read_text(encoding="utf-8") if path.exists() else None
        if old != content:
            path.write_text(content, encoding="utf-8", newline="")
    if verbose:
        if hits:
            print(f"[version] version.props: 桌面 {desktop} / 手机 {mobile}+{build}")
            for line in hits:
                print(f"[version]   {line}")
        else:
            print(f"[version] 已一致：桌面 {desktop} / 手机 {mobile}+{build}")
    return hits


def check() -> int:
    desktop, mobile, build = read_versions()
    files, _ = plan(desktop, mobile, build)
    stale = [p for p, content in files.items()
             if not p.exists() or p.read_text(encoding="utf-8") != content]
    if stale:
        print("[version] 以下文件与 version.props 不一致，请运行 python tools/sync_version.py：")
        for path in stale:
            print(f"[version]   - {path.relative_to(REPO)}")
        return 1
    print(f"[version] 一致：桌面 {desktop} / 手机 {mobile}+{build}")
    return 0


if __name__ == "__main__":
    if "--check" in sys.argv[1:]:
        raise SystemExit(check())
    sync()
