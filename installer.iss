#define Title "deepseek伴学"
#define Binary "deepseek伴学.exe"
[Setup]
#ifdef Smoke
AppId=DeepseekStudy.QA.{#Smoke}
AppName=deepseek伴学 QA {#Smoke}
#else
AppId=CelesteEverstar.DeepseekStudy
AppName={#Title}
AppMutex=Local\SproutStudy_98aa6b14
#endif
AppVersion={#Version}
AppPublisher=天缘不死星
AppPublisherURL=https://github.com/celesteeverstar/deepseek-study
AppSupportURL=mailto:3123074100@qq.com
VersionInfoVersion={#Version}.2
DefaultDirName={localappdata}\Programs\DeepseekStudy
PrivilegesRequired=lowest
MinVersion=10.0
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
WizardStyle=modern
SetupIconFile=Whale.ico
DisableWelcomePage=yes
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
DisableFinishedPage=no
UsePreviousAppDir=yes
UsePreviousSetupType=yes
UsePreviousTasks=yes
CloseApplications=no
RestartApplications=no
UninstallFilesDir={app}
UninstallDisplayIcon={app}\{#Binary}
OutputBaseFilename={#Tag}-setup-x64
Compression=lzma2/fast
SolidCompression=yes
ArchiveExtraction=full
[Languages]
Name: "zh"; MessagesFile: "ChineseSimplified.isl"
[Messages]
ButtonNext=安装(&I)
FinishedHeadingLabel=deepseek伴学已安装完成
FinishedLabel=现在可以开始学习了。你也可以稍后从开始菜单启动软件。
FinishedLabelNoIcons=现在可以开始学习了。
ClickFinish=保留下方选项，点击「完成」即可打开 deepseek伴学。
WizardSelectComponents=安装或更新 deepseek伴学
SelectComponentsDesc=选择需要的功能，点击「安装」即可。
SelectComponentsLabel2=更新会沿用原安装目录，保留学习数据。英语语音按需联网下载，缺少运行库时会提示安装。下载失败可重试或跳过，不影响主程序。
ConfirmUninstall=警告：将移除 %1 的程序、已安装组件和快捷方式。%n%n学习记录、用户档案、备份和个人设置会留在电脑上。%n%n确定要卸载吗？
UninstalledAll=已卸载 %1。学习记录和个人设置已保留。
[Types]
Name: "recommended"; Description: "推荐安装"
Name: "complete"; Description: "完整安装（含联网下载）"
Name: "custom"; Description: "自定义安装"; Flags: iscustom
[Components]
Name: "core"; Description: "主程序 · 课堂、聊天、考试与复习"; Types: recommended complete custom; Flags: fixed
Name: "desktop"; Description: "创建桌面快捷方式"; Types: recommended complete
Name: "pdf"; Description: "PDF 教材文字提取"; Types: recommended complete
Name: "speech"; Description: "本地英语朗读与跟读评测（另下载约 435 MB）"; Types: complete
[Files]
Source: "{#Payload}\{#Binary}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Payload}\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Payload}\ARTWORK.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Payload}\GUIDE.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Payload}\textbook.py"; DestDir: "{app}"; Components: pdf; Flags: ignoreversion
Source: "{#Payload}\voice.py"; DestDir: "{app}"; Components: speech; Flags: ignoreversion; Check: SpeechReady
Source: "{#Runtime}\*"; DestDir: "{app}\Speech\Runtime"; Components: pdf or speech; Flags: ignoreversion; Check: RuntimeNeeded
Source: "{#Runtime}\packages\*"; DestDir: "{app}\Speech\Runtime\packages"; Components: pdf; Flags: ignoreversion recursesubdirs
#include "speech-files.iss"
[Icons]
#ifndef Smoke
Name: "{userdesktop}\{#Title}"; Filename: "{app}\{#Binary}"; Components: desktop
Name: "{userprograms}\{#Title}"; Filename: "{app}\{#Binary}"
#else
Name: "{app}\QA-desktop"; Filename: "{app}\{#Binary}"; Components: desktop
#endif
Name: "{app}\卸载 deepseek伴学"; Filename: "{uninstallexe}"
[Run]
Filename: "{app}\{#Binary}"; WorkingDir: "{app}"; Description: "立即打开 deepseek伴学"; Flags: postinstall nowait skipifsilent
[Code]
var
  DownloadPage: TDownloadWizardPage;
  SpeechSkipped: Boolean;
  SkipReason: String;

procedure InitializeWizard;
begin
  DownloadPage := CreateDownloadPage('准备英语语音组件', '正在下载并校验文件，取消下载可跳过语音。', nil);
  DownloadPage.ShowBaseNameInsteadOfUrl := True;
end;

function SpeechReady: Boolean;
begin
  Result := not SpeechSkipped;
end;

function RuntimeNeeded: Boolean;
begin
  Result := WizardIsComponentSelected('pdf') or SpeechReady;
end;

function Staged(const Name: String): Boolean;
begin
  Result := SpeechReady and FileExists(ExpandConstant('{tmp}\') + Name);
end;

function InitializeSetup(): Boolean;
begin
  Result := IsDotNetInstalled(net48, 0);
  if not Result then
    MsgBox('请先安装 Microsoft .NET Framework 4.8 或更高版本，然后重新运行安装器。', mbError, MB_OK);
end;

function NeedsAsset(const Path, Expected: String): Boolean;
var Target: String;
begin
  Target := ExpandConstant('{app}\Speech\' + Path);
  Result := True;
  if FileExists(Target) then
    Result := CompareText(GetSHA256OfFile(Target), Expected) <> 0;
end;


function FetchAsset(const Url, Name, Expected, Relative: String): Boolean;
var Attempts: Integer; Detail: String;
begin
  Result := False;
  if Relative <> '' then begin
    try
      if not NeedsAsset(Relative, Expected) then begin Result := True; Exit; end;
    except
      Log('Unable to inspect previous copy of ' + Relative);
    end;
  end;
  Attempts := 0;
  repeat
    Attempts := Attempts + 1;
    DownloadPage.Clear;
    DownloadPage.Add(Url, Name, Expected);
    DownloadPage.Show;
    try
      try
        DownloadPage.Download;
        Result := True;
      except
        Detail := GetExceptionMessage;
        Log('Optional download failed: ' + Name + ' ' + Detail);
      end;
    finally
      DownloadPage.Hide;
    end;
    if Result then Exit;
    if DownloadPage.AbortedByUser then begin SkipReason := '已取消语音下载。'; Exit; end;
    if Attempts >= 2 then begin
      SkipReason := '语音下载或校验失败。';
      if WizardSilent then Exit;
      if MsgBox('未能下载或校验 ' + Name + #13#10 + Detail + #13#10 +
         '点击「重试」重新下载，或点「取消」跳过语音并继续安装主程序。', mbError, MB_RETRYCANCEL) <> IDRETRY then Exit;
      Attempts := 0;
    end;
  until False;
end;

function HasVC: Boolean;
begin
  Result := FileExists(ExpandConstant('{sys}\msvcp140.dll')) and
            FileExists(ExpandConstant('{sys}\msvcp140_1.dll')) and
            FileExists(ExpandConstant('{sys}\vcruntime140.dll')) and
            FileExists(ExpandConstant('{sys}\vcruntime140_1.dll'));
end;

function PrepareVC: Boolean;
var Code: Integer;
begin
  Result := HasVC;
  if Result then Exit;
  SkipReason := '缺少 Visual C++ x64 运行库。';
  if WizardSilent then Exit;
  if MsgBox('本地英语语音需要 Visual C++ x64 运行库。是否从微软下载约 18 MB 并打开安装程序？' +
    (#13#10) + '可能需要管理员确认。选「否」将跳过语音，继续安装主程序。', mbConfirmation, MB_YESNO) <> IDYES then Exit;
  if not FetchAsset('https://download.visualstudio.microsoft.com/download/pr/c5d455ba-0384-409f-a5c4-c8faba4b0205/7ACA0477C32519E54D888102ECF02495C8C05F83D61858A73BF75958DDC29835/VC_redist.x64.exe',
    'VC_redist.x64.exe','7ACA0477C32519E54D888102ECF02495C8C05F83D61858A73BF75958DDC29835','') then Exit;
  if not Exec(ExpandConstant('{tmp}\VC_redist.x64.exe'), '/install /norestart', '', SW_SHOW, ewWaitUntilTerminated, Code) then Exit;
  Result := HasVC;
  if Code = 3010 then begin
    Result := False;
    SkipReason := '请重启 Windows 后重新勾选语音。';
  end;
end;

function PrepareSpeech: Boolean;
begin
  Result := False;
  if not PrepareVC then Exit;
#define QueueSpeech
#include "speech-files.iss"
  Result := True;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  SpeechSkipped := False;
  if not WizardIsComponentSelected('speech') then Exit;
  SkipReason := '语音组件暂时不可用。';
  try
    SpeechSkipped := not PrepareSpeech;
  except
    SpeechSkipped := True;
    Log('Skipping optional components: ' + GetExceptionMessage);
  end;
  if SpeechSkipped then Log('Speech skipped: ' + SkipReason);
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if (CurPageID = wpFinished) and SpeechSkipped then
    WizardForm.FinishedLabel.Caption := SkipReason + '主程序已安装。可稍后重跑安装器补装语音。' +
    (#13#10) + '点击「完成」打开 deepseek伴学。';
end;

