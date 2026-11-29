#!/usr/bin/env python3
"""司南一键发版打包脚本（Windows 桌面端 + Android 现场端）。

为什么有这个脚本：发版要重复做同一串动作——升版本、跑双端测试、
dotnet self-contained 发布、Inno Setup 安装包、flutter release 打包、
核对 versionName/签名、再把产物改名成「司南_版本号」汇总。手敲容易漏步、
拿错包、忘记验证签名，所以统一收口到这个脚本，后续发版只调它。

用法（仓库根目录）：
    python tools/build_release.py                 # 双端：同步版本 -> 测试 -> 安装包/APK -> 校验
    python tools/build_release.py --mobile-only   # 只打 Android 包
    python tools/build_release.py --desktop-only  # 只打 Windows 安装包（另附绿色 zip）
    python tools/build_release.py --skip-tests    # 跳过测试，仅打包（改文档后快速出包）

产物（仓库根 dist/，文件名用软件中文名 + 版本号，便于直接发群/发 U 盘）：
    司南_<桌面版本>_安装包.exe       # 主交付：向导式安装、可选目录、桌面快捷方式
    司南_<桌面版本>_win-x64.zip      # 绿色版：解压即用（免安装）
    司南_<手机版本>.apk              # universal，分享首选
    司南_<手机版本>_arm64-v8a.apk
    司南_<手机版本>_armeabi-v7a.apk
    SHA256SUMS.txt                   # 上述文件的 SHA-256

版本号唯一真源是仓库根 `version.props`：
    桌面 src/Directory.Build.props 直接 Import；手机 pubspec.yaml + app_info.dart
    由 tools/sync_version.py 生成。发版脚本启动时自动同步一次，再按配置值复核。

签名：release APK 必须由本机 mobile/android/key.properties 指向的正式证书签名
（RSA 4096 / 100 年 / v2+v3）。脚本会调用 apksigner 复核，未通过直接失败。
桌面安装包用 Inno Setup 6 的 ISCC.exe 编译（脚本自动定位注册表安装路径）。
"""

from __future__ import annotations

import argparse
import hashlib
import os
import re
import shutil
import subprocess
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
DIST = ROOT / "dist"
DESKTOP = ROOT / "desktop"
MOBILE = ROOT / "mobile"
INSTALLER = DESKTOP / "installer"

# 同目录的版本同步工具：version.props 是唯一真源，发版前先把手机端派生文件刷一致。
sys.path.insert(0, str(Path(__file__).resolve().parent))
import sync_version  # noqa: E402


def info(message: str) -> None:
    print(f"[release] {message}", flush=True)


def fail(message: str) -> None:
    raise SystemExit(f"[release][ERROR] {message}")


def run(cmd: list[str], cwd: Path | None = None) -> None:
    """执行命令并实时透传输出；非 0 退出码直接终止发版。"""
    printable = " ".join(str(part) for part in cmd)
    info(f"$ {printable}")
    completed = subprocess.run(cmd, cwd=cwd)
    if completed.returncode != 0:
        fail(f"命令失败（exit {completed.returncode}）：{printable}")


def capture(cmd: list[str], env: dict[str, str] | None = None) -> str:
    """执行命令并抓取合并后的输出（用于 aapt / apksigner 解析）。"""
    completed = subprocess.run(
        cmd,
        text=True,
        encoding="utf-8",
        errors="replace",
        stdout=subprocess.PIPE,
        stderr=subprocess.STDOUT,
        env=env,
    )
    if completed.returncode != 0:
        fail(f"命令失败（exit {completed.returncode}）：{' '.join(str(c) for c in cmd)}\n{completed.stdout}")
    return completed.stdout


