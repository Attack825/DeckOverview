# api-dump.ps1 — 反射 dump STS2 程序集里某个类型的成员（只读元数据，不执行游戏代码）
# 用法:
#   ./api-dump.ps1 -Type CardModel                 # 精确名，公开成员
#   ./api-dump.ps1 -Type NCardGrid -Members M      # 只看方法（含签名）
#   ./api-dump.ps1 -Type NDeckViewScreen -NonPublic  # 连 private/internal 一起看
param(
  [Parameter(Mandatory=$true)][string]$Type,
  [string]$Assembly = "",
  [ValidateSet("P","M","F","All")][string]$Members = "All",
  [switch]$NonPublic,
  [switch]$Fuzzy
)
if (-not $Assembly) {
  $Assembly = "D:/steam/steamapps/common/Slay the Spire 2/data_sts2_windows_x86_64/sts2.dll"
}
if (-not (Test-Path $Assembly)) { throw "assembly not found: $Assembly" }

$bind = [System.Reflection.BindingFlags]"Public,Static,Instance,DeclaredOnly"
if ($NonPublic) { $bind = $bind -bor [System.Reflection.BindingFlags]"NonPublic" }

$asm = [System.Reflection.Assembly]::LoadFrom($Assembly)
$types = $asm.GetTypes() | Where-Object {
  if ($Fuzzy) { $_.Name -like "*$Type*" } else { $_.Name -eq $Type }
}
if (-not $types) { "no type named $Type"; exit 1 }

foreach ($t in $types) {
  "=== $($t.FullName) : $($t.BaseType) ==="
  if ($Members -in @("P","All")) {
    $t.GetProperties($bind) | Sort-Object Name | ForEach-Object { "  P $($_.PropertyType.Name) $($_.Name)" }
  }
  if ($Members -in @("M","All")) {
    $t.GetMethods($bind) | Where-Object { $_.Name -notlike "get_*" -and $_.Name -notlike "set_*" -and $_.Name -notlike "add_*" -and $_.Name -notlike "remove_*" } | Sort-Object Name | ForEach-Object {
      $ps = ($_.GetParameters() | ForEach-Object { "$($_.ParameterType.Name) $($_.Name)" }) -join ", "
      "  M $($_.ReturnType.Name) $($_.Name)($ps)"
    }
  }
  if ($Members -in @("F","All")) {
    $t.GetFields($bind) | Sort-Object Name | ForEach-Object { "  F $($_.FieldType.Name) $($_.Name)" }
  }
  ""
}
