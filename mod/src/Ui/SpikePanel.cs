using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.Fonts;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Capstones;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Runs;

namespace DeckOverview.Ui;

/// 标题栏：按住拖动面板。
public partial class DragHandle : Control
{
    public Control? Target;
    public Func<Vector2, Vector2>? Clamp;
    private bool _dragging;
    private Vector2 _grab;

    public override void _GuiInput(InputEvent e)
    {
        if (Target == null) return;
        if (e is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            _dragging = mb.Pressed;
            if (mb.Pressed) _grab = GetGlobalMousePosition() - Target.Position;
            AcceptEvent();
            return;
        }
        if (e is InputEventMouseMotion && _dragging)
        {
            Vector2 want = GetGlobalMousePosition() - _grab;
            Target.Position = Clamp != null ? Clamp(want) : want;
            AcceptEvent();
        }
    }
}

/// 右下角缩放柄：拖它改变面板尺寸，卡牌大小随宽度自适应。
public partial class ResizeGrip : Control
{
    public Control? Target;
    public Action<Vector2>? OnResized;
    private bool _dragging;
    private Vector2 _startMouse;
    private Vector2 _startSize;

    public override void _GuiInput(InputEvent e)
    {
        if (Target == null) return;
        if (e is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            _dragging = mb.Pressed;
            if (mb.Pressed) { _startMouse = GetGlobalMousePosition(); _startSize = Target.Size; }
            AcceptEvent();
            return;
        }
        if (e is InputEventMouseMotion && _dragging)
        {
            OnResized?.Invoke(_startSize + (GetGlobalMousePosition() - _startMouse));
            AcceptEvent();
        }
    }
}

/// 左侧浮动牌组面板：可拖动、可缩放、卡牌随面板自适应。
public partial class SpikePanel : Control
{
    private const int MinCols = 3;
    private const int MaxCols = 12;
    private const float Gap = 4f;
    private const float Pad = 10f;
    private const float HeaderH = 34f;
    private const float MinScale = 50f / 300f;   // 卡宽下限 50px
    private const float MaxScale = 80f / 300f;   // 卡宽上限 80px

    private int _frames;
    private Control? _panel;
    private ScrollContainer? _scroll;
    private Control? _cardsHost;
    private ResizeGrip? _grip;
    private Label? _title;
    private CardPile? _pile;
    private string _signature = "";
    private readonly List<NCard> _cards = new();
    private int _cols = MinCols;
    private float _panelW = 562f;
    private float _panelH = 727f;
    private int _shotPendingAt = -1;
    private int _shotsTaken;

    // 英雄让位：面板变宽时把本地玩家（单人）右移，避免被挡
    private bool _heroShift = true;
    private CheckBox? _heroToggle;
    private float _safeTop = 96f;   // 顶栏（含遗物行）下边缘，面板不能越过
    private Control? _allyContainer;
    private NCombatRoom? _allyRoom;
    private Vector2 _allyBase;
    private float _allyOffset;
    private string _cfgPath = "";

    public override void _Ready()
    {
        SpikeLog.Info(">>> _Ready CALLED");
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        LoadConfig();
        BuildShell();
    }

    public override void _Process(double delta)
    {
        _frames++;
        try
        {
            if (_frames % 30 == 0)
            {
                UpdateSafeTop();
                if (IsValid(_panel))
                {
                    Vector2 c = ClampPos(_panel!.Position);
                    if (c != _panel.Position) _panel.Position = c;
                }
            }
            if (_frames % 15 == 0) Sync();
            if (_frames % 5 == 0) ApplyHeroShift();
            if (_shotPendingAt > 0 && _frames >= _shotPendingAt)
            {
                _shotPendingAt = -1;
                _shotsTaken++;
                Shot("deck-" + _shotsTaken);
            }
            if (_frames % 300 == 0)
                SpikeLog.Info("tick f=" + _frames + " pos=" + (_panel?.Position.ToString() ?? "?") + " panel=" + _panel?.Size + " deck=" + _cards.Count + " cols=" + _cols + " scale=" + CardScale().ToString("F3") + " heroShift=" + _heroShift + " heroOffset=" + _allyOffset.ToString("F1"));
        }
        catch (Exception e) { SpikeLog.Info("frame: " + e.Message); }
    }

    private static bool IsValid(GodotObject? o) => o != null && GodotObject.IsInstanceValid(o);

    private static Player? Me()
    {
        try
        {
            RunState? run = RunManager.Instance?.DebugOnlyGetState();
            if (run?.Players is { Count: > 0 } players) return players[0];
        }
        catch { }
        return null;
    }

