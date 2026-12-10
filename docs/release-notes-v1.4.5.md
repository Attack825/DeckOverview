# v1.4.5 — 修复仍然遮挡遗物

v1.4.4 里用 `NRelicInventory.GetBottomOfInventory()` 算安全上界是错的。

## 原因

反编译确认它返回的是**布局坐标系里的值**：

```csharp
return GetDefaultPosition() + (float)lineCount * (y + num) * Vector2.Down;
```

这是「容器自身默认位置 + 行数偏移」，不是屏幕坐标。直接拿它的 `.Y` 当屏幕 Y 比较，
算出来的上界偏小，所以面板仍会压在遗物上。

## 修法

改用**全局矩形**：

- `relicInventory.GetGlobalRect()` 的底边
- 以及每个遗物图标 `GetGlobalRect()` 的底边
- 取两者最大者 + 8px，再与顶栏底边取 max

同时新增日志 `safeTop=.. relicBottom=.. panel=..`，只有测量值变化时才打，便于核对。

兼容 v0.114.0。
