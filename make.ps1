param(
    [ValidateSet('build', 'run', 'publish', 'clean')]
    [string]$Task = 'build',
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug'
)

$ErrorActionPreference = 'Stop'
$solution = Join-Path $PSScriptRoot 'FFXIInventoryViewer.slnx'
$project = Join-Path $PSScriptRoot 'FFXIInventoryViewer.App/FFXIInventoryViewer.App.csproj'

switch ($Task) {
    'build' {
        $output = Join-Path $PSScriptRoot 'artifacts/verify'
        $stage = 'artifacts/publish-stage/'
        dotnet publish $project --configuration $Configuration --output $output --ignore-failed-sources "-p:OutputPath=$stage"
        if ($LASTEXITCODE -eq 0) {
            $appStage = Join-Path $PSScriptRoot 'FFXIInventoryViewer.App/artifacts/publish-stage'
            $coreStage = Join-Path $PSScriptRoot 'FFXIInventoryViewer.Core/artifacts/publish-stage'
            $pri = Join-Path $appStage 'FFXIInventoryViewer.App.pri'
            if (Test-Path -LiteralPath $pri) { Copy-Item -LiteralPath $pri -Destination $output -Force }
            $root = [System.IO.Path]::GetFullPath($PSScriptRoot).TrimEnd([System.IO.Path]::DirectorySeparatorChar) + [System.IO.Path]::DirectorySeparatorChar
            foreach ($path in @($appStage, $coreStage)) {
                if (Test-Path -LiteralPath $path) {
                    $resolved = [System.IO.Path]::GetFullPath($path)
                    if (-not $resolved.StartsWith($root, [System.StringComparison]::OrdinalIgnoreCase)) { throw "Refusing to remove path outside workspace: $resolved" }
                    Remove-Item -LiteralPath $resolved -Recurse -Force
                }
            }
        }
    }
    'run' {
        dotnet run --project $project --configuration $Configuration
    }
    'publish' {
        dotnet publish $project --configuration $Configuration --runtime win-x64 --self-contained false
    }
    'clean' {
        dotnet clean $solution --configuration $Configuration
    }
}

if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

