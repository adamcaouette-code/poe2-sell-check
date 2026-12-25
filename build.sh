#!/bin/bash
# Compile only against the Windows .NET Framework 4.7.2 reference libraries, so nothing Mono-only can slip in.
set -e
A=/usr/lib/mono/4.7.2-api
R="-noconfig -nostdlib -lib:$A -r:$A/mscorlib.dll -r:$A/System.dll -r:$A/System.Core.dll -r:$A/System.Drawing.dll -r:$A/System.Windows.Forms.dll -r:$A/System.Web.Extensions.dll -r:$A/System.Security.dll"
mcs -unsafe+ -target:winexe -platform:anycpu -optimize+ -out:PoE2SellCheck.exe -win32manifest:app.manifest -resource:stats.txt,stats.txt -resource:bases.txt,bases.txt -resource:coins.txt,coins.txt -resource:gear.txt,gear.txt -resource:weapons.txt,weapons.txt -resource:fonts/Barlow_400Regular.ttf,Barlow_400Regular.ttf -resource:fonts/Barlow_600SemiBold.ttf,Barlow_600SemiBold.ttf -resource:fonts/AlegreyaSC_700Bold.ttf,AlegreyaSC_700Bold.ttf $(for f in art/baked/*.png; do echo -resource:$f,$(basename $f); done) $R Type.cs Art.cs Clip.cs Safe.cs Core.cs Sage.cs History.cs App.cs
