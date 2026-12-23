using Godot;
using System.Collections.Generic;
using SurvivorGame.Combat;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Schaden je Fähigkeit, eine Spalte pro Spieler (Pausenmenü und End-Bildschirm):
    /// Name, Anteil am eigenen Gesamtschaden als Balken, Summe.
    /// </summary>
    public partial class DamageSummary : HBoxContainer
    {
        private const int   MaxRows     = 8;
        private const float ColumnWidth = 250f;

        public DamageSummary()
        {
            Alignment   = AlignmentMode.Center;
            MouseFilter = MouseFilterEnum.Ignore;
            AddThemeConstantOverride("separation", 18);
        }

        public void Refresh()
        {
            foreach (Node c in GetChildren()) { RemoveChild(c); c.QueueFree(); }
            var players = new List<Player>();
            foreach (Node n in GetTree().GetNodesInGroup("player"))
                if (n is Player p && IsInstanceValid(p)) players.Add(p);
            players.Sort((a, b) => a.PlayerIndex.CompareTo(b.PlayerIndex));
            foreach (var p in players) AddChild(Column(p, players.Count > 1));
        }

        private static Control Column(Player p, bool coop)
        {
            var stats = p.Damage;
            var frame = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkBegin };
            frame.AddThemeStyleboxOverride("panel", MenuStyle.HudBox(p.PlayerColor));
            var box = new VBoxContainer { CustomMinimumSize = new Vector2(ColumnWidth, 0), MouseFilter = MouseFilterEnum.Ignore };
            box.AddThemeConstantOverride("separation", 4);
            frame.AddChild(box);

            box.AddChild(Row($"{(coop ? $"P{p.PlayerIndex + 1}  " : "")}Schaden", Short(stats.Total), 14, p.PlayerColor));

            var rows = stats.Sorted();
            if (rows.Count == 0) box.AddChild(Row("Noch kein Schaden", "", 12, new Color(MenuStyle.TextNormal, 0.6f)));
            for (int i = 0; i < rows.Count && i < MaxRows; i++)
            {
                var (source, amount) = rows[i];
                float share = amount / stats.Total;
                box.AddChild(Row(source, $"{Short(amount)}  ·  {share * 100f:0} %", 12, MenuStyle.TextNormal));
                var bar = new ProgressBar
                {
                    MaxValue = rows[0].Amount, Value = amount, Step = 0, ShowPercentage = false,
                    CustomMinimumSize = new Vector2(0, 4), MouseFilter = MouseFilterEnum.Ignore,
                };
                bar.AddThemeStyleboxOverride("fill", MenuStyle.BarFill(p.PlayerColor));
                box.AddChild(bar);
            }
            return frame;
        }

        private static Control Row(string left, string right, int size, Color color)
        {
            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            var a = new Label { Text = left, SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true, MouseFilter = MouseFilterEnum.Ignore };
            var b = new Label { Text = right, MouseFilter = MouseFilterEnum.Ignore };
            foreach (var l in new[] { a, b }) { MenuStyle.StyleOutlined(l, size, color); row.AddChild(l); }
            return row;
        }

        /// <summary>1234 → „1,2 Tsd.“, 2500000 → „2,5 Mio.“</summary>
        private static string Short(float v)
        {
            var de = System.Globalization.CultureInfo.GetCultureInfo("de-DE");
            if (v >= 1_000_000f) return (v / 1_000_000f).ToString("0.0", de) + " Mio.";
            if (v >= 10_000f)    return (v / 1_000f).ToString("0.0", de) + " Tsd.";
            return Mathf.RoundToInt(v).ToString();
        }
    }
}
