$ErrorActionPreference = "Stop"

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "未找到 Windows 内置 C# 编译器: $csc"
}

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$out = Join-Path $root "ClickBind.exe"
$manifest = Join-Path $root "src\app.manifest"
$icon = Join-Path $root "src\app.ico"
$sources = @(
    (Join-Path $root "src\NativeMethods.cs"),
    (Join-Path $root "src\Models.cs"),
    (Join-Path $root "src\Overlays.cs"),
    (Join-Path $root "src\EditGroupForm.cs"),
    (Join-Path $root "src\EditBindingForm.cs"),
    (Join-Path $root "src\MainForm.cs"),
    (Join-Path $root "src\Program.cs")
)

& $csc `
    /nologo `
    /target:winexe `
    /platform:anycpu `
    /optimize+ `
    /codepage:65001 `
    /utf8output `
    "/win32manifest:$manifest" `
    "/win32icon:$icon" `
    "/out:$out" `
    /reference:System.dll `
    /reference:System.Drawing.dll `
    /reference:System.Windows.Forms.dll `
    $sources

if ($LASTEXITCODE -ne 0) {
    throw "编译失败，退出码: $LASTEXITCODE"
}

$sizeKB = [Math]::Round((Get-Item $out).Length / 1024, 1)
Write-Host "编译成功: $out ($sizeKB KB)"
