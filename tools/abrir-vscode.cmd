@echo off
rem ===================================================================
rem  GVX Motor - abre VS Code usando el SDK privado de .NET 10.
rem  Las variables solo afectan a este proceso y a la ventana de VS Code
rem  que se abre desde aqui; no se cambia nada global del sistema.
rem ===================================================================
setlocal

set "GVX_DOTNET=C:\Users\PC\sdks\dotnet10"

if not exist "%GVX_DOTNET%\dotnet.exe" (
    echo [GVX] No se encontro el SDK privado en %GVX_DOTNET%
    echo [GVX] Revisa docs\DECISIONS.md, decision D-001.
    pause
    exit /b 1
)

rem Si VS Code ya esta abierto, la ventana nueva heredaria su entorno
rem (sin el SDK privado). Por eso hay que cerrarlo antes.
tasklist /fi "imagename eq Code.exe" 2>nul | find /i "Code.exe" >nul
if not errorlevel 1 (
    echo [GVX] VS Code ya esta abierto. Cierra todas sus ventanas y vuelve a ejecutar este archivo.
    pause
    exit /b 1
)

set "DOTNET_ROOT=%GVX_DOTNET%"
set "PATH=%GVX_DOTNET%;%PATH%"
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
set "DOTNET_NOLOGO=1"
set "DOTNET_GENERATE_ASPNET_CERTIFICATE=false"

call code "%~dp0.."