def find_java_home() -> str | None:
    """apksigner.bat 需要 java。优先 JAVA_HOME，其次 Android Studio 自带 JBR。

    Flutter 构建 APK 用的是 Android Studio 的 JBR，但 apksigner 是独立脚本，
    只认 JAVA_HOME / PATH；本机这两个都没配，所以从注册表拿 Android Studio
    安装路径再拼 jbr，避免每次发版都要手动设环境变量。
    """
    candidates: list[Path] = []

    configured = os.environ.get("JAVA_HOME", "").strip()
    if configured:
        candidates.append(Path(configured))

    if sys.platform == "win32":
        try:
            import winreg

            for root, subkey in (
                (winreg.HKEY_LOCAL_MACHINE, r"SOFTWARE\Android Studio"),
                (winreg.HKEY_CURRENT_USER, r"SOFTWARE\Android Studio"),
            ):
                try:
                    with winreg.OpenKey(root, subkey) as handle:
                        studio_path, _ = winreg.QueryValueEx(handle, "Path")
                    candidates.append(Path(studio_path) / "jbr")
                except OSError:
                    continue
        except ImportError:
            pass

    for drive in ("C:", "D:", "E:"):
        candidates.append(Path(f"{drive}/Program Files/Android/Android Studio/jbr"))

    for candidate in candidates:
        if (candidate / "bin" / "java.exe").exists():
            return str(candidate)

    java = shutil.which("java")
    if java:
        return str(Path(java).resolve().parent.parent)
    return None


def read_properties(path: Path) -> dict[str, str]:
    """读取 Java .properties（只处理单行 key=value，足够 local.properties 使用）。"""
    result: dict[str, str] = {}
    if not path.exists():
        return result
    for line in path.read_text(encoding="utf-8").splitlines():
        line = line.strip()
        if not line or line.startswith("#") or "=" not in line:
            continue
        key, value = line.split("=", 1)
        # properties 里反斜杠与冒号会被转义：E:\\DevTools 还原成 E:\DevTools
        result[key.strip()] = value.strip().replace("\\\\", "\\").replace("\\:", ":")
    return result


def desktop_version() -> str:
    """桌面版本：唯一真源 version.props；Directory.Build.props 必须只做引用。"""
    desktop, _, _ = sync_version.read_versions()
    props = (DESKTOP / "src" / "Directory.Build.props").read_text(encoding="utf-8")
    if "<Version>$(DesktopVersion)</Version>" not in props:
        fail("desktop/src/Directory.Build.props 没有引用 version.props 的 $(DesktopVersion)")
    return desktop


def mobile_version() -> tuple[str, int]:
    """手机版本：唯一真源 version.props；pubspec/app_info 必须与配置值一致。"""
    _, mobile, build = sync_version.read_versions()
    pubspec = (MOBILE / "pubspec.yaml").read_text(encoding="utf-8")
    matched = re.search(r"^version:\s*(\d+\.\d+\.\d+)\+(\d+)\s*$", pubspec, re.MULTILINE)
    if not matched:
        fail("mobile/pubspec.yaml 里找不到 version: X.Y.Z+N")

    app_info = (MOBILE / "lib" / "app_info.dart").read_text(encoding="utf-8")
    ui_version = re.search(r"static const String version = '([^']+)'", app_info)
    if not ui_version:
        fail("mobile/lib/app_info.dart 里找不到 version 常量")
    if (matched.group(1) != mobile or int(matched.group(2)) != build
            or ui_version.group(1) != mobile):
        fail(
            "手机端版本与 version.props 不一致："
            f"version.props={mobile}+{build}，pubspec={matched.group(1)}+{matched.group(2)}，"
            f"app_info={ui_version.group(1)}。请运行 python tools/sync_version.py"
        )
    return mobile, build


def find_flutter() -> str:
    """优先 PATH，其次 mobile/android/local.properties 的 flutter.sdk。"""
    found = shutil.which("flutter")
    if found:
        return found

    props = read_properties(MOBILE / "android" / "local.properties")
    sdk = props.get("flutter.sdk")
    if sdk:
        candidate = Path(sdk) / "bin" / ("flutter.bat" if sys.platform == "win32" else "flutter")
        if candidate.exists():
            return str(candidate)
    fail("找不到 flutter：请把 Flutter 加入 PATH，或在 mobile/android/local.properties 写 flutter.sdk")


