using System;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Nodes;

namespace DeckOverview;

[ModInitializer("Init")]
public static class Entry
{
    public const string ModId = "DeckOverview";

    public static void Init()
    {
        SpikeLog.Open();
        SpikeLog.Info("Init: entered (mod loaded)");
        try
        {
            // 场景树还没准备好，必须延后
            Callable.From(() => { _ = StartAsync(); }).CallDeferred();
        }
        catch (Exception e)
        {
            SpikeLog.Info("Init failed: " + e);
        }
    }

    private static async Task StartAsync()
    {
        try
        {
            SceneTree? tree = Engine.GetMainLoop() as SceneTree;
            if (tree == null)
            {
                SpikeLog.Info("Start: SceneTree null");
                return;
            }

            for (int i = 0; NGame.Instance == null && i < 600; i++)
                await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

            NGame? game = NGame.Instance;
            SpikeLog.Info("Start: NGame " + (game == null ? "NULL" : "ok"));
            if (game == null) return;

            await game.GameStartupComplete;
            SpikeLog.Info("Start: GameStartupComplete");

            CanvasLayer layer = new() { Layer = 90, Name = "DeckOverviewSpikeLayer" };
            tree.Root.AddChild(layer);
            layer.AddChild(new Ui.SpikePanel());
            SpikeLog.Info("Start: SpikePanel added to CanvasLayer");

            tree.Root.TreeExiting += () => SpikeLog.Info("TreeExiting");
        }
        catch (Exception e)
        {
            SpikeLog.Info("Start failed: " + e);
        }
    }
}
