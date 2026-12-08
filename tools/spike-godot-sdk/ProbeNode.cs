using Godot;

namespace DeckOverview.Spike;

/// 探针 A：Node 子类覆写 _Ready/_Process —— 验证源生成器是否注册这些回调。
public partial class ProbeNode : Node
{
    public override void _Ready() => GD.Print("probe ready");
    public override void _Process(double delta) { }
}

/// 探针 B：Control 子类覆写 _GuiInput —— 验证输入回调是否也注册（本项目要靠它吞键）。
public partial class ProbeControl : Control
{
    public override void _GuiInput(InputEvent e) { }
    public override void _Draw() { }
}
