#define Title "deepseek伴学"
#define Binary "deepseek伴学.exe"
[Setup]
#ifdef StudySign
SignTool=study
SignedUninstaller=yes
#endif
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
VersionInfoVersion={#Version}.5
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
ShowLanguageDialog=yes
[Languages]
Name: "zh"; MessagesFile: "ChineseSimplified.isl"
Name: "tw"; MessagesFile: "ChineseTraditional.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "ja"; MessagesFile: "compiler:Languages\Japanese.isl"
[Messages]
zh.ButtonNext=安装(&I)
tw.ButtonNext=安裝(&I)
en.ButtonNext=&Install
ja.ButtonNext=インストール(&I)
zh.FinishedHeadingLabel=deepseek伴学已安装完成
tw.FinishedHeadingLabel=deepseek伴学已安裝完成
en.FinishedHeadingLabel=deepseek伴学 is installed
ja.FinishedHeadingLabel=deepseek伴学 のインストールが完了しました
zh.FinishedLabel=现在可以开始学习了。你也可以稍后从开始菜单启动软件。
tw.FinishedLabel=現在可以開始學習了。你也可以稍後從開始菜單啟動軟體。
en.FinishedLabel=Start studying now or launch from the Start menu later.
ja.FinishedLabel=今すぐ学習を開始できます。後でスタートメニューからも開けます。
zh.FinishedLabelNoIcons=现在可以开始学习了。
tw.FinishedLabelNoIcons=現在可以開始學習了。
en.FinishedLabelNoIcons=You can start studying now.
ja.FinishedLabelNoIcons=学習を開始できます。
zh.ClickFinish=保留下方选项，点击「完成」即可打开 deepseek伴学。
tw.ClickFinish=保留下方選項，點選「完成」即可打開 deepseek伴学。
en.ClickFinish=Leave the box checked and click Finish to open deepseek伴学.
ja.ClickFinish=下の項目を選んだまま「完了」を押すと deepseek伴学 が開きます。
zh.WizardSelectComponents=安装或更新 deepseek伴学
tw.WizardSelectComponents=安裝或更新 deepseek伴学
en.WizardSelectComponents=Install or update deepseek伴学
ja.WizardSelectComponents=deepseek伴学 のインストールと更新
zh.SelectComponentsDesc=选择需要的功能，点击「安装」即可。
tw.SelectComponentsDesc=選擇需要的功能，點選「安裝」即可。
en.SelectComponentsDesc=Select components and click Install.
ja.SelectComponentsDesc=必要な機能を選び「インストール」を押してください。
zh.SelectComponentsLabel2=更新会沿用原安装目录，保留学习数据。英语语音按需联网下载，缺少运行库时会提示安装。下载失败可重试或跳过，不影响主程序。
tw.SelectComponentsLabel2=更新會沿用原安裝目錄，保留學習資料。英語語音按需聯網下載，缺少運行庫時會提示安裝。下載失敗可重試或跳過，不影響主程式。
en.SelectComponentsLabel2=Updates keep your folder and study data. Speech is an optional download. You can retry or skip it. Setup will prompt for missing runtimes.
ja.SelectComponentsLabel2=更新時は保存先と学習データを保持します。音声は追加ダウンロードで、再試行や省略ができます。必要に応じてランタイムの案内が出ます。
zh.ConfirmUninstall=警告：将移除 %1 的程序、已安装组件和快捷方式。%n%n学习记录、用户档案、备份和个人设置会留在电脑上。%n%n确定要卸载吗？
tw.ConfirmUninstall=警告：將移除 %1 的程式、已安裝組件和快捷方式。%n%n學習記錄、使用者個人檔案、備份和個人設定會留在電腦上。%n%n確定要卸載嗎？
en.ConfirmUninstall=Remove %1, installed components and shortcuts?%n%nStudy history, profiles, backups and preferences will stay on this PC.%n%nContinue uninstalling?
ja.ConfirmUninstall=%1、本体の追加機能、ショートカットを削除します。%n%n学習履歴、利用者情報、バックアップ、個人設定は残ります。%n%n削除を続けますか？
zh.UninstalledAll=已卸载 %1。学习记录和个人设置已保留。
tw.UninstalledAll=已卸載 %1。學習記錄和個人設定已保留。
en.UninstalledAll=%1 was removed. Study data and settings were kept.
ja.UninstalledAll=%1 を削除しました。学習データと設定は保持されました。
[CustomMessages]
zh.StudyRecommended=推荐安装
tw.StudyRecommended=推薦安裝
en.StudyRecommended=Recommended
ja.StudyRecommended=推奨
zh.StudyComplete=完整安装（含联网下载）
tw.StudyComplete=完整安裝（含聯網下載）
en.StudyComplete=Full (requires downloads)
ja.StudyComplete=すべて（ダウンロードあり）
zh.StudyCustom=自定义安装
tw.StudyCustom=自定義安裝
en.StudyCustom=Custom
ja.StudyCustom=カスタム
zh.StudyCore=主程序 · 课堂、聊天、考试与复习
tw.StudyCore=主程式 · 課堂、聊天、考試與複習
en.StudyCore=App · Lessons, chat, tests and review
ja.StudyCore=本体 · 授業、雑談、試験、復習
zh.StudyDesktop=创建桌面快捷方式
tw.StudyDesktop=建立桌面快捷方式
en.StudyDesktop=Create desktop shortcut
ja.StudyDesktop=デスクトップにショートカットを作成
zh.StudyPDF=PDF 教材文字提取
tw.StudyPDF=PDF 教材文字提取
en.StudyPDF=PDF text extraction
ja.StudyPDF=PDF 教材の文字抽出
zh.StudySpeech=本地英语朗读与跟读评测（另下载约 435 MB）
tw.StudySpeech=本機英語朗讀與跟讀評測（另下載約 435 MB）
en.StudySpeech=Local English speech and scoring (approx. 435 MB download)
ja.StudySpeech=英語音声と発音評価（約435 MB追加）
zh.StudyUninstall=卸载 deepseek伴学
tw.StudyUninstall=卸載 deepseek伴学
en.StudyUninstall=Uninstall deepseek伴学
ja.StudyUninstall=deepseek伴学 をアンインストール
zh.StudyLaunch=立即打开 deepseek伴学
tw.StudyLaunch=立即打開 deepseek伴学
en.StudyLaunch=Open deepseek伴学 now
ja.StudyLaunch=deepseek伴学 を今すぐ開く
zh.StudyPrepare=准备英语语音组件
tw.StudyPrepare=準備英語語音組件
en.StudyPrepare=Preparing English speech
ja.StudyPrepare=英語音声を準備中
zh.StudyDownload=正在下载并校验文件，取消下载可跳过语音。
tw.StudyDownload=正在下載並校驗檔案，取消下載可跳過語音。
en.StudyDownload=Downloading and verifying files. Cancel to skip speech.
ja.StudyDownload=ファイルを取得して検証しています。キャンセルすると音声を省略します。
zh.StudyFramework=请先安装 Microsoft .NET Framework 4.8 或更高版本，然后重新运行安装器。
tw.StudyFramework=請先安裝 Microsoft .NET Framework 4.8 或更高版本，然後重新運行安裝器。
en.StudyFramework=Install Microsoft .NET Framework 4.8 or later and run setup again.
ja.StudyFramework=Microsoft .NET Framework 4.8 以降をインストールし、再実行してください。
zh.StudyCancelled=已取消语音下载。
tw.StudyCancelled=已取消語音下載。
en.StudyCancelled=Speech download cancelled.
ja.StudyCancelled=音声の取得を中止しました。
zh.StudyFailed=语音下载或校验失败。
tw.StudyFailed=語音下載或校驗失敗。
en.StudyFailed=Speech download or verification failed.
ja.StudyFailed=音声の取得または検証に失敗しました。
zh.StudyVerify=未能下载或校验
tw.StudyVerify=未能下載或校驗
en.StudyVerify=Download or verification failed for
ja.StudyVerify=取得または検証に失敗しました
zh.StudyRetry=点击「重试」重新下载，或点「取消」跳过语音并继续安装主程序。
tw.StudyRetry=點選「重試」重新下載，或點「取消」跳過語音並繼續安裝主程式。
en.StudyRetry=Retry the download or choose Cancel to skip speech and continue installation.
ja.StudyRetry=再試行で再ダウンロード、キャンセルで音声を省略しインストールを続行します。
zh.StudyMissingVC=缺少 Visual C++ x64 运行库。
tw.StudyMissingVC=缺少 Visual C++ x64 運行庫。
en.StudyMissingVC=Visual C++ x64 runtime missing.
ja.StudyMissingVC=Visual C++ x64 ランタイムがありません。
zh.StudyGetVC=本地英语语音需要 Visual C++ x64 运行库。是否从微软下载约 18 MB 并打开安装程序？
tw.StudyGetVC=本機英語語音需要 Visual C++ x64 運行庫。是否從微軟下載約 18 MB 並打開安裝程式？
en.StudyGetVC=English speech needs Visual C++ x64. Download about 18 MB from Microsoft and start setup?
ja.StudyGetVC=英語音声には Visual C++ x64 が必要です。Microsoft から約18 MBを取得して実行しますか？
zh.StudyAskVC=可能需要管理员确认。选「否」将跳过语音，继续安装主程序。
tw.StudyAskVC=可能需要管理員確認。選「否」將跳過語音，繼續安裝主程式。
en.StudyAskVC=Administrator approval may be required. No skips speech and installs the app.
ja.StudyAskVC=管理者の確認が必要な場合があります。「いいえ」で音声を省略して本体をインストールします。
zh.StudyRestartVC=请重启 Windows 后重新勾选语音。
tw.StudyRestartVC=請重啟 Windows 後重新勾選語音。
en.StudyRestartVC=Restart Windows and select speech in setup again.
ja.StudyRestartVC=Windows を再起動し音声を選び直してください。
zh.StudyUnavailable=语音组件暂时不可用。
tw.StudyUnavailable=語音組件暫時不可用。
en.StudyUnavailable=Speech is unavailable.
ja.StudyUnavailable=音声を利用できません。
zh.StudyLater=主程序已安装。可稍后在「设置 → 组件管理」补装语音。
tw.StudyLater=主程式已安裝。可稍後在「設定 → 元件管理」補裝語音。
en.StudyLater=The app is installed. Add speech later in Settings > Components.
ja.StudyLater=本体をインストールしました。後で「設定 → コンポーネント管理」から音声を追加できます。
zh.StudyFinish=点击「完成」打开 deepseek伴学。
tw.StudyFinish=點選「完成」打開 deepseek伴学。
en.StudyFinish=Click Finish to open deepseek伴学.
ja.StudyFinish=「完了」で deepseek伴学 を開きます。
[Types]
Name: "recommended"; Description: "{cm:StudyRecommended}"
Name: "complete"; Description: "{cm:StudyComplete}"
Name: "custom"; Description: "{cm:StudyCustom}"; Flags: iscustom
[Components]
Name: "core"; Description: "{cm:StudyCore}"; Types: recommended complete custom; Flags: fixed
Name: "desktop"; Description: "{cm:StudyDesktop}"; Types: recommended complete
Name: "pdf"; Description: "{cm:StudyPDF}"; Types: recommended complete
Name: "speech"; Description: "{cm:StudySpeech}"; Types: complete
[Files]
Source: "{#Payload}\{#Binary}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Payload}\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Payload}\ARTWORK.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Payload}\GUIDE.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Payload}\textbook.py"; DestDir: "{app}"; Components: pdf; Flags: ignoreversion
Source: "{#Payload}\voice.py"; DestDir: "{app}"; Components: core; Flags: ignoreversion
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
Name: "{app}\{cm:StudyUninstall}"; Filename: "{uninstallexe}"
[Run]
Filename: "{app}\{#Binary}"; WorkingDir: "{app}"; Description: "{cm:StudyLaunch}"; Flags: postinstall nowait skipifsilent
[Code]
var
  DownloadPage: TDownloadWizardPage;
  SpeechSkipped: Boolean;
  SkipReason: String;

procedure InitializeWizard;
begin
  DownloadPage := CreateDownloadPage(CustomMessage('StudyPrepare'), CustomMessage('StudyDownload'), nil);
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
    MsgBox(CustomMessage('StudyFramework'), mbError, MB_OK);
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
    if DownloadPage.AbortedByUser then begin SkipReason := CustomMessage('StudyCancelled'); Exit; end;
    if Attempts >= 2 then begin
      SkipReason := CustomMessage('StudyFailed');
      if WizardSilent then Exit;
      if MsgBox(CustomMessage('StudyVerify') + ' ' + Name + #13#10 + Detail + #13#10 +
         CustomMessage('StudyRetry'), mbError, MB_RETRYCANCEL) <> IDRETRY then Exit;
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
  SkipReason := CustomMessage('StudyMissingVC');
  if WizardSilent then Exit;
  if MsgBox(CustomMessage('StudyGetVC') +
    (#13#10) + CustomMessage('StudyAskVC'), mbConfirmation, MB_YESNO) <> IDYES then Exit;
  if not FetchAsset('https://download.visualstudio.microsoft.com/download/pr/c5d455ba-0384-409f-a5c4-c8faba4b0205/7ACA0477C32519E54D888102ECF02495C8C05F83D61858A73BF75958DDC29835/VC_redist.x64.exe',
    'VC_redist.x64.exe','7ACA0477C32519E54D888102ECF02495C8C05F83D61858A73BF75958DDC29835','') then Exit;
  if not Exec(ExpandConstant('{tmp}\VC_redist.x64.exe'), '/install /norestart', '', SW_SHOW, ewWaitUntilTerminated, Code) then Exit;
  Result := HasVC;
  if Code = 3010 then begin
    Result := False;
    SkipReason := CustomMessage('StudyRestartVC');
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
  SkipReason := CustomMessage('StudyUnavailable');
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
    WizardForm.FinishedLabel.Caption := SkipReason + ' ' + CustomMessage('StudyLater') +
    (#13#10) + CustomMessage('StudyFinish');
end;

