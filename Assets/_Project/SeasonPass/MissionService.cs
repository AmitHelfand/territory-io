using System;
using System.Collections.Generic;
using UnityEngine;

namespace TerritoryIO.V2
{
    public enum MissionStatus { Active = 0, Completed = 1, Claimed = 2 }

    /// <summary>
    /// Daily missions (PRD DM-1..8): N a day from the mission types, a balanced mix of categories, targets
    /// that grow with the player level, progress from GameEventBus, Claim gives season points, daily reset
    /// at a fixed UTC hour (unclaimed completed missions are auto-claimed or lost, from config).
    /// </summary>
    public class MissionService
    {
        public event Action<MissionState> OnMissionProgress;
        public event Action<MissionState> OnMissionCompleted;
        public event Action<MissionState> OnMissionClaimed;
        public event Action OnMissionsRefreshed;

        private readonly SaveService save;
        private readonly TimeService time;
        private readonly MissionConfig cfg;
        private SaveData D => save.Data;

        public MissionService(SaveService save, TimeService time, MissionConfig cfg)
        {
            this.save = save; this.time = time; this.cfg = cfg;
            GameEventBus.OnOpponentKilled += k => { Add("KillOpponents", 1); Max("KillOpponentsInSingleLoop", k); };
            GameEventBus.OnLandCaptured += (pct, single) => { AddF("CaptureLand", pct); if (single) Max("CaptureLandInSingleLoop", Mathf.FloorToInt(pct)); };
            GameEventBus.OnLevelPassed += _ => Add("PassLevels", 1);
            GameEventBus.OnCornHarvested += n => Add("HarvestCorn", n);
            GameEventBus.OnCornSold += n => Add("SellCorn", n);
        }

        public IReadOnlyList<MissionState> Today => D.missions;
        public TimeSpan UntilReset => time.UntilNextReset(cfg.resetHourUtc);
        public bool RerollEnabled => cfg.rerollEnabled;
        public bool AllClaimed { get { foreach (var m in D.missions) if (m.state != (int)MissionStatus.Claimed) return false; return D.missions.Count > 0; } }
        public bool AnyClaimable => ClaimableCount > 0;
        public int ClaimableCount { get { int n = 0; foreach (var m in D.missions) if (m.state == (int)MissionStatus.Completed) n++; return n; } }

        /// <summary>Daily reset: handles the app being closed across one or more resets.</summary>
        public void Refresh()
        {
            int day = time.DayIndex(cfg.resetHourUtc);
            if (D.missionDay == day && D.missions.Count > 0) return;
            Reset(day);
        }

        private void Reset(int day, int salt = 0)
        {
            foreach (var m in D.missions)
                if (m.state == (int)MissionStatus.Completed && cfg.unclaimedAtReset == "autoclaim") Claim(m, true);
            D.missionDay = day;
            Generate(day, salt);
        }

        /// <summary>Debug: the daily reset now, by the same rules as at midnight, with other missions.</summary>
        public void ForceReset() => Reset(time.DayIndex(cfg.resetHourUtc), ++forced);
        private int forced;

        private int Target(MissionDef d)
        {
            int lvl = Svc.Progress != null ? Svc.Progress.PlayerLevel : 1;
            int t = Mathf.RoundToInt(d.baseTarget + d.targetPer10Levels * (lvl - 1) / 10f);
            return Mathf.Clamp(t, 1, Mathf.Max(1, d.maxTarget));
        }

        private void Generate(int day, int salt)
        {
            D.missions.Clear();
            var rng = new System.Random(day * 977 + salt * 131 + D.installId.GetHashCode());
            var pool = new List<MissionDef>(cfg.list);
            var usedCats = new HashSet<string>();
            int n = Mathf.Min(cfg.missionsPerDay, pool.Count);
            for (int i = 0; i < n; i++)
            {
                // balanced mix: prefer a category not used yet (PRD DM-2)
                var candidates = pool.FindAll(p => !usedCats.Contains(p.category));
                if (candidates.Count == 0) candidates = pool;
                var pick = PickWeighted(candidates, rng);
                pool.Remove(pick);
                usedCats.Add(pick.category);
                D.missions.Add(Make(pick, day, i));
            }
            save.MarkDirty();
            OnMissionsRefreshed?.Invoke();
        }

