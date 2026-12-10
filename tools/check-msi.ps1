# 查看任意 MSI 的产品身份（ProductName / ProductVersion / UpgradeCode / ProductCode）
#
# 用途：装包报“已安装xx的新版本”“另一个版本已安装”时，先确认这个 MSI 的 UpgradeCode
# 是不是本产品自己的 {D6AF61B4-A29F-4E09-9FF5-4ED395342FAD}。
# 如果显示 {13137703-0C7A-4E10-B404-C9934FD9C6C4}，说明包是按主分支那套身份打出来的，
# 机器上装了更高版本的 specialTool 就会拦着不让装。
#
# 用法：pwsh -File tools\check-msi.ps1 -MsiPath .\dist\升级工具.msi

param(
    [Parameter(Mandatory = $true)]
    [string]$MsiPath
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path -LiteralPath $MsiPath)) { throw "找不到文件：$MsiPath" }
$full = (Resolve-Path -LiteralPath $MsiPath).Path

$wi = New-Object -ComObject WindowsInstaller.Installer
$db = $wi.GetType().InvokeMember('OpenDatabase', 'InvokeMethod', $null, $wi, @($full, 0))
$view = $db.GetType().InvokeMember('OpenView', 'InvokeMethod', $null, $db, @('SELECT Property, Value FROM Property'))
$view.GetType().InvokeMember('Execute', 'InvokeMethod', $null, $view, $null)

$props = @{}
while ($true) {
    $rec = $view.GetType().InvokeMember('Fetch', 'InvokeMethod', $null, $view, $null)
    if ($null -eq $rec) { break }
    $k = [string]$rec.GetType().InvokeMember('StringData', 'GetProperty', $null, $rec, @(1))
    $v = [string]$rec.GetType().InvokeMember('StringData', 'GetProperty', $null, $rec, @(2))
    $props[$k] = $v
}

foreach ($k in @('ProductName', 'ProductVersion', 'Manufacturer', 'UpgradeCode', 'ProductCode')) {
    '{0,-14}: {1}' -f $k, $props[$k]
}

$expected = '{D6AF61B4-A29F-4E09-9FF5-4ED395342FAD}'
if ([string]::Equals($props['UpgradeCode'], $expected, [System.StringComparison]::OrdinalIgnoreCase)) {
    '结论          : 身份正确，可与主分支 specialTool 并存安装'
} else {
    "结论          : UpgradeCode 不是本产品自己的 $expected —— 会被主分支高版本 specialTool 拦装"
}
