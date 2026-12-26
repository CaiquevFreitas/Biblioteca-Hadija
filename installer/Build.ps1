param([string]$Compiler = 'ISCC.exe')

$ErrorActionPreference = 'Stop'
$compilerPath = (Get-Command $Compiler -CommandType Application).Source
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'src\BibliotecaHadija.Presentation\BibliotecaHadija.Presentation.csproj'
# Uma pasta nova evita empacotar sobras de publicações anteriores.
$publish = Join-Path $root "artifacts\publish\$([guid]::NewGuid().ToString('N'))"
dotnet publish $project -c Release -r win-x64 --self-contained true -o $publish -m:1 `
    -p:DebugType=None -p:DebugSymbols=false --disable-build-servers
if ($LASTEXITCODE -ne 0) { throw 'Falha ao publicar o aplicativo.' }

foreach ($file in 'BibliotecaHadija.Presentation.exe', 'coreclr.dll', 'PresentationFramework.dll', 'e_sqlite3.dll') {
    if (!(Test-Path -LiteralPath (Join-Path $publish $file) -PathType Leaf)) {
        throw "Publicacao incompleta. Arquivo ausente $file"
    }
}

& $compilerPath /Qp "/DPublishDir=$publish" (Join-Path $PSScriptRoot 'BibliotecaHadija.iss')
if ($LASTEXITCODE -ne 0) { throw 'Falha ao gerar o instalador.' }
