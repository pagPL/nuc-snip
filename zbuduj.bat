@echo off
rem Buduje dist\nuc-snip.exe (.NET Framework 4.8, wbudowany w Windows 10/11) i uruchamia testy rdzenia
rem (blad testu nie blokuje budowania, tylko ostrzega).
rem Dodatkowe warianty: kazdy podfolder ..\nuc-snip-private\brands\<nazwa> (icon.ico, logo.png, Brand.cs)
rem buduje sie obok jako dist\<nazwa>-snip.exe. Jednorazowo potrzebne .NET SDK:  winget install Microsoft.DotNet.SDK.8
cd /d "%~dp0"
set "TESTY=ok"
dotnet test tests\NucSnip.Core.Tests -v q || set "TESTY=blad"
if not exist dist mkdir dist
call :wariant nuc "" || goto :blad
if exist "%~dp0..\nuc-snip-private\brands" (
  for /d %%D in ("%~dp0..\nuc-snip-private\brands\*") do (
    call :wariant %%~nxD "%%~fD" || goto :blad
  )
)
if "%TESTY%"=="blad" (
  echo.
  echo UWAGA: test nie przeszedl, ale program zbudowany. Zrob zrzut tego okna dla Claude.
)
goto :eof

:wariant
if "%~2"=="" (
  dotnet build src\NucSnip -c Release -p:Brand=%1 -t:Rebuild -v q || exit /b 1
) else (
  dotnet build src\NucSnip -c Release -p:Brand=%1 "-p:BrandDir=%~2" -t:Rebuild -v q || exit /b 1
)
copy /y src\NucSnip\bin\%1\Release\%1-snip.exe dist\ >nul
echo Gotowe: dist\%1-snip.exe
exit /b 0

:blad
echo.
echo BLAD - patrz komunikaty wyzej.
exit /b 1