        private MissionState Make(MissionDef d, int day, int i)
        {
            int target = Target(d);
            return new MissionState
            {
                id = $"{day}_{i}_{d.type}", type = d.type, category = d.category,
                text = string.Format(d.text, target), target = target, reward = d.reward, state = (int)MissionStatus.Active,
            };
        }

        private static MissionDef PickWeighted(List<MissionDef> list, System.Random rng)
        {
            float total = 0; foreach (var m in list) total += Mathf.Max(0.01f, m.weight);
            float r = (float)rng.NextDouble() * total;
            foreach (var m in list) { r -= Mathf.Max(0.01f, m.weight); if (r <= 0) return m; }
            return list[list.Count - 1];
        }

        private void Add(string type, int n) => Change(type, m => m.progress += n);
        private void AddF(string type, float f) => Change(type, m => { m.exact += f; m.progress = Mathf.FloorToInt(m.exact); });
        private void Max(string type, int v) => Change(type, m => m.progress = Mathf.Max(m.progress, v));

        private void Change(string type, Action<MissionState> act)
        {
            foreach (var m in D.missions)
            {
                if (m.type != type || m.state != (int)MissionStatus.Active) continue;
                int before = m.progress;
                act(m);
                m.progress = Mathf.Min(m.progress, m.target);
                if (m.progress == before) continue;
                save.MarkDirty();
                Svc.Analytics.Log("mission_progress", "type", m.type, "progress", m.progress, "target", m.target);
                OnMissionProgress?.Invoke(m);
                if (m.progress >= m.target)
                {
                    m.state = (int)MissionStatus.Completed;
                    Svc.Analytics.Log("mission_completed", "type", m.type, "target", m.target);
                    Toast.Show("Mission done: " + m.text);
                    OnMissionCompleted?.Invoke(m);
                }
            }
        }

        /// <summary>The player saw this mission on the Season Pass screen (logged once per mission).</summary>
        public void MarkShown(MissionState m)
        {
            if (m.shown) return;
            m.shown = true;
            save.MarkDirty();
            Svc.Analytics.Log("mission_shown", "type", m.type, "target", m.target);
        }

        public bool Claim(MissionState m, bool auto = false)
        {
            if (m.state != (int)MissionStatus.Completed) return false;
            m.state = (int)MissionStatus.Claimed;
            save.MarkDirty();
            Svc.Season.AddPoints(m.reward, auto ? "mission_autoclaim" : "mission");
            Svc.Analytics.Log("mission_claimed", "type", m.type, "target", m.target, "auto", auto);
            OnMissionClaimed?.Invoke(m);
            return true;
        }

        /// <summary>Swaps a mission for another type after a rewarded ad (config flag, off by default).</summary>
        public void Reroll(MissionState m, Action<bool> done)
        {
            if (!cfg.rerollEnabled || m.state == (int)MissionStatus.Claimed) { done?.Invoke(false); return; }
            Svc.Ads.ShowRewarded("mission_reroll", ok =>
            {
                if (ok)
                {
                    var pool = cfg.list.FindAll(d => D.missions.TrueForAll(x => x.type != d.type));
                    if (pool.Count > 0)
                    {
                        var pick = pool[UnityEngine.Random.Range(0, pool.Count)];
                        int i = D.missions.IndexOf(m);
                        D.missions[i] = Make(pick, D.missionDay, i + 10);
                        save.MarkDirty();
                        OnMissionsRefreshed?.Invoke();
                    }
                }
                done?.Invoke(ok);
            });
        }

        public void DebugCompleteAll()
        {
            foreach (var m in D.missions)
                if (m.state == (int)MissionStatus.Active) { m.progress = m.target; m.state = (int)MissionStatus.Completed; OnMissionCompleted?.Invoke(m); }
            save.MarkDirty();
        }
    }
}