def android_sdk_dir() -> Path:
    props = read_properties(MOBILE / "android" / "local.properties")
    raw = props.get("sdk.dir")
    if not raw:
        fail("mobile/android/local.properties 缺少 sdk.dir，无法定位 aapt/apksigner")
    return Path(raw)


def find_android_tool(filename: str) -> str:
    """在 build-tools 下取版本最高且包含该工具的一份（例如 aapt.exe）。"""
    build_tools = android_sdk_dir() / "build-tools"
    if not build_tools.is_dir():
        fail(f"Android build-tools 目录不存在：{build_tools}")

    def version_key(path: Path) -> tuple[int, ...]:
        return tuple(int(part) for part in re.findall(r"\d+", path.name))

    for folder in sorted(build_tools.iterdir(), key=version_key, reverse=True):
        candidate = folder / filename
        if candidate.exists():
            return str(candidate)
    fail(f"Android build-tools 下找不到 {filename}")


def sha256_file(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def human_size(path: Path) -> str:
    return f"{path.stat().st_size / (1024 * 1024):.1f} MB"


def replace_target(path: Path) -> Path:
    if path.exists():
        path.unlink()
    return path


def verify_apk(apk: Path, expected_version: str, expected_code: int | None) -> str:
    """用 aapt 复核版本号、用 apksigner 复核 v2/v3 签名，返回证书 SHA-256。"""
    aapt = find_android_tool("aapt.exe")
    badging = capture([aapt, "dump", "badging", str(apk)])
    package = re.search(
        r"package: name='([^']+)' versionCode='([^']+)' versionName='([^']+)'",
        badging,
    )
    if not package:
        fail(f"aapt 无法解析 APK 版本信息：{apk}")
    name, version_code, version_name = package.group(1), package.group(2), package.group(3)
    if version_name != expected_version:
        fail(f"{apk.name} 的 versionName={version_name}，期望 {expected_version}")
    if expected_code is not None and int(version_code) != expected_code:
        fail(f"{apk.name} 的 versionCode={version_code}，期望 {expected_code}")

    apksigner = find_android_tool("apksigner.bat")
    java_home = find_java_home()
    if not java_home:
        fail("找不到 Java：apksigner 需要 JDK，请设置 JAVA_HOME（Android Studio 自带 JBR 也可）")
    env = os.environ.copy()
    env["JAVA_HOME"] = java_home
    verified = capture(
        ["cmd", "/c", apksigner, "verify", "--verbose", "--print-certs", str(apk)],
        env=env,
    )
    if "Verified using v2 scheme (APK Signature Scheme v2): true" not in verified:
        fail(f"{apk.name} 未通过 APK Signature Scheme v2 校验")
    if "Verified using v3 scheme (APK Signature Scheme v3): true" not in verified:
        fail(f"{apk.name} 未通过 APK Signature Scheme v3 校验")
    digest = re.search(r"certificate SHA-256 digest:\s*([0-9a-fA-F]+)", verified)
    if not digest:
        fail(f"{apk.name} 读不到签名证书 SHA-256 指纹")
    info(f"  {name}  versionName={version_name} versionCode={version_code}  证书={digest.group(1).lower()}")
    return digest.group(1).lower()


def zip_folder(folder: Path, target: Path, arc_root: str) -> None:
    """把目录打成 zip；zip 内顶层目录固定为 arc_root（避免中文条目名兼容问题）。"""
    with zipfile.ZipFile(target, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as archive:
        for path in sorted(folder.rglob("*")):
            if path.is_file():
                archive.write(path, Path(arc_root) / path.relative_to(folder))


def find_iscc() -> Path:
    """定位 Inno Setup 6 的 ISCC.exe：环境变量 > 注册表安装位置 > 常见路径 > PATH。"""
    candidates: list[Path] = []
    configured = os.environ.get("ISCC", "").strip()
    if configured:
        candidates.append(Path(configured))

    if sys.platform == "win32":
        try:
            import winreg

            subkeys = (
                r"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1",
                r"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1",
            )
            for root in (winreg.HKEY_LOCAL_MACHINE, winreg.HKEY_CURRENT_USER):
                for subkey in subkeys:
                    try:
                        with winreg.OpenKey(root, subkey) as handle:
                            location, _ = winreg.QueryValueEx(handle, "InstallLocation")
                    except OSError:
                        continue
                    candidates.append(Path(location) / "ISCC.exe")
        except ImportError:
            pass

    for drive in ("C:", "D:", "E:"):
        candidates.append(Path(f"{drive}/Program Files (x86)/Inno Setup 6/ISCC.exe"))
        candidates.append(Path(f"{drive}/Program Files/Inno Setup 6/ISCC.exe"))

    found = shutil.which("ISCC")
    if found:
        candidates.append(Path(found))

    for candidate in candidates:
        if candidate.exists():
            return candidate
    fail(
        "找不到 Inno Setup 6 的 ISCC.exe：请安装 https://jrsoftware.org/isinfo.php，"
        "或设置环境变量 ISCC 指向 ISCC.exe"
    )
    raise AssertionError("unreachable")


def build_installer(version: str, source: Path) -> Path:
    """用 Inno Setup 编译向导式安装包：可选目录、桌面快捷方式、品牌向导图。"""
    iscc = find_iscc()
    info(f"[desktop] 编译安装包（Inno Setup: {iscc}）")
    target = DIST / f"司南_{version}_安装包.exe"
    if target.exists():
        target.unlink()
    run(
        [
            str(iscc),
            f"/DSinanVersion={version}",
            f"/DSinanSource={source}",
            f"/DSinanOutput={DIST}",
            str(INSTALLER / "sinan.iss"),
        ]
    )
    if not target.exists():
        fail(f"Inno Setup 未产出安装包：{target}")
    info(f"  {target.name}  {human_size(target)}")
    return target


def build_desktop(version: str) -> list[Path]:
    info(f"[desktop] 打包 v{version}（self-contained win-x64，目标机免装 .NET）")
    folder = DESKTOP / "dist" / "Sinan"
    if folder.exists():
        shutil.rmtree(folder)
    run(
        [
            "dotnet",
            "publish",
            str(DESKTOP / "src" / "Sinan.App" / "Sinan.App.csproj"),
            "-c",
            "Release",
            "-r",
            "win-x64",
            "--self-contained",
            "true",
            "-p:PublishSingleFile=false",
            "-o",
            str(folder),
        ]
    )
    exe = folder / "Sinan.exe"
    if not exe.exists():
        fail(f"dotnet publish 未产出 Sinan.exe：{exe}")

    installer = build_installer(version, folder)

    # 绿色版同时保留：免安装、解压即用，现场排障或临时机器更省事。
    target = replace_target(DIST / f"司南_{version}_win-x64.zip")
    info(f"[desktop] 压缩绿色版 {target.name}（约 80MB，需要一会儿）")
    zip_folder(folder, target, "Sinan")
    info(f"  {target.name}  {human_size(target)}")
    return [installer, target]


def build_mobile(version: str, build_number: int) -> list[Path]:
    flutter = find_flutter()
    info(f"[mobile] flutter build apk --release（v{version}+{build_number}，universal）")
    run(["cmd", "/c", flutter, "build", "apk", "--release"], cwd=MOBILE)

    outputs = MOBILE / "build" / "app" / "outputs" / "flutter-apk"
    universal_src = outputs / "app-release.apk"
    if not universal_src.exists():
        fail(f"flutter 未产出 universal APK：{universal_src}")

    targets: list[Path] = []
    universal = replace_target(DIST / f"司南_{version}.apk")
    # 注意：aapt/apksigner 在 Windows 下无法读取中文路径（会按 ANSI 转成乱码），
    # 所以先校验 flutter 输出的 ASCII 路径原包，再复制成中文名，用 SHA-256 确认同一份。
    verify_apk(universal_src, version, build_number)
    shutil.copy2(universal_src, universal)
    if sha256_file(universal_src) != sha256_file(universal):
        fail(f"复制后 APK 内容不一致：{universal}")
    targets.append(universal)

    info("[mobile] flutter build apk --release --split-per-abi（arm64 / armv7）")
    run(["cmd", "/c", flutter, "build", "apk", "--release", "--split-per-abi"], cwd=MOBILE)
    split_names = {
        "arm64-v8a": "app-arm64-v8a-release.apk",
        "armeabi-v7a": "app-armeabi-v7a-release.apk",
    }
    for abi, filename in split_names.items():
        source = outputs / filename
        if not source.exists():
            fail(f"flutter 未产出 {abi} 拆分包：{source}")
        target = replace_target(DIST / f"司南_{version}_{abi}.apk")
        # split 包的 versionCode 会加 ABI 偏移（2000+/1000+），只校验 versionName。
        verify_apk(source, version, None)
        shutil.copy2(source, target)
        if sha256_file(source) != sha256_file(target):
            fail(f"复制后 APK 内容不一致：{target}")
        targets.append(target)

    for target in targets:
        info(f"  {target.name}  {human_size(target)}")
    return targets


def write_checksums(artifacts: list[Path], versions: list[str]) -> Path:
    # dist 下可能已有另一端（或早先单独构建）的当前版本产物，例如只跑
    # --mobile-only 时桌面包还在目录里；按目录实际内容生成，避免漏项。
    # 只收当前版本前缀，历史版本包留在 dist 时不会混进本次校验清单。
    prefixes = tuple(f"司南_{version}" for version in versions)
    files = sorted(
        {path for path in DIST.glob("司南_*") if path.is_file() and path.name.startswith(prefixes)}
        | set(artifacts),
        key=lambda path: path.name,
    )
    target = replace_target(DIST / "SHA256SUMS.txt")
    lines = [f"{sha256_file(path)}  {path.name}" for path in files]
    target.write_text("\n".join(lines) + "\n", encoding="utf-8", newline="\n")
    info(f"[checksums] {target.name}：{len(files)} 个文件")
    return target


def main() -> int:
    parser = argparse.ArgumentParser(description="司南双端一键发版打包")
    parser.add_argument("--desktop-only", action="store_true", help="只打 Windows 安装包 + 绿色 zip")
    parser.add_argument("--mobile-only", action="store_true", help="只打 Android 包")
    parser.add_argument("--skip-tests", action="store_true", help="跳过双端测试，仅打包")
    args = parser.parse_args()

    if args.desktop_only and args.mobile_only:
        fail("--desktop-only 与 --mobile-only 不能同时使用")

    do_desktop = not args.mobile_only
    do_mobile = not args.desktop_only

    # 发版前先把手机端派生文件刷成 version.props 的值：避免手改版本后
    # pubspec/app_info 忘同步，打出一个版本号对不上的 APK。
    sync_version.sync()

    d_version = desktop_version()
    m_version, m_build = mobile_version()
    info(f"桌面版本 v{d_version} / 手机版本 v{m_version}+{m_build}")

    if d_version != m_version:
        info(
            f"[warn] 双端版本不同（桌面 {d_version} / 手机 {m_version}），"
            "发版 tag 请以用户指定的版本为准"
        )

    DIST.mkdir(parents=True, exist_ok=True)

    if not args.skip_tests:
        if do_desktop:
            info("[test] dotnet test（桌面全量）")
            # 测试项目不在 Sinan.sln 里（sln 只含产品工程），必须直接指向 csproj，
            # 否则 dotnet test 只构建解决方案、不跑任何用例。
            run(
                [
                    "dotnet",
                    "test",
                    str(DESKTOP / "tests" / "Sinan.Tests" / "Sinan.Tests.csproj"),
                    "-c",
                    "Release",
                    "--nologo",
                ]
            )
        if do_mobile:
            info("[test] flutter test（手机全量）")
            run(["cmd", "/c", find_flutter(), "test"], cwd=MOBILE)

    artifacts: list[Path] = []
    if do_desktop:
        artifacts.extend(build_desktop(d_version))
    if do_mobile:
        artifacts.extend(build_mobile(m_version, m_build))

    checksums = write_checksums(artifacts, [d_version, m_version])

    info("完成，产物在 dist/：")
    for path in artifacts:
        info(f"  {path.name}  {human_size(path)}")
    info(f"  {checksums.name}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
