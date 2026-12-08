# Spike：Godot.NET.Sdk 能不能用？（2026-12-08，已跑通）

这个目录是**证据**，不是正式代码。结论已回写 `AGENTS.md` §2.2 / §4 / §5。

## 结论（4 条，全部实测）

1. **`Godot.NET.Sdk/4.5.1` 的源生成器确实会跑**：编译产物里能看到为 `ProbeNode`（Node 子类）生成的
   `MethodName.@_Ready` / `MethodName.@_Process`，以及为 `ProbeControl`（Control 子类）生成的 `@_GuiInput` / `@_Draw` 的
   `GetGodotMethodList` + `InvokeGodotClassMethod` 注册代码（`generated/Godot.SourceGenerators/*`）。
   → 之前「单 DLL 不能子类化 Node」只适用于 `Microsoft.NET.Sdk`，**换 SDK 即可解除**。
2. **不需要 `project.godot`，也不需要编辑器**：直接 `dotnet build` 就能出 dll，输出在 `.godot/mono/temp/bin/<Config>/`。
3. **可以直接引用游戏程序集并用真实 API 编译**：`NCard.Create(card, ModelVisibility.Visible)`、`NCardGrid.SetCards(...)`、
   `RunManager.Instance.DebugOnlyGetState()`、`player.Deck.Cards` 都编译通过。
4. **`CardModel.CanonicalEnergyCost` 是 internal，编译不过**（XML 文档里有它，但不代表可访问）；公开替代是
   `card.EnergyCost.Canonical`（基础费用）/ `card.EnergyCost.GetResolved()`（当前费用）。

## 复现

```powershell
# ⚠️ 必须清掉这个环境变量，否则任何 dotnet restore 都失败
Remove-Item env:MSBuildExtensionsPath -ErrorAction SilentlyContinue
cd tools/spike-godot-sdk
dotnet build -c Debug
Get-ChildItem -Recurse generated -Filter *.cs | Select-String "MethodName.@_" | Select-Object -First 10
```

## 还没验证（→ Spike 0）

生成器把回调**注册进元数据**是一回事，**游戏引擎运行期真的会调用**是另一回事——
Godot 的 C# 脚本还需要在引擎侧登记（RitsuLib 的 `EnsureGodotScriptsRegistered` 就是干这个的）。
所以还要在游戏里跑一次：`new ProbeControl()` 挂进 `CanvasLayer`，看 `_Ready` / `_Process` 有没有被调用、日志有没有打印。
这一步没过之前，**不要**在 `mod/src` 里大量写子类。

## 本目录内容

| 文件 | 作用 |
|---|---|
| `SpikeGodot.csproj` | `Godot.NET.Sdk/4.5.1` + 引用游戏 dll + 打开生成文件落盘 |
| `ProbeNode.cs` | `Node`/`Control` 子类探针（`_Ready`/`_Process`/`_GuiInput`/`_Draw`） |
| `ProbeGameApi.cs` | 真实游戏 API 编译探针（牌组、卡字段、卡面对象池） |
| `generated/` | 生成器产物（`.gitignore` 忽略，但结论见上） |
