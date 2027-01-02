[Setup]
AppId=084AFCBE-FE9B-4AE6-A376-0798203AF227
AppName=Acai
AppVersion=1.0.0
AllowDowngrading=yes
AppPublisher=DeepIgnite
DefaultDirName={autopf}\Acai
DefaultGroupName=Acai 1.0
OutputBaseFilename=acai-windows-x64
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
; Includes Acai, its updater, and all self-contained .NET runtime files.
Source: "bin\Release\net10.0\win-x64\publish\*"; DestDir: "{app}\bin"; Flags: ignoreversion recursesubdirs createallsubdirs

; Include the Windows TCC distribution used by `acai compile`.
Source: "tools\toolchains\tcc\windows\*"; DestDir: "{app}\tools\tcc\windows"; Flags: ignoreversion recursesubdirs createallsubdirs

; Root documentation, license, icon, and metadata.
Source: "README.md"; DestDir: "{app}"; Flags: isreadme
Source: "LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "acai.ico"; DestDir: "{app}"; Flags: ignoreversion
Source: "docs\*"; DestDir: "{app}\docs"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "metadata\*"; DestDir: "{app}\metadata"; Flags: ignoreversion recursesubdirs createallsubdirs

; Publish curated examples and category folders, never development/demo files.
Source: "examples\*"; DestDir: "{app}\examples"; Flags: ignoreversion recursesubdirs createallsubdirs

[Registry]
; Add the bin directory to the user's PATH so acai.exe is directly callable.
Root: HKCU; Subkey: "Environment"; ValueType: expandsz; ValueName: "Path"; ValueData: "{olddata};{app}\bin"; Check: NeedsAddPath
; Map the .acai extension to your unique ProgID ("MyProgramFile.acai")
Root: HKA; Subkey: "Software\Classes\.acai"; ValueType: string; ValueName: ""; ValueData: "DeepIgnite.Acai.acai"; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.acai\OpenWithProgids"; ValueType: string; ValueName: "DeepIgnite.Acai.acai"; ValueData: ""; Flags: uninsdeletevalue

; Set the "Type" description shown in Windows File Explorer
Root: HKA; Subkey: "Software\Classes\DeepIgnite.Acai.acai"; ValueType: string; ValueName: ""; ValueData: "Acai File"; Flags: uninsdeletekey

; Set the custom icon ("img") shown in Windows File Explorer
Root: HKA; Subkey: "Software\Classes\DeepIgnite.Acai.acai\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\bin\acai.exe,0"

; Set the command to launch your program when double-clicking a .acai file
Root: HKA; Subkey: "Software\Classes\DeepIgnite.Acai.acai\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\bin\acai.exe"" ""%1"""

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
