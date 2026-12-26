#!/bin/bash
# Compile only against the Windows .NET Framework 4.7.2 reference libraries, so nothing Mono-only can slip in.
set -e
cd "$(dirname "$0")"
# "./build.sh" makes the program people use. "./build.sh dev" makes PoE2SellCheck-dev.exe, which can talk to a stand-in server on this computer and has the --test and --audit options. Never share that one.
# "./build.sh tests" makes the regression tests.
OUT=PoE2SellCheck.exe; EXTRA=""; TARGET=winexe
if [ "${1:-}" = dev ]; then OUT=PoE2SellCheck-dev.exe; EXTRA="-define:DEV_BUILD"; fi
if [ "${1:-}" = tests ]; then OUT=tests/Regression.exe; EXTRA="-define:DEV_BUILD -main:SellCheck.Tests.Run tests/Regression.cs"; TARGET=exe; fi
A=/usr/lib/mono/4.7.2-api
R="-noconfig -nostdlib -lib:$A -r:$A/mscorlib.dll -r:$A/System.dll -r:$A/System.Core.dll -r:$A/System.Drawing.dll -r:$A/System.Windows.Forms.dll -r:$A/System.Web.Extensions.dll -r:$A/System.Security.dll"
mcs -unsafe+ -target:$TARGET -platform:anycpu -optimize+ -out:$OUT $EXTRA -win32manifest:app.manifest -resource:stats.txt,stats.txt -resource:bases.txt,bases.txt -resource:coins.txt,coins.txt -resource:gear.txt,gear.txt -resource:weapons.txt,weapons.txt -resource:fonts/Barlow_400Regular.ttf,Barlow_400Regular.ttf -resource:fonts/Barlow_600SemiBold.ttf,Barlow_600SemiBold.ttf -resource:fonts/AlegreyaSC_700Bold.ttf,AlegreyaSC_700Bold.ttf $(for f in art/baked/*.png; do echo -resource:$f,$(basename $f); done) $R Type.cs Art.cs Clip.cs Safe.cs Install.cs Core.cs Sage.cs History.cs App.cs
if [ "${1:-}" = tests ]; then mcs -target:winexe -out:tests/PathOfExileFake.exe -r:System.Windows.Forms -r:System.Drawing tests/Fake.cs; fi # the stand-in game window
