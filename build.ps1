param([switch]$TestBuild)
$ErrorActionPreference="Stop"
Set-Location -LiteralPath $PSScriptRoot
$ref="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$refs=@('mscorlib','System','System.Core','System.Xml','System.Xaml','System.Security','System.Web.Extensions','System.Windows.Forms','System.Drawing','WPF\PresentationCore','WPF\PresentationFramework','WPF\WindowsBase') | ForEach-Object {"/reference:$ref\$_.dll"}
$outputName=if($TestBuild){'凤凰座A.exe'}else{'凤凰座A-2.4.7.exe'}
$flags=@('/target:winexe','/noconfig','/nostdlib+','/optimize+','/platform:x64','/utf8output','/nologo',"/out:$outputName",'/resource:Shell.xaml,Shell.xaml','/resource:Gallery.xaml,Gallery.xaml')
if(Test-Path -LiteralPath 'star.ico'){$flags+='/win32icon:star.ico'}
if(Test-Path -LiteralPath 'app.manifest'){$flags+='/win32manifest:app.manifest'}
if(Test-Path -LiteralPath 'skills\eagle-mcp\SKILL.md'){$flags+='/resource:skills\eagle-mcp\SKILL.md,EagleMcpSkill.md'}
if($TestBuild){$flags+='/define:TEST'}
$compiler=Get-ChildItem -Path "$env:ProgramFiles\dotnet\sdk\*\Roslyn\bincore\csc.dll" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
if(!$compiler){throw "Install a .NET SDK with Roslyn."}
& dotnet $compiler.FullName @flags @refs App.cs Notes.cs Cloud.cs Gallery.cs Gallery.Actions.cs Gallery.Navigation.cs Gallery.Search.cs Gallery.View.cs Gallery.Preview.cs Library.cs Library.Imaging.cs UiTasks.cs Connection.cs AiModels.cs EagleMcp.cs IntegrationSettings.cs Tests.cs
if($LASTEXITCODE){throw "Compiler failed"}
