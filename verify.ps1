# Build both variants in an isolated folder. No live notes or model requests.
$ErrorActionPreference = 'Stop'
$stage = Join-Path $PSScriptRoot ('artifacts\verify-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage | Out-Null
foreach ($name in 'App.cs','Notes.cs','Cloud.cs','UiTasks.cs','Connection.cs','Gallery.cs','Gallery.Actions.cs','Gallery.Navigation.cs','Gallery.Search.cs','Gallery.View.cs','Gallery.Preview.cs','Library.cs','Library.Imaging.cs','AiModels.cs','EagleMcp.cs','IntegrationSettings.cs','Shell.xaml','Gallery.xaml','Tests.cs','Check.cs','app.manifest','star.ico','build.ps1') {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $name) -Destination $stage
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'skills') -Destination $stage -Recurse
Push-Location -LiteralPath $stage
try {
    . .\build.ps1 -TestBuild
    $testApp = Join-Path $stage '凤凰座A.exe'
    $test = Start-Process -FilePath $testApp -ArgumentList '--gallery-test' -WorkingDirectory $stage -WindowStyle Hidden -PassThru -Wait
    if ($test.ExitCode -ne 0) {
        if (Test-Path -LiteralPath 'test-error.txt') { Get-Content -LiteralPath 'test-error.txt' -Encoding UTF8 }
        throw "Gallery test failed with code $($test.ExitCode)"
    }
    Get-Content -LiteralPath 'test-art.txt' -Encoding UTF8
    $libraries = @(Get-ChildItem -Path '.\artcheck-*\Gallery\StarNotes.xml' -File)
    if ($libraries.Count -ne 1) { throw 'Expected exactly one test library.' }
    . .\build.ps1
    $releaseApp = Join-Path $stage '凤凰座A-2.4.7.exe'
    & dotnet $compiler.FullName /target:exe /noconfig /nostdlib+ /nologo /platform:x64 /out:Check.exe @refs Check.cs
    if ($LASTEXITCODE) { throw 'Check.cs failed to compile.' }
    & .\Check.exe $releaseApp $libraries[0].DirectoryName
    if ($LASTEXITCODE) { throw 'Release tests failed.' }
    Write-Output "Verified release in $stage"
} finally {
    Pop-Location
}
