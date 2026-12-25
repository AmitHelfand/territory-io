using System;
using UnityEngine;
using UnityEngine.UI;

namespace TerritoryIO.V2
{
    // The Season Pass screen's reusable views (PRD Unity prompt: Season Pass). They only draw and pass taps on.

    /// <summary>One daily mission: what to do, progress (current/target), the reward, and CLAIM when it is done.</summary>
    public class MissionView : MonoBehaviour
    {
        public static MissionView Create(RectTransform holder, MissionState m, bool online, Action onClaim, Action onReroll)
        {
            float w = holder.sizeDelta.x, textW = w - 170 - 250;
            var state = (MissionStatus)m.state;
            var row = Ui.Box(holder, "Box", Ui.Center, Vector2.zero, holder.sizeDelta, state == MissionStatus.Claimed ? Theme.PaperGreen : Theme.Paper, 4f);
            bool farm = m.category == "farming";
            string icon = m.category == "combat" ? "skull" : m.category == "territory" ? "flag" : farm ? "crop_dot" : "star";
            Ui.Icon(row, Icons.Get(icon, farm ? Theme.Hex(Svc.Config.crops.Get("corn").color) : Theme.Info), new Vector2(0, 0.5f), new Vector2(26, 0), 116);
            var text = Ui.Ink(row, m.text, 38, new Vector2(0, 1), new Vector2(165, -20), new Vector2(textW, 100), TextAnchor.MiddleLeft, false);
            text.resizeTextForBestFit = true; text.resizeTextMinSize = Ui.MinText; text.resizeTextMaxSize = 38;
            var bar = Ui.Bar(row, new Vector2(0, 0), new Vector2(165, 32), new Vector2(textW, 48), Theme.Grass);
            Ui.SetBar(bar, (float)m.progress / Mathf.Max(1, m.target));
            Ui.Label(bar.parent, $"{m.progress}/{m.target}", 30, Theme.White, Ui.Center, Vector2.zero, new Vector2(300, 46));

            var corner = new Vector2(1, 0);
            Ui.RewardChip(row, new Reward("SeasonPoints", m.reward), new Vector2(1, 1), new Vector2(-40, -18), 68);
            if (state == MissionStatus.Completed)
            {
                var b = Ui.Button(row, "CLAIM", online ? ButtonStyle.Primary : ButtonStyle.Disabled, corner, new Vector2(-24, 20), new Vector2(220, 100), onClaim, 44);
                if (online) b.Root.gameObject.AddComponent<Wiggle>().Amount = 3f;
            }
            else if (state == MissionStatus.Claimed)
                Ui.Label(row, "DONE", 42, Theme.GrassDark, corner, new Vector2(-24, 24), new Vector2(220, 80), TextAnchor.MiddleCenter, false, false);
            else if (onReroll != null)
                Ui.Button(row, "Swap", ButtonStyle.Ad, corner, new Vector2(-24, 20), new Vector2(220, 96), onReroll, 36, "ad");
            return holder.gameObject.AddComponent<MissionView>();
        }
    }

    /// <summary>One reward of the pass: icon, amount, and its state (locked, waiting, CLAIM, DONE).</summary>
    public class RewardView : MonoBehaviour
    {
        /// <summary>The big box on the track. onClaim runs when a ready reward is tapped, onLocked when a locked gold one is.</summary>
        public static RewardView Create(RectTransform parent, int level, bool gold, Vector2 pos, bool online, Action onClaim, Action onLocked)
        {
            var S = Svc.Season;
            var def = S.LevelDef(level);
            var r = gold ? def.gold : def.free;
            bool claimed = S.Claimed(level, gold), can = S.CanClaim(level, gold), locked = gold && !S.GoldOwned;
            var box = Ui.Box(parent, (gold ? "Gold" : "Free") + level, Ui.Center, pos, new Vector2(184, 216), claimed ? Theme.PaperGreenDeep : locked ? Theme.Disabled : Back(gold), 4f);
            Ui.Icon(box, Icons.ForReward(r), Ui.Top, new Vector2(0, -14), 100);
            Ui.Ink(box, "x" + Fmt.Num(r.amount), 36, Ui.Top, new Vector2(0, -114), new Vector2(170, 46), TextAnchor.MiddleCenter, false);
            if (claimed) Ui.Label(box, "DONE", 34, Theme.GrassDark, Ui.Bottom, new Vector2(0, 8), new Vector2(170, 46), TextAnchor.MiddleCenter, false, false);
            else if (locked)
            {
                Ui.Icon(box, Icons.Get("lock", Theme.Wood), new Vector2(1, 1), new Vector2(-6, -6), 58);
                Ui.Tappable(box, onLocked);
            }
            else if (can)
            {
                var tag = Ui.Box(box, "Claim", Ui.Bottom, new Vector2(0, 8), new Vector2(160, 50), online ? Theme.Grass : Theme.Disabled, 4f, true);
                Ui.Label(tag, "CLAIM", 30, Theme.White, Ui.Center, Vector2.zero, new Vector2(156, 46));
                Ui.Tappable(box, onClaim);
                if (online) box.gameObject.AddComponent<Wiggle>().Amount = 2f;
            }
            return box.gameObject.AddComponent<RewardView>();
        }

