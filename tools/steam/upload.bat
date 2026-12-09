@echo off
rem Builds\Steam klasorunu ana App'e yukler; Steamworks > SteamPipe > Builds'ten closedtest branch'ine alinir.
rem Once Unity'de Senzora/Steam/Build Release calistir.
rem steamcmd: https://developer.valvesoftware.com/wiki/SteamCMD adresinden indirip C:\steamcmd icine ac.

set STEAMCMD=C:\steamcmd\steamcmd.exe
if not exist "%STEAMCMD%" (
  echo steamcmd bulunamadi: %STEAMCMD%
  exit /b 1
)
if not exist "%~dp0..\..\Builds\Steam\Senzora.exe" (
  echo Build yok: once Unity'de Senzora/Steam/Build Release.
  exit /b 1
)

set /p STEAM_USER=Steamworks kullanici adi:
rem Sifre ve Steam Guard kodunu steamcmd kendisi sorar; ilk giristen sonra hatirlar.
"%STEAMCMD%" +login %STEAM_USER% +run_app_build "%~dp0app_build_4318840.vdf" +quit
pause
