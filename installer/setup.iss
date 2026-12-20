; ============================================================
; Open DUMP Viewer for Oracle database - Inno Setup Script
; ============================================================
; CI から渡される定義:
;   MyAppVersion     - "2.0.0"
;   MyAppFileVersion - "v2.0.0" or "v2.0.0-beta"
;   MyAppArch        - "x64" or "arm64"
;   MySourceDir      - 発行済みアプリのパス
;   BETA             - ベータビルド時に定義 (任意)
; ============================================================

#define MyAppPublisher "YANAI Taketo"
#define MyAppURL       "https://www.odv.dev/"
#define MyAppExeName   "Open DUMP Viewer.exe"

#ifdef BETA
  #define MyAppName      "Open DUMP Viewer for Oracle database (Beta)"
  #define MyAppId        "{{2e7f53d3-f0d6-4000-8d40-253b4ae66c63}"
  #define MyAppDirName   "Open DUMP Viewer Beta"
  #define MyOldAppId     "{a6f03b60-f9ab-4182-a1fc-aa9801428121}_is1"
  ; もう一方の版 (安定版) の Uninstall キー名。共有フォルダーを消してよいかの判定に使う
  #define MyOtherAppUninstKey "{25f04e6a-ad47-47aa-9a66-74f64c772bac}_is1"
#else
  #define MyAppName      "Open DUMP Viewer for Oracle database"
  #define MyAppId        "{{25f04e6a-ad47-47aa-9a66-74f64c772bac}"
  #define MyAppDirName   "Open DUMP Viewer"
  #define MyOldAppId     "{cd3b541d-5df6-4737-9bcc-16a4329a8a54}_is1"
  ; もう一方の版 (ベータ版) の Uninstall キー名
  #define MyOtherAppUninstKey "{2e7f53d3-f0d6-4000-8d40-253b4ae66c63}_is1"
#endif

