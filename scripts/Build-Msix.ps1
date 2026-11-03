param(
    [Parameter(Mandatory = $true)]
    [string]$IdentityName,
    [Parameter(Mandatory = $true)]
    [string]$Publisher,
    [string]$Runtime = "win-x64",
    [string]$Configuration = "Release",
    [string]$ArtifactsRoot = (Join-Path $PSScriptRoot "..\artifacts")
)

$ErrorActionPreference = "Stop"

function Escape-XmlAttribute([string]$Value) {
    return [Security.SecurityElement]::Escape($Value)
}

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
[xml]$propsXml = Get-Content -Path (Join-Path $repoRoot "Directory.Build.props")
$version = [string]$propsXml.Project.PropertyGroup.Version
if ($version -notmatch '^\d+\.\d+\.\d+$') {
    throw "Expected a three-part version in Directory.Build.props, found: $version"
}

$msixVersion = "$version.0"
$releaseRoot = Join-Path $ArtifactsRoot "YiboLabel-$version-msix"
$stageDir = Join-Path $releaseRoot "package"
$appDir = Join-Path $stageDir "app"
$agentDir = Join-Path $appDir "print-agent-x86"
$outputPath = Join-Path $releaseRoot "YiboLabel-$version.msix"
$makeAppx = "C:\Program Files (x86)\Windows Kits\10\bin\10.0.26100.0\x64\makeappx.exe"

if (-not (Test-Path -LiteralPath $makeAppx)) {
    throw "makeappx.exe was not found: $makeAppx"
}
if (Test-Path -LiteralPath $releaseRoot) {
    throw "Release directory already exists: $releaseRoot"
}

New-Item -ItemType Directory -Path $appDir, $agentDir, (Join-Path $stageDir "Assets") | Out-Null

Push-Location (Join-Path $repoRoot "src\YiboLabel.App\ClientApp")
try {
    npm run build
}
finally {
    Pop-Location
}

dotnet publish (Join-Path $repoRoot "src\YiboLabel.App\YiboLabel.App.csproj") -c $Configuration -r $Runtime --self-contained true -o $appDir
dotnet publish (Join-Path $repoRoot "src\YiboLabel.PrintAgent\YiboLabel.PrintAgent.csproj") -c $Configuration -r win-x86 --self-contained true -o $agentDir
dotnet publish (Join-Path $repoRoot "src\YiboLabel.Desktop\YiboLabel.Desktop.csproj") -c $Configuration -r $Runtime --self-contained true -o $appDir

Copy-Item -LiteralPath (Join-Path $repoRoot "assets\branding\YiboLabel-64.png") -Destination (Join-Path $stageDir "Assets\StoreLogo.png")
Copy-Item -LiteralPath (Join-Path $repoRoot "assets\branding\YiboLabel-256.png") -Destination (Join-Path $stageDir "Assets\Square150x150Logo.png")
Copy-Item -LiteralPath (Join-Path $repoRoot "assets\branding\YiboLabel-48.png") -Destination (Join-Path $stageDir "Assets\Square44x44Logo.png")

$manifestTemplate = Get-Content -Raw -Path (Join-Path $repoRoot "packaging\AppxManifest.xml")
$manifest = $manifestTemplate.Replace("__IDENTITY_NAME__", (Escape-XmlAttribute $IdentityName)).Replace("__PUBLISHER__", (Escape-XmlAttribute $Publisher)).Replace("__VERSION__", $msixVersion)
[IO.File]::WriteAllText((Join-Path $stageDir "AppxManifest.xml"), $manifest, [Text.UTF8Encoding]::new($false))

& $makeAppx pack /d $stageDir /p $outputPath /o
if ($LASTEXITCODE -ne 0) {
    throw "makeappx failed with exit code $LASTEXITCODE"
}

Write-Output "Unsigned MSIX created: $outputPath"
