$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$env:PYTHONUTF8 = '1'
$env:HF_HUB_DISABLE_XET = '1'
$ProgressPreference = 'SilentlyContinue'
if (Test-Path stage20) { throw 'Utilise un dossier de compilation neuf, sans stage20.' }
function Assert-Success { if ($LASTEXITCODE -ne 0) { throw "Commande en échec ($LASTEXITCODE)." } }
Invoke-WebRequest 'https://api.nuget.org/v3-flatcontainer/python/3.11.9/python.3.11.9.nupkg' -OutFile python.zip
Expand-Archive python.zip -DestinationPath python-package
$python = Join-Path $PWD 'python-package/tools/python.exe'
& $python -m pip install --disable-pip-version-check -r requirements.txt
Assert-Success
& $python -m venv converter
Assert-Success
$convert = Join-Path $PWD 'converter/Scripts/python.exe'
& $convert -m pip install --disable-pip-version-check torch==2.5.1 --index-url https://download.pytorch.org/whl/cpu
Assert-Success
& $convert -m pip install --disable-pip-version-check transformers==4.46.3 ctranslate2==4.5.0 sentencepiece==0.2.1 sacremoses huggingface_hub
Assert-Success
& $convert convert_models.py
Assert-Success
New-Item -ItemType Directory -Force stage20/models | Out-Null
Copy-Item -Recurse 'python-package/tools' 'stage20/runtime'
Copy-Item -Recurse direct 'stage20/models/direct'
& $python -c "from huggingface_hub import snapshot_download; [snapshot_download('Systran/faster-whisper-'+name,local_dir='stage20/models/whisper-'+name,allow_patterns=['config.json','model.bin','tokenizer.json','vocabulary.*','preprocessor_config.json']) for name in ['base','small']]"
Assert-Success
Copy-Item app.py,gpu_engine.py,index.html,Lisez-moi.txt stage20
& dotnet publish Engine.csproj -c Release -r win-x64 --self-contained true -o stage20/engine
Assert-Success
$csc = "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe"
& $csc /nologo /target:winexe '/out:stage20/Fawzi Translate.exe' '/win32icon:app.ico' /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll launcher_update.cs
Assert-Success
& $csc /nologo /target:winexe '/out:stage20/Fawzi Translate Overlay.exe' /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Web.Extensions.dll overlay.cs
Assert-Success
$nsis = Get-Command makensis.exe -ErrorAction SilentlyContinue
if ($nsis) { $makensis = $nsis.Source } else { $makensis = "${env:ProgramFiles(x86)}/NSIS/makensis.exe" }
& $makensis /V2 setup.nsi
Assert-Success