; ============================================================
; [Setup] - 基本設定
; ============================================================
[Setup]
AppId={#MyAppId}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
DefaultDirName={autopf}\{#MyAppDirName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
OutputDir=..\publish
OutputBaseFilename=OpenDumpViewer_{#MyAppFileVersion}_installer_{#MyAppArch}
SetupIconFile=..\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
WizardImageFile=WizardImage.bmp
WizardSmallImageFile=WizardSmallImage.bmp
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=admin
VersionInfoVersion={#MyAppVersion}.0
VersionInfoCompany={#MyAppPublisher}
VersionInfoProductName={#MyAppName}
; 実行中のアプリを検出して終了を促す
CloseApplications=force
CloseApplicationsFilter=*.exe
RestartApplications=no
; アーキテクチャ設定
#if MyAppArch == "arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
#else
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#endif

; ============================================================
; [Languages] - 10言語対応 (OS言語を自動検出)
; ============================================================
; LicenseFile: 使用許諾契約の同意画面で表示する文書。
;   日本語 = EULA (EULA.md を平文化したもの。日本語版が詳細な正本)
;   その他 = LICENSE (英語。EULA と同一の権利関係を英語で定めたもの)
; どちらも CI が生成する (build-and-release*.yml の "Generate license files for
; installer" ステップ)。原本は リポジトリルートの EULA.md / LICENSE であり、
; ここで文面を二重管理しないためにビルド時生成としている。
[Languages]
Name: "japanese";             MessagesFile: "compiler:Languages\Japanese.isl";             LicenseFile: "EULA-ja.txt"
Name: "english";              MessagesFile: "compiler:Default.isl";                        LicenseFile: "LICENSE-en.txt"
Name: "german";               MessagesFile: "compiler:Languages\German.isl";               LicenseFile: "LICENSE-en.txt"
Name: "spanish";              MessagesFile: "compiler:Languages\Spanish.isl";              LicenseFile: "LICENSE-en.txt"
Name: "french";               MessagesFile: "compiler:Languages\French.isl";               LicenseFile: "LICENSE-en.txt"
Name: "italian";              MessagesFile: "compiler:Languages\Italian.isl";              LicenseFile: "LICENSE-en.txt"
Name: "korean";               MessagesFile: "compiler:Languages\Korean.isl";               LicenseFile: "LICENSE-en.txt"
Name: "brazilianportuguese";  MessagesFile: "compiler:Languages\BrazilianPortuguese.isl";  LicenseFile: "LICENSE-en.txt"
Name: "russian";              MessagesFile: "compiler:Languages\Russian.isl";              LicenseFile: "LICENSE-en.txt"
Name: "chinesesimplified";    MessagesFile: "ChineseSimplified.isl";                       LicenseFile: "LICENSE-en.txt"

; ============================================================
; [CustomMessages] - カスタムメッセージ (各言語)
; ============================================================
[CustomMessages]
; --- 日本語 ---
japanese.LaunchAfterInstall=インストール後に {#MyAppName} を起動する
japanese.VisitReleasePage=フィードバックを送信する（ブラウザが開きます）
; --- English ---
english.LaunchAfterInstall=Launch {#MyAppName} after installation
english.VisitReleasePage=Send feedback (opens browser)
; --- Deutsch ---
german.LaunchAfterInstall={#MyAppName} nach der Installation starten
german.VisitReleasePage=Feedback senden (öffnet Browser)
; --- Español ---
spanish.LaunchAfterInstall=Iniciar {#MyAppName} después de la instalación
spanish.VisitReleasePage=Enviar comentarios (abre el navegador)
; --- Français ---
french.LaunchAfterInstall=Lancer {#MyAppName} après l'installation
french.VisitReleasePage=Envoyer des commentaires (ouvre le navigateur)
; --- Italiano ---
italian.LaunchAfterInstall=Avvia {#MyAppName} dopo l'installazione
italian.VisitReleasePage=Invia feedback (apre il browser)
; --- 한국어 ---
korean.LaunchAfterInstall=설치 후 {#MyAppName} 실행
korean.VisitReleasePage=피드백 보내기 (브라우저가 열립니다)
; --- Português (BR) ---
brazilianportuguese.LaunchAfterInstall=Iniciar {#MyAppName} após a instalação
brazilianportuguese.VisitReleasePage=Enviar feedback (abre o navegador)
; --- Русский ---
russian.LaunchAfterInstall=Запустить {#MyAppName} после установки
russian.VisitReleasePage=Отправить отзыв (откроется браузер)
; --- 中文 (简体) ---
chinesesimplified.LaunchAfterInstall=安装后启动 {#MyAppName}
chinesesimplified.VisitReleasePage=发送反馈（将打开浏览器）

; ============================================================
; [Tasks] - インストールオプション
; ============================================================
[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "fileassoc";   Description: "{cm:AssocFileExtension,{#MyAppName},.dmp}"

; ============================================================
; [Files] - インストールするファイル
; ============================================================
[Files]
Source: "{#MySourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

; ============================================================
; [Icons] - ショートカット
; ============================================================
[Icons]
Name: "{group}\{#MyAppName}";      Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

; ============================================================
; [Registry] - ファイル関連付け (.dmp)
; ============================================================
[Registry]
Root: HKA; Subkey: "Software\Classes\.dmp";                                 ValueType: string; ValueName: ""; ValueData: "OpenDumpViewer.dmp"; Flags: uninsdeletevalue; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\OpenDumpViewer.dmp";                  ValueType: string; ValueName: ""; ValueData: "Oracle DUMP File"; Flags: uninsdeletekey; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\OpenDumpViewer.dmp\DefaultIcon";      ValueType: string; ValueName: ""; ValueData: "{app}\{#MyAppExeName},0"; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\OpenDumpViewer.dmp\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" ""%1"""; Tasks: fileassoc

; ============================================================
; [Run] - インストール後の実行
; ============================================================
[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchAfterInstall}"; Flags: nowait postinstall skipifsilent

; ============================================================
; [UninstallDelete] - アンインストール時の追加削除
; ============================================================
[UninstallDelete]
Type: filesandordirs; Name: "{app}"

; ============================================================
; [Code] - Pascal Script
; ============================================================
[Code]
/// <summary>
/// インストール開始前: 旧バージョン (OraDB DUMP Viewer) を検出しサイレントアンインストール
/// v4.0.0 の商標準拠リネームに伴う処理。旧設定フォルダ %APPDATA%\OraDBDUMPViewer は
/// 旧アンインストーラーのデフォルト動作で削除される想定（再ライセンス認証が必要）。
/// </summary>
function InitializeSetup(): Boolean;
var
  UninstallKey: String;
  UninstallExe: String;
  ResultCode: Integer;
begin
  UninstallKey := 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{#MyOldAppId}';
  if RegQueryStringValue(HKLM, UninstallKey, 'UninstallString', UninstallExe) or
     RegQueryStringValue(HKCU, UninstallKey, 'UninstallString', UninstallExe) then
  begin
    { UninstallString は引用符付きなので直接 Exec に渡す }
    UninstallExe := RemoveQuotes(UninstallExe);
    Exec(UninstallExe, '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART', '',
         SW_HIDE, ewWaitUntilTerminated, ResultCode);
  end;
  Result := True;
end;

/// <summary>
/// もう一方の版 (安定版から見たベータ版、ベータ版から見た安定版) がこの PC に残っているか。
/// 両版とポータブル版は %APPDATA%\OpenDUMPViewer と %LOCALAPPDATA%\Open_DUMP_Viewer を
/// 共有しているため、残る版があるときは共有フォルダーを消さない。
/// 両版とも PrivilegesRequired=admin かつ 64 ビットモードなので Uninstall キーは HKLM の
/// 64 ビットビューにあり、64 ビットモードの Reg* は既定でそこを見る。HKCU も見るのは、
/// 将来ユーザー単位のインストールを許したときに備えるため。キーがあっても
/// アンインストーラー本体が無ければ (フォルダーを手で消した等) 残っていないとみなす。
/// ポータブル版はレジストリに何も残さないため、ここでは検出できない。
/// </summary>
function OtherEditionInstalled(): Boolean;
var
  Key: String;
  UninstallExe: String;
begin
  Result := False;
  Key := 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{#MyOtherAppUninstKey}';
  if RegQueryStringValue(HKLM, Key, 'UninstallString', UninstallExe) then
    Result := FileExists(RemoveQuotes(UninstallExe));
  if (not Result) and RegQueryStringValue(HKCU, Key, 'UninstallString', UninstallExe) then
    Result := FileExists(RemoveQuotes(UninstallExe));
end;

/// <summary>
/// アンインストール時: 自動セットアップした Oracle Instant Client を片付ける。
/// もう一方の版が残っているときは消さない (その版の impdp が使えなくなるため)。
/// %APPDATA%\OpenDUMPViewer (license.status / license.check / heartbeat.last) は消さない。
/// %LOCALAPPDATA%\Open_DUMP_Viewer\machine-id (端末の印。heartbeat と /licenses/refresh に使う)
/// も消さない。下の RemoveDir は空のフォルダーしか消さないので、machine-id があれば
/// 親フォルダーごと残る (入れ直しても同じ端末として扱われる)。
/// ライセンスは安定版・ベータ版・ポータブル版で共有しており、ポータブル版の有無は
/// 検出できない。ローカルのファイルを消してもサーバー側の割り当ては解放されない。
/// </summary>
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  ClientDir: String;
begin
  if CurUninstallStep <> usPostUninstall then
    Exit;

  ClientDir := ExpandConstant('{localappdata}\Open_DUMP_Viewer\oracle_client');
  if OtherEditionInstalled() then
  begin
    Log('Keeping ' + ClientDir + ': {#MyOtherAppUninstKey} is still installed');
    Exit;
  end;

  DelTree(ClientDir, True, True, True);
  { 親フォルダーは空のときだけ消える }
  RemoveDir(ExpandConstant('{localappdata}\Open_DUMP_Viewer'));
end;

/// <summary>
/// アンインストール完了後: フィードバックページへの誘導
/// インストール時の言語設定に応じたURLを生成
/// </summary>
procedure DeinitializeUninstall();
var
  ErrorCode: Integer;
  Lang: String;
  URL: String;
begin
  if MsgBox(CustomMessage('VisitReleasePage'), mbConfirmation, MB_YESNO) = IDNO then
    Exit;

  Lang := ActiveLanguage();
  if Lang = 'japanese' then Lang := 'ja'
  else if Lang = 'english' then Lang := 'en'
  else if Lang = 'german' then Lang := 'de'
  else if Lang = 'spanish' then Lang := 'es'
  else if Lang = 'french' then Lang := 'fr'
  else if Lang = 'italian' then Lang := 'it'
  else if Lang = 'korean' then Lang := 'ko'
  else if Lang = 'brazilianportuguese' then Lang := 'pt'
  else if Lang = 'russian' then Lang := 'ru'
  else if Lang = 'chinesesimplified' then Lang := 'zh'
  else Lang := 'en';

  URL := 'https://www.odv.dev/' + Lang + '/feedback?source=uninstall&version={#MyAppVersion}';
  ShellExec('open', URL, '', '', SW_SHOWNORMAL, ewNoWait, ErrorCode);
end;