        /// <summary>The small preview in the "next rewards" row.</summary>
        public static RewardView Small(RectTransform parent, Reward r, bool gold, Vector2 pos, float width)
        {
            var cell = Ui.Box(parent, gold ? "Gold" : "Free", Ui.Bottom, pos, new Vector2(width, 104), gold && !Svc.Season.GoldOwned ? Theme.Disabled : Back(gold), 3f, true);
            Ui.Icon(cell, Icons.ForReward(r), Ui.Top, new Vector2(0, -6), 58);
            Ui.Ink(cell, "x" + Fmt.Num(r.amount), 28, Ui.Bottom, new Vector2(0, 4), new Vector2(width - 4, 36), TextAnchor.MiddleCenter, false);
            if (gold && !Svc.Season.GoldOwned) Ui.Icon(cell, Icons.Get("lock", Theme.Wood), new Vector2(1, 1), new Vector2(4, 4), 40);
            return cell.gameObject.AddComponent<RewardView>();
        }

        private static Color Back(bool gold) => gold ? Theme.PaperGold : Theme.PaperGreen;
    }

    /// <summary>One level of the track (0 = the start sign): a badge on the progress line, the free reward above, the gold one below.</summary>
    public class LevelNodeView : MonoBehaviour
    {
        public const float Width = 200f, Gap = 16f, StartWidth = 130f;

        public static LevelNodeView Create(RectTransform content, int level, float height, bool online, Action<int, bool> onClaim, Action onLocked)
        {
            var S = Svc.Season;
            bool start = level == 0, reached = level <= S.Level, current = level == S.Level;
            float w = start ? StartWidth : Width, half = (w + Gap) * 0.5f;
            var col = Ui.Row(content, w, height, "Level" + level);

            // the line: the left half ends the way from the level before, the right half starts the way to the next one
            float toNext = S.Level >= S.LevelCount ? 0f : S.ProgressToNext(out _, out _);
            if (!start) Line(col, -half, half, reached ? 1f : level == S.Level + 1 ? Mathf.Clamp01(toNext * 2f - 1f) : 0f);
            if (level < S.LevelCount) Line(col, 0, half, level < S.Level ? 1f : current ? Mathf.Clamp01(toNext * 2f) : 0f);

            var badge = Ui.Box(col, current ? "Current" : "Badge", Ui.Center, Vector2.zero, current ? new Vector2(128, 96) : new Vector2(100, 72), current ? Theme.Wheat : reached ? Theme.Season : Theme.Disabled, current ? 6f : 4f, true);
            Ui.Label(badge, start ? "Start" : level.ToString(), start ? 34 : current ? 54 : 42, Theme.White, Ui.Center, Vector2.zero, new Vector2(128, 80));
            if (!start)
            {
                RewardView.Create(col, level, false, new Vector2(0, 172), online, () => onClaim(level, false), onLocked);
                RewardView.Create(col, level, true, new Vector2(0, -172), online, () => onClaim(level, true), onLocked);
            }
            return col.gameObject.AddComponent<LevelNodeView>();
        }

        private static void Line(RectTransform col, float x, float width, float fill)
        {
            for (int i = 0; i < 2; i++)
            {
                float w = i == 0 ? width : width * fill;
                if (w < 1f) continue;
                var img = Ui.Image(col, i == 0 ? "Line" : "LineFill", i == 0 ? Theme.WoodDark : Theme.Season, Icons.White);
                var rt = Ui.Rect(img.gameObject, col, Ui.Center, new Vector2(x, 0), new Vector2(w, i == 0 ? 26 : 16));
                rt.pivot = new Vector2(0, 0.5f);
                rt.anchoredPosition = new Vector2(x, 0);
            }
        }
    }
}
