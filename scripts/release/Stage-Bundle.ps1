param(
    [Parameter(Mandatory = $true)][string] $PublishDirectory,
    [Parameter(Mandatory = $true)][string] $StageDirectory,
    [Parameter(Mandatory = $true)][string] $RepositoryRoot
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path -LiteralPath $PublishDirectory)) {
    throw "The publish folder was not found: $PublishDirectory"
}

if (Test-Path -LiteralPath $StageDirectory) {
    Remove-Item -LiteralPath $StageDirectory -Recurse -Force
}

New-Item -ItemType Directory -Path $StageDirectory -Force | Out-Null
Copy-Item -Path (Join-Path $PublishDirectory '*') -Destination $StageDirectory -Recurse -Force

foreach ($fileName in 'LICENSE.txt', 'README.md', 'WhatsNew.md') {
    $source = Join-Path $RepositoryRoot $fileName
    if (-not (Test-Path -LiteralPath $source)) {
        throw "The release document was not found: $source"
    }
    Copy-Item -LiteralPath $source -Destination $StageDirectory -Force
}

Get-ChildItem -Path $StageDirectory -Recurse -Include '*.pdb' -Force | Remove-Item -Force

Get-ChildItem -LiteralPath $StageDirectory -Force |
    Format-Table Name, Length -AutoSize |
    Out-String -Width 200 |
    Write-Host
