$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$env:HF_HUB_DISABLE_XET = '1'
$env:PYTHONUTF8 = '1'
$ProgressPreference = 'SilentlyContinue'
Invoke-WebRequest 'https://api.nuget.org/v3-flatcontainer/python/3.11.9/python.3.11.9.nupkg' -OutFile python.zip
Expand-Archive python.zip -DestinationPath python-package
$python = Join-Path $PWD 'python-package/tools/python.exe'
& $python -m pip install --disable-pip-version-check -r requirements.txt
if ($LASTEXITCODE) { throw 'Installation des dépendances impossible' }
& $python -m venv converter
$convert = Join-Path $PWD 'converter/Scripts/python.exe'
& $convert -m pip install --disable-pip-version-check torch==2.5.1 --index-url https://download.pytorch.org/whl/cpu
if ($LASTEXITCODE) { throw 'Installation de Torch impossible' }
& $convert -m pip install --disable-pip-version-check transformers==4.46.3 ctranslate2==4.5.0 sentencepiece==0.2.1 sacremoses
if ($LASTEXITCODE) { throw 'Installation du convertisseur impossible' }
& $convert convert_models.py
if ($LASTEXITCODE) { throw 'Conversion des modèles impossible' }
New-Item -ItemType Directory -Force stage12 | Out-Null
New-Item -ItemType Directory -Force stage12/models | Out-Null
Copy-Item -Recurse 'python-package/tools' 'stage12/runtime'
Copy-Item -Recurse direct 'stage12/models/direct'
& $python -c "from huggingface_hub import snapshot_download; [snapshot_download('Systran/faster-whisper-'+name,local_dir='stage12/models/whisper-'+name,allow_patterns=['config.json','model.bin','tokenizer.json','vocabulary.*','preprocessor_config.json']) for name in ['base','small']]"
if ($LASTEXITCODE) { throw 'Téléchargement de Whisper impossible' }
Copy-Item app.py,index.html,Lisez-moi.txt stage12
$csc = "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe"
& $csc /nologo /target:winexe '/out:stage12/Fawzi Translate.exe' '/win32icon:app.ico' /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll launcher_update.cs
if ($LASTEXITCODE) { throw 'Compilation du lanceur impossible' }
& $csc /nologo /target:winexe '/out:stage12/Fawzi Translate Overlay.exe' /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Web.Extensions.dll overlay.cs
if ($LASTEXITCODE) { throw 'Compilation de la fenêtre flottante impossible' }
$nsis = Get-Command makensis.exe -ErrorAction SilentlyContinue
if ($nsis) { $makensis = $nsis.Source } else { $makensis = "${env:ProgramFiles(x86)}/NSIS/makensis.exe" }
& $makensis /V2 setup.nsi
if ($LASTEXITCODE) { throw 'Création de l’installateur impossible' }
