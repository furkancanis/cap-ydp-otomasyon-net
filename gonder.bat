@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"
title Derle - Gonder - Test Et
set LOG=ci-sonuc.txt
echo [%date% %time%] Islem basladi > %LOG%

echo === 1/4 Yerel derleme ===
dotnet build CapYdp.csproj -nologo -v q -clp:ErrorsOnly > build-yerel.txt 2>&1
if errorlevel 1 (
  echo YEREL_DERLEME_HATASI >> %LOG%
  type build-yerel.txt >> %LOG%
  echo Derleme hatasi. Ayrintilar ci-sonuc.txt dosyasinda.
  timeout /t 5 >nul
  exit /b 1
)
echo YEREL_DERLEME_BASARILI >> %LOG%

echo === 2/4 GitHub'a gonderiliyor ===
if not exist .github\workflows mkdir .github\workflows
copy /y ci\build-test.yml .github\workflows\build-test.yml >nul
git add -A
if exist commit-mesaji.txt (git commit -q -F commit-mesaji.txt) else (git commit -q -m "Guncelleme")
git push -q origin main >> %LOG% 2>&1
if errorlevel 1 (
  echo GIT_PUSH_HATASI >> %LOG%
  echo GitHub'a gonderilemedi. Ayrintilar ci-sonuc.txt dosyasinda.
  timeout /t 8 >nul
  exit /b 1
)
for /f %%i in ('git rev-parse HEAD') do set SHA=%%i
echo GONDERILDI %SHA% >> %LOG%

echo === 3/4 GitHub testleri bekleniyor (en fazla 12 dakika) ===
for /L %%n in (1,1,72) do (
  git fetch -q origin ci-results >nul 2>&1
  git show origin/ci-results:sonuc-%SHA%.txt > ci-tmp.txt 2>nul && goto bulundu
  ping -n 11 127.0.0.1 >nul
)
echo TEST_SONUCU_ZAMAN_ASIMI >> %LOG%
goto son

:bulundu
echo === 4/4 Sonuclar alindi ===
type ci-tmp.txt >> %LOG%
del ci-tmp.txt >nul 2>&1

:son
echo [%date% %time%] Bitti >> %LOG%
echo Bitti. Sonuclar ci-sonuc.txt dosyasinda.
timeout /t 5 >nul
endlocal