    private static Font? PickFont(bool bold)
    {
        try
        {
            string lang = LocManager.Instance?.Language ?? "zhs";
            if (lang == "zhs" || FontManager.NeedsFontSubstitution(lang))
                return FontManager.GetSubstituteFont("zhs", bold ? FontType.Bold : FontType.Regular);
        }
        catch { }
        return null;
    }

    private float ContentWidth() => _panelW - Pad * 2 - 16f;

    /// 卡宽上限 = 300 * MaxScale。到顶后再加宽面板就加列，而不是留白。
    private int ColsFor(float contentW)
    {
        float maxCell = NCard.defaultSize.X * MaxScale;
        for (int c = MinCols; c < MaxCols; c++)
        {
            float s = (contentW - (c - 1) * Gap) / (c * NCard.defaultSize.X);
            if (s <= MaxScale) return c;
        }
        return MaxCols;
    }

    private float CardScale()
    {
        float usable = ContentWidth() - (_cols - 1) * Gap;
        return Mathf.Clamp(usable / (_cols * NCard.defaultSize.X), MinScale, MaxScale);
    }

    private float CellW() => NCard.defaultSize.X * CardScale();
    private float CellH() => NCard.defaultSize.Y * CardScale();

    /// 面板位置约束：不越过顶栏（遗物那一行），不超出屏幕。
    private Vector2 ClampPos(Vector2 p)
    {
        if (!IsValid(_panel)) return p;
        Vector2 vp = GetViewportRect().Size;
        Vector2 sz = _panel!.Size;
        float maxY = Mathf.Max(_safeTop, vp.Y - 80f);
        return new Vector2(
            Mathf.Clamp(p.X, 0f, Mathf.Max(0f, vp.X - sz.X)),
            Mathf.Clamp(p.Y, _safeTop, maxY));
    }

    /// 量出左上角「顶栏 + 遗物行」实际占到的底边，作为面板可到达的最高位置。
    /// 三重测量取最大：TopBar 底边 / RelicInventory 及其子节点底边 / GlobalUi 子树里左上角控件的底边。
    private void UpdateSafeTop()
    {
        try
        {
            Vector2 vp = GetViewportRect().Size;
            float tbBottom = 0f, relicBottom = 0f, scanBottom = 0f;

            NGlobalUi? ui = NRun.Instance?.GlobalUi;
            NTopBar? tb = ui?.TopBar;
            if (tb != null && GodotObject.IsInstanceValid(tb))
            {
                Rect2 r = tb.GetGlobalRect();
                tbBottom = r.Position.Y + r.Size.Y;
            }

            NRelicInventory? relics = ui?.RelicInventory;
            if (relics != null && GodotObject.IsInstanceValid(relics))
            {
                Rect2 gr = relics.GetGlobalRect();
                relicBottom = Mathf.Max(relicBottom, gr.Position.Y + gr.Size.Y);
                foreach (Node ch in relics.GetChildren())
                {
                    if (ch is Control c && GodotObject.IsInstanceValid(c) && c.IsVisibleInTree())
                    {
                        Rect2 cr = c.GetGlobalRect();
                        if (cr.Size.Y > 4f && cr.Size.Y < vp.Y * 0.3f)
                            relicBottom = Mathf.Max(relicBottom, cr.Position.Y + cr.Size.Y);
                    }
                }
            }

            // 兜底：不依赖节点名字，扫 GlobalUi 子树里所有「小尺寸且贴着左上角」的可见控件
            if (ui != null && GodotObject.IsInstanceValid(ui))
            {
                var stack = new Stack<Node>();
                stack.Push(ui);
                int guard = 0;
                while (stack.Count > 0 && guard++ < 4000)
                {
                    Node n = stack.Pop();
                    if (n is Control c && GodotObject.IsInstanceValid(c) && c.IsVisibleInTree())
                    {
                        Rect2 r = c.GetGlobalRect();
                        if (r.Size.Y > 4f && r.Size.Y < vp.Y * 0.3f && r.Size.X < vp.X * 0.9f
                            && r.Position.Y < vp.Y * 0.25f && r.Position.X < vp.X * 0.5f)
                            scanBottom = Mathf.Max(scanBottom, r.Position.Y + r.Size.Y);
                    }
                    foreach (Node ch in n.GetChildren()) stack.Push(ch);
                }
            }

            float cand = Mathf.Max(tbBottom, Mathf.Max(relicBottom, scanBottom)) + 8f;
            if (cand < 40f || cand > vp.Y * 0.45f) return;   // 测量异常就不动

            if (Mathf.Abs(cand - _safeTop) > 1f)
            {
                _safeTop = cand;
                SpikeLog.Info("safeTop=" + _safeTop.ToString("F0")
                    + " tb=" + tbBottom.ToString("F0")
                    + " relic=" + relicBottom.ToString("F0")
                    + " scan=" + scanBottom.ToString("F0"));
            }
        }
        catch (Exception e) { SpikeLog.Info("safeTop err: " + e.Message); }
    }

