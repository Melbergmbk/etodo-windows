; Etodo Windows kurulumu (Inno Setup 6). CI derler:
;   iscc /DAppVersion=0.1.0.N /DSourceDir=<publish klasörü> windows\installer\Etodo.iss
; Yönetici izni istemez; kullanıcının kendi klasörüne kurar.

#ifndef AppVersion
  #define AppVersion "0.1.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\src\Etodo.App\bin\Release\net10.0-windows\win-x64\publish"
#endif

[Setup]
; Sabit kimlik: sonraki sürümler aynı kurulumun üstüne yazar. Değiştirilmemeli.
AppId={{6F2C9A4E-3B1D-4E7A-9C58-2D0F1B7E4A93}
AppName=Etodo
AppVersion={#AppVersion}
AppVerName=Etodo {#AppVersion}
AppPublisher=Melih Buğra Karaşın
AppPublisherURL=https://github.com/Melbergmbk/etodo-windows
VersionInfoVersion={#AppVersion}
DefaultDirName={localappdata}\Programs\Etodo
DisableProgramGroupPage=yes
DefaultGroupName=Etodo
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
; Uygulama açıkken kurulum ve kaldırma kapatılmasını ister.
AppMutex=Local\Etodo
SetupIconFile=..\src\Etodo.App\Assets\Etodo.ico
UninstallDisplayIcon={app}\Etodo.exe
UninstallDisplayName=Etodo
WizardStyle=modern
DisableWelcomePage=no
DisableReadyPage=yes
OutputDir=Output
OutputBaseFilename=Etodo-Setup-{#AppVersion}
Compression=lzma2/max
SolidCompression=yes

[Languages]
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"

[Tasks]
Name: "masaustu"; Description: "Masaüstüne kısayol koy"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Etodo"; Filename: "{app}\Etodo.exe"
Name: "{autodesktop}\Etodo"; Filename: "{app}\Etodo.exe"; Tasks: masaustu

[Run]
; Güncellemede (sessiz kurulum) da uygulama yeniden açılsın diye skipifsilent yok.
; CI denemesi /NOLAUNCH vererek açılmayı engeller.
Filename: "{app}\Etodo.exe"; Description: "Etodo'yu aç"; Flags: nowait postinstall; Check: LaunchAllowed

[UninstallDelete]
; Araçlar, ayarlar ve geçmiş; indirilen dosyalara dokunulmaz.
Type: filesandordirs; Name: "{localappdata}\Etodo"
Type: dirifempty; Name: "{app}"

[Code]
function LaunchAllowed: Boolean;
var
  I: Integer;
begin
  Result := True;
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), '/NOLAUNCH') = 0 then
      Result := False;
end;
