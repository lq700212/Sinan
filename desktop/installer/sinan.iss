; ============================================================================
; 司南 · Windows 安装包（Inno Setup 6）
;
; 由 tools/build_release.py 调用，版本号与 publish 目录从命令行传入：
;   ISCC.exe /DSinanVersion=0.0.16 /DSinanSource=<publish目录> /DSinanOutput=<dist> sinan.iss
;
; 安装体验：
; - 欢迎页/完成页左侧使用品牌大图（橙金渐变 + 磁勺），内页右上角品牌小图；
; - 可自选安装目录（默认 Program Files\司南）；
; - 默认创建桌面快捷方式（附加任务可取消）与开始菜单项；
; - 安装完成可直接勾选运行司南；卸载保留 {localappdata}\Sinan 下的现场数据。
; ============================================================================

#ifndef SinanVersion
  #define SinanVersion "0.0.16"
#endif
#ifndef SinanSource
  #define SinanSource "..\dist\Sinan"
#endif
#ifndef SinanOutput
  #define SinanOutput "..\..\dist"
#endif

[Setup]
; AppId 固定不变：同版本覆盖安装、升级时识别为同一产品，不产生重复卸载项。
AppId={{7C4E1B3A-5D2F-4A86-9B71-2F8E6C0D4A19}
AppName=司南
AppVersion={#SinanVersion}
AppVerName=司南 {#SinanVersion}
AppPublisher=Sinan
AppPublisherURL=https://github.com/lq700212/Sinan
AppSupportURL=https://github.com/lq700212/Sinan
DefaultDirName={autopf}\司南
DefaultGroupName=司南
DisableProgramGroupPage=yes
DisableDirPage=no
DisableWelcomePage=no
AllowNoIcons=yes
OutputDir={#SinanOutput}
OutputBaseFilename=司南_{#SinanVersion}_安装包
SetupIconFile=assets\sinan.ico
UninstallDisplayIcon={app}\Sinan.exe
UninstallDisplayName=司南 {#SinanVersion}
WizardStyle=modern
WizardImageFile=assets\wizard-large.png
WizardSmallImageFile=assets\wizard-small.png
WizardImageStretch=no
Compression=lzma2/ultra64
SolidCompression=yes
LZMAUseSeparateProcess=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
CloseApplications=yes
RestartApplications=no
VersionInfoVersion={#SinanVersion}.0
VersionInfoProductName=司南 · 安装调试问题闭环系统
VersionInfoCompany=Sinan
VersionInfoDescription=司南安装程序
VersionInfoCopyright=Copyright (C) 2026 Sinan
LanguageDetectionMethod=none
SetupLogging=yes
; 安装包图标与文件版本使用同一份；卸载时只删安装目录，{localappdata}\Sinan 的
; 数据库/附件/日志属于现场数据，不随卸载删除（避免误删真实台账）。

[Languages]
Name: "chinesesimplified"; MessagesFile: "ChineseSimplified.isl"

[Tasks]
Name: "desktopicon"; Description: "创建桌面快捷方式"; GroupDescription: "附加任务："; Flags: checkedonce

[Files]
Source: "{#SinanSource}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\司南"; Filename: "{app}\Sinan.exe"; WorkingDir: "{app}"
Name: "{group}\卸载司南"; Filename: "{uninstallexe}"
Name: "{autodesktop}\司南"; Filename: "{app}\Sinan.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\Sinan.exe"; Description: "立即运行司南"; Flags: nowait postinstall skipifsilent

[Messages]
; 欢迎页与完成页文案贴产品口径；其余页面沿用官方简体中文翻译。
WelcomeLabel1=欢迎安装 [name]
WelcomeLabel2=即将在你的电脑上安装 [name/ver]。%n%n这是一套面向设备安装调试期的现场问题闭环系统：桌面端是主库，手机端离线记录、联网补传。%n%n继续前请关闭正在运行的司南。
SelectDirLabel3=安装程序将把 [name] 安装到以下目录。如需安装到其它位置，点击「浏览」选择。
SelectDirBrowseLabel=点击「下一步」继续；如需更换目录，点击「浏览」。
SelectTasksLabel2=请选择安装 [name] 时额外执行的任务，然后点击「下一步」。
ReadyLabel1=安装程序已准备好，即将开始安装 [name]。
ReadyLabel2a=点击「安装」开始安装，或点击「上一步」检查、修改设置。
FinishedHeadingLabel=[name] 安装完成
FinishedLabelNoIcons=[name] 已安装到你的电脑上。
FinishedLabel=[name] 已安装完成，可从桌面或开始菜单启动。
ClickFinish=点击「完成」退出安装程序。
RunEntryExec=运行 %1
RunEntryShellExec=打开 %1
ConfirmUninstall=确定要卸载 [name] 吗？%n%n只会移除程序文件；{localappdata}\Sinan 下的数据库、附件和日志会保留。
UninstalledAll=[name] 已成功卸载。现场数据仍保留在 {localappdata}\Sinan。
UninstalledMost=[name] 卸载完成。部分文件未能删除，可手动清理安装目录。

[UninstallDelete]
; 只清安装目录里由程序运行产生的缓存；用户数据在 %LOCALAPPDATA%，不在此列。
Type: filesandordirs; Name: "{app}\logs"