    private void ApplyPanelSize(Vector2 want)
    {
        Vector2 vp = GetViewportRect().Size;
        // 最小宽度要能装下 MinCols 张 60px 的卡，否则缩到下限会挤出去
        float minW = MinCols * NCard.defaultSize.X * MinScale + (MinCols - 1) * Gap + Pad * 2 + 16f;
        want.X = Mathf.Clamp(want.X, minW, Math.Min(760f, vp.X * 0.5f));
        want.Y = Mathf.Clamp(want.Y, 140f, vp.Y * 0.9f);
        _panelW = want.X; _panelH = want.Y;
        if (IsValid(_panel))
        {
            _panel!.Size = new Vector2(_panelW, _panelH);
            _panel.Position = ClampPos(_panel.Position);
        }
        if (IsValid(_grip))
        {
            _grip!.Position = new Vector2(_panelW - 18f, _panelH - 18f);
            _grip!.Size = new Vector2(16f, 16f);
        }
        RelayoutCards();
    }

    private void BuildShell()
    {
        try
        {
            var panel = new Control { Name = "DeckPanel", MouseFilter = MouseFilterEnum.Ignore };
            panel.SetAnchorsPreset(LayoutPreset.TopLeft);
            panel.Position = new Vector2(16, 96);
            panel.Size = new Vector2(_panelW, _panelH);
            AddChild(panel);
            _panel = panel;

            var frame = new PanelContainer { Name = "Frame", MouseFilter = MouseFilterEnum.Stop };
            var box = new StyleBoxFlat
            {
                BgColor = new Color(0.055f, 0.065f, 0.085f, 0.95f),
                BorderColor = new Color(0.80f, 0.66f, 0.38f, 0.95f),
                ShadowColor = new Color(0f, 0f, 0f, 0.55f),
                ShadowSize = 8,
            };
            box.SetBorderWidthAll(2);
            box.SetCornerRadiusAll(10);
            box.SetContentMarginAll(8);
            frame.AddThemeStyleboxOverride("panel", box);
            panel.AddChild(frame);
            frame.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

            var col = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            col.AddThemeConstantOverride("separation", 6);
            frame.AddChild(col);

            var handle = new DragHandle { MouseFilter = MouseFilterEnum.Stop, CustomMinimumSize = new Vector2(0, HeaderH), Target = panel, Clamp = ClampPos, Name = "DragHandle" };
            col.AddChild(handle);
            var header = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            header.AddThemeConstantOverride("separation", 8);
            header.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            handle.AddChild(header);

            _title = new Label { Text = "牌组", MouseFilter = MouseFilterEnum.Ignore };
            Font? bold = PickFont(true);
            if (bold != null) _title.AddThemeFontOverride("font", bold);
            _title.AddThemeFontSizeOverride("font_size", 22);
            _title.AddThemeColorOverride("font_color", new Color(0.95f, 0.88f, 0.72f));
            header.AddChild(_title);

            var spacer = new Control { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            header.AddChild(spacer);

            _heroToggle = new CheckBox
            {
                Text = "让位",
                ButtonPressed = _heroShift,
                MouseFilter = MouseFilterEnum.Stop,
                TooltipText = "面板变宽时把英雄向右移，避免挡住（仅单人）",
            };
            _heroToggle.AddThemeFontSizeOverride("font_size", 13);
            _heroToggle.Toggled += on =>
            {
                _heroShift = on;
                if (!on) RestoreHero();
                SaveConfig();
                SpikeLog.Info("hero-shift toggled: " + on);
            };
            header.AddChild(_heroToggle);

            var line = new ColorRect { Color = new Color(0.80f, 0.66f, 0.38f, 0.5f), CustomMinimumSize = new Vector2(0, 1), MouseFilter = MouseFilterEnum.Ignore };
            col.AddChild(line);

            _scroll = new ScrollContainer
            {
                Name = "Scroll",
                MouseFilter = MouseFilterEnum.Stop,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            };
            col.AddChild(_scroll);

            _cardsHost = new Control { Name = "CardsHost", MouseFilter = MouseFilterEnum.Stop };
            _scroll.AddChild(_cardsHost);

            // 缩放热区：透明、不画任何东西，避免角落出现突兀色块
            var grip = new ResizeGrip { MouseFilter = MouseFilterEnum.Stop, Target = panel, OnResized = v => ApplyPanelSize(v) };
            panel.AddChild(grip);
            _grip = grip;

            UpdateSafeTop();
            panel.Position = ClampPos(new Vector2(16f, _safeTop));
            ApplyPanelSize(new Vector2(_panelW, _panelH));
            panel.Position = ClampPos(panel.Position);
            SpikeLog.Info("shell built panel=" + panel.Position + " " + panel.Size);
        }
        catch (Exception e)
        {
            SpikeLog.Info("BuildShell failed: " + e);
        }
    }

    private void Sync()
    {
        if (!IsValid(_panel)) return;
        bool inCapstone = NCapstoneContainer.Instance?.InUse == true;
        bool mapOpen = NMapScreen.Instance?.IsOpen == true;   // 展开地图时让位，避免挡住地图选择
        CardPile? pile = Me()?.Deck;
        bool shouldShow = pile != null && !inCapstone && !mapOpen;
        _panel!.Visible = shouldShow;
        if (!shouldShow) { _pile = null; return; }

        if (!ReferenceEquals(pile, _pile))
        {
            Detach();
            _pile = pile;
            _pile!.ContentsChanged += MarkDirty;
            _signature = "";
        }

        if (_signature == SignatureFor(_pile)) return;
        RebuildCards(_pile!);
    }

    private void MarkDirty() => _signature = "";

    private void Detach()
    {
        if (_pile != null) _pile.ContentsChanged -= MarkDirty;
        _pile = null;
    }

    private static string SignatureFor(CardPile? pile)
    {
        if (pile == null) return "";
        IReadOnlyList<CardModel> cards = pile.Cards;
        if (cards.Count == 0) return "0";
        return cards.Count + "|" + cards[0].Title + "|" + cards[cards.Count - 1].Title;
    }

    private void RebuildCards(CardPile pile)
    {
        try
        {
            _signature = SignatureFor(pile);
            Control host = _cardsHost!;
            while (host.GetChildCount() > 0)
            {
                Node child = host.GetChild(0);
                host.RemoveChild(child);
                child.QueueFree();
            }
            _cards.Clear();

            List<CardModel> cards = pile.Cards.ToList();
            if (_title != null) _title.Text = "牌组 " + cards.Count;

            foreach (CardModel card in cards)
            {
                try
                {
                    NCard? node = NCard.Create(card, ModelVisibility.Visible);
                    if (node == null) continue;
                    node.MouseFilter = MouseFilterEnum.Ignore;
                    node.PivotOffset = Vector2.Zero;
                    host.AddChild(node);
                    node.UpdateVisuals(PileType.Deck, CardPreviewMode.Normal);
                    _cards.Add(node);
                }
                catch (Exception e) { SpikeLog.Info("card fail: " + e.Message); }
            }

            RelayoutCards();
            if (_shotsTaken < 3) _shotPendingAt = _frames + 45;
            SpikeLog.Info("rebuild deck=" + cards.Count + " rendered=" + _cards.Count + " scale=" + CardScale().ToString("F3"));
        }
        catch (Exception e) { SpikeLog.Info("rebuild failed: " + e); }
    }

    private void RelayoutCards()
    {
        if (!IsValid(_cardsHost)) return;
        _cols = ColsFor(ContentWidth());
        float scale = CardScale();
        float cw = CellW();
        float ch = CellH();
        int rows = Math.Max(1, (int)Math.Ceiling(_cards.Count / (double)_cols));

        _cardsHost!.CustomMinimumSize = new Vector2(ContentWidth(), rows * (ch + Gap));
        if (IsValid(_scroll))
            _scroll!.CustomMinimumSize = new Vector2(0, Math.Min(rows * (ch + Gap), Math.Max(60f, _panelH - HeaderH - Pad * 2 - 12)));

        float contentW = ContentWidth();
        for (int i = 0; i < _cards.Count; i++)
        {
            NCard c = _cards[i];
            if (!GodotObject.IsInstanceValid(c)) continue;
            int col = i % _cols, row = i / _cols;
            // 每行按本行实际卡数居中：最后一行不满时不会偏左
            int inRow = Math.Min(_cols, _cards.Count - row * _cols);
            float rowW = inRow * cw + (inRow - 1) * Gap;
            float startX = Mathf.Max(0f, (contentW - rowW) * 0.5f);
            c.Scale = new Vector2(scale, scale);
            c.Position = new Vector2(startX + col * (cw + Gap) + cw * 0.5f, row * (ch + Gap) + ch * 0.5f);
        }
    }

    // ---------------- 英雄让位 ----------------

    /// 移动 NCombatRoom 的 AllyContainer（英雄+宠物+血条的整体容器），
    /// 而不是每帧改 NCreature 坐标——后者会被游戏的动画/布阵覆盖，表现为持续闪烁。
    private void ApplyHeroShift()
    {
        try
        {
            if (!_heroShift || !IsValid(_panel) || !_panel!.Visible) { RestoreHero(); return; }

            RunState? run = RunManager.Instance?.DebugOnlyGetState();
            if (run == null || run.Players.Count != 1) { RestoreHero(); return; }   // 只支持单人

            NCombatRoom? room = NCombatRoom.Instance;
            if (room == null) { RestoreHero(); return; }

            if (!ReferenceEquals(room, _allyRoom) || !IsValid(_allyContainer))
            {
                _allyRoom = room;
                _allyContainer = room.GetNodeOrNull<Control>("%AllyContainer");
                _allyOffset = 0f;
                _allyBase = _allyContainer != null ? _allyContainer.Position : Vector2.Zero;
                if (_allyContainer != null) SpikeLog.Info("hero-shift: bound AllyContainer base=" + _allyBase);
            }
            if (_allyContainer == null) return;

            NCreature? hero = null;
            foreach (NCreature c in room.CreatureNodes)
            {
                if (c.Entity != null && c.Entity.IsPlayer && LocalContext.IsMe(c.Entity)) { hero = c; break; }
            }
            if (hero == null) return;

            float heroLeft = hero.GlobalPosition.X - HeroHalfWidth(hero);
            float panelRight = _panel!.GlobalPosition.X + _panel.Size.X;
            float want = Mathf.Max(0f, _allyOffset + (panelRight + 12f - heroLeft));

            if (Mathf.Abs(want - _allyOffset) > 0.5f)
            {
                _allyOffset = want;
                _allyContainer.Position = new Vector2(_allyBase.X + _allyOffset, _allyBase.Y);
                SpikeLog.Info("hero-shift: offset=" + _allyOffset.ToString("F1"));
            }
        }
        catch (Exception e) { SpikeLog.Info("hero shift: " + e.Message); }
    }

    private static float HeroHalfWidth(NCreature hero)
    {
        try
        {
            if (hero.Visuals != null && hero.Visuals.Bounds != null)
                return Mathf.Abs(hero.Visuals.Bounds.GetGlobalRect().Size.X) * 0.5f;
        }
        catch { }
        return 60f;
    }

    private void RestoreHero()
    {
        try
        {
            if (IsValid(_allyContainer) && Mathf.Abs(_allyOffset) > 0.5f)
            {
                _allyContainer!.Position = _allyBase;
                SpikeLog.Info("hero-shift: restored");
            }
        }
        catch { }
        _allyOffset = 0f;
        _allyContainer = null;
        _allyRoom = null;
    }
    private void LoadConfig()
    {
        try
        {
            _cfgPath = ProjectSettings.GlobalizePath("user://mod_configs/DeckOverview/config.json");
            if (!System.IO.File.Exists(_cfgPath)) return;
            string txt = System.IO.File.ReadAllText(_cfgPath);
            _heroShift = txt.Contains("\"heroShift\": true") || txt.Contains("\"heroShift\":true");
        }
        catch { }
    }

    private void SaveConfig()
    {
        try
        {
            if (_cfgPath.Length == 0) _cfgPath = ProjectSettings.GlobalizePath("user://mod_configs/DeckOverview/config.json");
            string dir = System.IO.Path.GetDirectoryName(_cfgPath) ?? "";
            if (dir.Length > 0) System.IO.Directory.CreateDirectory(dir);
            System.IO.File.WriteAllText(_cfgPath, "{\n  \"heroShift\": " + (_heroShift ? "true" : "false") + "\n}\n");
        }
        catch (Exception e) { SpikeLog.Info("save config: " + e.Message); }
    }

    private void Shot(string name)
    {
        try
        {
            Image? img = GetViewport().GetTexture().GetImage();
            if (img == null) { SpikeLog.Info("shot: image NULL"); return; }
            string path = ProjectSettings.GlobalizePath("user://deckoverview-" + name + ".png");
            Error err = img.SavePng(path);
            SpikeLog.Info("shot " + name + ": err=" + err + " deck=" + _cards.Count + " scale=" + CardScale().ToString("F3"));
        }
        catch (Exception e) { SpikeLog.Info("shot failed: " + e); }
    }

    public override void _ExitTree() => Detach();
}
