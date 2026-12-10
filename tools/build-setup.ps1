# 构建「升级工具」安装包（WiX MSI）
#
# 背景：MotorStudioSetup\*.wxs 里的 <File Source="xxx.dll" /> 都是相对安装包工程目录的，
# 因此编译 MSI 前必须把主程序的发布输出铺到 MotorStudioSetup 根目录，编译完再清掉。
# 本脚本自动完成 发布 -> 铺文件 -> 编译 MSI -> 清理 -> 拷贝成品 的完整流程。
#
# 用法：
#   pwsh -File tools\build-setup.ps1                     # Debug 配置（Release 会触发 dotNET_Reactor，仓库无该工具）
#   pwsh -File tools\build-setup.ps1 -OutDir D:\dist     # 指定 MSI 输出目录
#
param(
    [string]$Configuration = 'Debug',
    [string]$Platform = 'x64',
    [string]$OutDir = ''
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$setupDir = Join-Path $repo 'MotorStudioSetup'
$publishDir = Join-Path $repo 'artifacts\publish'

if (-not $OutDir) { $OutDir = Join-Path $repo 'dist' }

# 安装包工程里原有的文件/文件夹，铺发布文件时不能删
$keep = @('Components', 'License', 'Localization', 'Resources', 'bin', 'obj',
          'Folders.wxs', 'Package.wxs', 'MotorStudioSetup.wixproj')

Write-Host "[1/4] 发布主程序 ($Configuration) -> $publishDir"
if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
dotnet publish (Join-Path $repo 'MotorStudio\MotorStudio.csproj') -c $Configuration -o $publishDir
if ($LASTEXITCODE -ne 0) { throw '发布失败' }

Write-Host '[2/4] 铺文件到安装包工程目录'
Copy-Item -Path (Join-Path $publishDir '*') -Destination $setupDir -Recurse -Force

try {
    Write-Host "[3/4] 编译 MSI ($Platform)"
    dotnet build (Join-Path $setupDir 'MotorStudioSetup.wixproj') -c $Configuration -p:Platform=$Platform
    if ($LASTEXITCODE -ne 0) { throw 'MSI 编译失败' }

    $msi = Get-ChildItem (Join-Path $setupDir "bin\$Platform\$Configuration") -Recurse -Filter '*.msi' |
           Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $msi) { throw '未找到生成的 MSI' }

    # ---- 产品身份校验：防止合并分支时 Package.wxs 被回退成主分支那套身份 ----
    # 一旦 UpgradeCode 退回 {13137703-...}，本产品就会被当成主分支 specialTool 的同一产品：
    # 机器上装了高版本 specialTool 后，装本产品会报“已安装xx的新版本”，必须先卸载对方。
    $expectUpgradeCode = '{D6AF61B4-A29F-4E09-9FF5-4ED395342FAD}'
    $expectProductName = '升级工具'

    $wi = New-Object -ComObject WindowsInstaller.Installer
    $db = $wi.GetType().InvokeMember('OpenDatabase', 'InvokeMethod', $null, $wi, @($msi.FullName, 0))
    $view = $db.GetType().InvokeMember('OpenView', 'InvokeMethod', $null, $db, @('SELECT Property, Value FROM Property'))
    $view.GetType().InvokeMember('Execute', 'InvokeMethod', $null, $view, $null)
    $props = @{}
    while ($true) {
        $rec = $view.GetType().InvokeMember('Fetch', 'InvokeMethod', $null, $view, $null)
        if ($null -eq $rec) { break }
        $k = [string]$rec.GetType().InvokeMember('StringData', 'GetProperty', $null, $rec, @(1))
        $val = [string]$rec.GetType().InvokeMember('StringData', 'GetProperty', $null, $rec, @(2))
        $props[$k] = $val
    }

    $actualCode = $props['UpgradeCode']
    $actualName = $props['ProductName']
    Write-Host "    身份校验: ProductName=$actualName  UpgradeCode=$actualCode  Version=$($props['ProductVersion'])"

    if (-not [string]::Equals($actualCode, $expectUpgradeCode, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "MSI 的 UpgradeCode 是 $actualCode，应为 $expectUpgradeCode —— MotorStudioSetup\Package.wxs 被改回主分支身份了，这样会与 specialTool 冲突"
    }
    if ($actualName -ne $expectProductName) {
        throw "MSI 的 ProductName 是 $actualName，应为 $expectProductName —— 检查 MotorStudioSetup\Package.wxs"
    }

    if (-not (Test-Path $OutDir)) { New-Item -ItemType Directory -Path $OutDir | Out-Null }
    $target = Join-Path $OutDir $msi.Name
    Copy-Item $msi.FullName $target -Force
    Write-Host "[4/4] 成品: $target ($([math]::Round($msi.Length / 1MB, 1)) MB)"
}
finally {
    Write-Host '清理铺进安装包工程的发布文件'
    Get-ChildItem $setupDir | Where-Object { $keep -notcontains $_.Name } |
        ForEach-Object { Remove-Item $_.FullName -Recurse -Force }
    if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
}
