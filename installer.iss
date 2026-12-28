[Setup]
AppId=084AFCBE-FE9B-4AE6-A376-0798203AF227
AppName=Acai
AppVersion=1.0.0
AppPublisher=DeepIgnite
DefaultDirName={autopf}\Acai
DefaultGroupName=Acai 1.0
OutputBaseFilename=Acai-windows-x64
Compression=lzma2/ultra64
SolidCompression=yes
ChangesEnvironment=yes
ChangesAssociations=yes
LicenseFile="LICENSE"

ArchitecturesInstallIn64BitMode=x64compatible
SetupIconFile=acai.ico
UninstallDisplayIcon={app}\acai.ico
UninstallDisplayName=Acai
UninstallIconFile=acai.ico
AppCopyright=Copyright © 2026 DeepIgnite

[Files]
; Acai and the standalone updater apphosts.
Source: "bin\Release\net10.0\win-x64\publish\Acai.exe"; DestDir: "{app}\bin"; DestName: "acai.exe"; Flags: ignoreversion
Source: "bin\Release\net10.0\win-x64\publish\Acai.Updater.exe"; DestDir: "{app}\bin"; DestName: "acai.updater.exe"; Flags: ignoreversion

; .NET runtime libraries and all culture/resource folders belong under bin.
Source: "bin\Release\net10.0\win-x64\publish\*.dll"; DestDir: "{app}\bin"; Flags: ignoreversion
Source: "bin\Release\net10.0\win-x64\publish\*.json"; DestDir: "{app}\bin"; Flags: ignoreversion
Source: "bin\Release\net10.0\win-x64\publish\cs\*"; DestDir: "{app}\bin\cs"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "bin\Release\net10.0\win-x64\publish\de\*"; DestDir: "{app}\bin\de"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "bin\Release\net10.0\win-x64\publish\es\*"; DestDir: "{app}\bin\es"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "bin\Release\net10.0\win-x64\publish\fr\*"; DestDir: "{app}\bin\fr"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "bin\Release\net10.0\win-x64\publish\it\*"; DestDir: "{app}\bin\it"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "bin\Release\net10.0\win-x64\publish\ja\*"; DestDir: "{app}\bin\ja"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "bin\Release\net10.0\win-x64\publish\ko\*"; DestDir: "{app}\bin\ko"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "bin\Release\net10.0\win-x64\publish\pl\*"; DestDir: "{app}\bin\pl"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "bin\Release\net10.0\win-x64\publish\pt-BR\*"; DestDir: "{app}\bin\pt-BR"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "bin\Release\net10.0\win-x64\publish\ru\*"; DestDir: "{app}\bin\ru"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "bin\Release\net10.0\win-x64\publish\tr\*"; DestDir: "{app}\bin\tr"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "bin\Release\net10.0\win-x64\publish\zh-Hans\*"; DestDir: "{app}\bin\zh-Hans"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "bin\Release\net10.0\win-x64\publish\zh-Hant\*"; DestDir: "{app}\bin\zh-Hant"; Flags: ignoreversion recursesubdirs createallsubdirs

; Root documentation, license, icon, and metadata.
Source: "README.md"; DestDir: "{app}"; Flags: isreadme
Source: "LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "acai.ico"; DestDir: "{app}"; Flags: ignoreversion
Source: "docs\*"; DestDir: "{app}\docs"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "metadata\*"; DestDir: "{app}\metadata"; Flags: ignoreversion recursesubdirs createallsubdirs

; Examples keep the source files together in the examples folder.
Source: "demo\*.acai"; DestDir: "{app}\examples"; Flags: ignoreversion

[Registry]
; Add the bin directory to the user's PATH so acai.exe is directly callable.
Root: HKCU; Subkey: "Environment"; ValueType: expandsz; ValueName: "Path"; ValueData: "{olddata};{app}\bin"; Check: NeedsAddPath
; Map the .acai extension to your unique ProgID ("MyProgramFile.acai")
Root: HKA; Subkey: "Software\Classes\.acai"; ValueType: string; ValueName: ""; ValueData: "DeepIgnite.Acai.acai"; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.acai\OpenWithProgids"; ValueType: string; ValueName: "DeepIgnite.Acai.acai"; ValueData: ""; Flags: uninsdeletevalue

; Set the "Type" description shown in Windows File Explorer
Root: HKA; Subkey: "Software\Classes\DeepIgnite.Acai.acai"; ValueType: string; ValueName: ""; ValueData: "Acai File"; Flags: uninsdeletekey

; Set the custom icon ("img") shown in Windows File Explorer
Root: HKA; Subkey: "Software\Classes\DeepIgnite.Acai.acai\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\bin\Acai.exe,0"

; Set the command to launch your program when double-clicking a .acai file
Root: HKA; Subkey: "Software\Classes\DeepIgnite.Acai.acai\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\bin\Acai.exe"" ""%1"""

[Dirs]
Name: "{localappdata}\Acai\update"; Permissions: users-full

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts"

[Icons]
Name: "{autoprograms}\Acai"; Filename: "{app}\bin\acai.exe"; WorkingDir: "{app}"; IconFilename: "{app}\acai.ico"
Name: "{autodesktop}\Acai"; Filename: "{app}\bin\acai.exe"; WorkingDir: "{app}"; IconFilename: "{app}\acai.ico"; Tasks: desktopicon

[UninstallDelete]
Type: filesandordirs; Name: "{localappdata}\Acai\update"

[Code]
function NeedsAddPath(): Boolean;
var
  OldPath: String;
  AppPath: String;
  CleanOldPath: String;
  CleanAppPath: String;
begin
  // Look up the current User PATH from Environment
  if RegQueryStringValue(HKEY_CURRENT_USER, 'Environment', 'Path', OldPath) then
  begin
    AppPath := ExpandConstant('{app}\bin');
    
    // Step 1: Assign the original text values to our "Clean" string variables
    CleanAppPath := AppPath;
    CleanOldPath := OldPath;
    
    // Step 2: Run StringChange directly on the variables (it modifies them in place)
    StringChange(CleanAppPath, '\', '\\');
    StringChange(CleanOldPath, '\', '\\');
    
    // Step 3: Check if our clean path is already inside the system PATH
    if Pos(CleanAppPath, CleanOldPath) = 0 then
    begin
      Result := True;
    end
    else
    begin
      Result := False;
    end;
  end
  else
  begin
    // If the PATH variable doesn't exist at all, we definitely need to create it
    Result := True;
  end;
end;
