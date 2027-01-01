@echo off
setlocal EnableExtensions
chcp 65001 >nul
title Compilar ANR FG Manager (programa + instalador)
cd /d "%~dp0"

rem  build.cmd         -> versao COMPLETA (embute o pacote anr-fg-*-full.zip desta pasta)
rem  build.cmd lean    -> versao ENXUTA (sem pacote; baixa o oficial do GitHub na primeira execucao)
set "LEAN="
if /i "%~1"=="lean" set "LEAN=1"
set "OUTNAME=ANR-FG-Manager"
set "OUTSETUP=ANR-FG-Manager-Setup"
if defined LEAN (
    set "OUTNAME=ANR-FG-Manager-Lean"
    set "OUTSETUP=ANR-FG-Manager-Lean-Setup"
)
set "PAUSECMD=pause"
if defined CI set "PAUSECMD=rem"

set "FWDIR=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
set "CSC=%FWDIR%\csc.exe"
if not exist "%CSC%" (
    set "FWDIR=%WINDIR%\Microsoft.NET\Framework\v4.0.30319"
    set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
)
if not exist "%CSC%" (
    echo [ERRO] Compilador C# ^(.NET Framework 4^) nao encontrado em %WINDIR%\Microsoft.NET.
    %PAUSECMD%
    exit /b 1
)

set "COMPDLL=%FWDIR%\System.IO.Compression.dll"
if not exist "%COMPDLL%" (
    echo [ERRO] System.IO.Compression.dll nao encontrada ^(necessario .NET Framework 4.5 ou superior^).
    %PAUSECMD%
    exit /b 1
)

set "PKGZIP="
set "PKGCOUNT=0"
set "RES_PKG="
set "RES_NAME="
if defined LEAN goto :skippkg
for %%F in (anr-fg-*-full.zip anr-*-optiscaler-full.zip) do (
    set "PKGZIP=%%~nxF"
    set /a PKGCOUNT+=1
)
if "%PKGZIP%"=="" (
    echo [ERRO] Nenhum pacote encontrado nesta pasta.
    echo        Coloque aqui o pacote completo: anr-fg-V.B20-full.zip ^(ANR FG^) ou anr-0.2.1-optiscaler-full.zip ^(ANR 0.2.x^).
    echo        Atencao: "standalone", "addon" e "source" NAO servem.
    echo        Ou use "build.cmd lean" para a versao enxuta, sem pacote.
    %PAUSECMD%
    exit /b 1
)
if %PKGCOUNT% GTR 1 (
    echo [AVISO] Ha mais de um pacote nesta pasta. Usando: %PKGZIP%
    echo         Deixe so o pacote que voce quer embutir.
    echo.
)
>"pkgname.txt" echo %PKGZIP%
set "RES_PKG=/resource:%PKGZIP%,package.zip"
set "RES_NAME=/resource:pkgname.txt,package.name"
:skippkg

echo [1/2] Compilando %OUTNAME%.exe ^(o programa^)...
if defined LEAN (echo       Versao ENXUTA: sem pacote embutido) else (echo       Pacote embutido: %PKGZIP%)
echo.

if exist "%OUTNAME%.exe" del /f /q "%OUTNAME%.exe"

"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ ^
    "/out:%OUTNAME%.exe" ^
    "/win32icon:anr-fg.ico" ^
    "/reference:System.dll" ^
    "/reference:System.Core.dll" ^
    "/reference:System.Drawing.dll" ^
    "/reference:System.Windows.Forms.dll" ^
    "/reference:System.Management.dll" ^
    "/reference:%COMPDLL%" ^
    %RES_PKG% ^
    %RES_NAME% ^
    "/resource:anr-fg.ico,app.ico" ^
    "src\AssemblyInfo.cs" ^
    "src\JsonHelper.cs" ^
    "src\IniHelper.cs" ^
    "src\InstallShared.cs" ^
    "src\Extras.cs" ^
    "src\AppUpdater.cs" ^
    "src\BannerService.cs" ^
    "src\FpsOverlay.cs" ^
    "src\PackageAndInstaller.cs" ^
    "src\Scanner.cs" ^
    "src\UiControls.cs" ^
    "src\MainForm.cs" ^
    "src\Program.cs"

if errorlevel 1 (
    echo.
    echo [ERRO] Falha na compilacao do programa.
    %PAUSECMD%
    exit /b 1
)

echo.
echo [2/2] Compilando %OUTSETUP%.exe ^(o instalador, com o programa dentro^)...
echo.

if exist "%OUTSETUP%.exe" del /f /q "%OUTSETUP%.exe"

"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ ^
    "/out:%OUTSETUP%.exe" ^
    "/win32icon:anr-fg.ico" ^
    "/reference:System.dll" ^
    "/reference:System.Core.dll" ^
    "/reference:System.Drawing.dll" ^
    "/reference:System.Windows.Forms.dll" ^
    "/resource:%OUTNAME%.exe,payload.exe" ^
    "installer\SetupAssemblyInfo.cs" ^
    "src\InstallShared.cs" ^
    "src\UiControls.cs" ^
    "installer\SetupMain.cs"

if errorlevel 1 (
    echo.
    echo [ERRO] Falha na compilacao do instalador.
    %PAUSECMD%
    exit /b 1
)

if exist "pkgname.txt" del /f /q "pkgname.txt"
if not exist "dist" mkdir "dist"
copy /y "%OUTNAME%.exe" "dist\%OUTNAME%.exe" >nul
copy /y "%OUTSETUP%.exe" "dist\%OUTSETUP%.exe" >nul

echo.
echo [OK] Pronto! Arquivos gerados nesta pasta e em "dist":
echo      %OUTSETUP%.exe  ^(instalador: e o unico arquivo que voce precisa distribuir^)
echo      %OUTNAME%.exe        ^(versao portatil, sem instalar^)
echo.
echo Para publicar uma atualizacao no GitHub: crie uma Release com a tag da versao
echo ^(ex.: v2.2.1^) e anexe esses dois arquivos. Veja o LEIA-ME.txt.
echo.
%PAUSECMD%
