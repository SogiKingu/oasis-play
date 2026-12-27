@echo off
rem Builds oasisnetplay.dll (Dolphin) or oasisroom.dll (Lichii, Azahar) with Visual Studio's build tools and the Qt that Dolphin itself is built with:
rem   build-win.cmd <dolphin's source>\Externals\Qt\Qt6.8.3\x64 [oasisroom]
rem (that folder: github.com/dolphin-emu/qt-windows; the add-on loads in this Qt 6 or a newer one)
call "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat" >nul
set Q=%~1
set N=%~2
if "%N%"=="" set N=oasisnetplay
set T=%TEMP%\%N%
if not exist "%T%" mkdir "%T%"
cd /d "%~dp0"
"%Q%\bin\moc.exe" -I"%Q%\include" -I"%Q%\include\QtGui" %N%.cpp -o "%T%\%N%.moc" || exit /b 1
cl /nologo /LD /MD /O2 /std:c++20 /Zc:__cplusplus /permissive- /EHsc /utf-8 /DQT_NO_DEBUG /DQT_PLUGIN /DQT_CORE_LIB /DQT_GUI_LIB /DQT_WIDGETS_LIB /DNOMINMAX /DUNICODE /I"%T%" /I"%Q%\include" /I"%Q%\include\QtCore" /I"%Q%\include\QtGui" /I"%Q%\include\QtWidgets" %N%.cpp /Fo"%T%\\" /Fe%N%.dll /link /IMPLIB:"%T%\o.lib" /LIBPATH:"%Q%\lib" Qt6Core.lib Qt6Gui.lib Qt6Widgets.lib ws2_32.lib user32.lib
