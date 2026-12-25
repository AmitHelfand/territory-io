using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace TerritoryIO.V2
{
    /// <summary>End of the track (PRD: "endless loop", design open). Only the hook exists.</summary>
    public interface IEndlessLoopStrategy
    {
        void OnLastLevelReached();
        Reward GetNextReward();
        float GetProgress();
        string Label { get; }
    }

    public class NoOpEndlessLoopStrategy : IEndlessLoopStrategy
    {
        public void OnLastLevelReached() { }
        public Reward GetNextReward() => null;
        public float GetProgress() => 0f;
        public string Label => "More coming soon";
    }

    /// <summary>
    /// The season pass (PRD Season Pass): season id and timer, season points (only from missions, only fill
    /// the bar, reset each season), pass level, free and gold tracks, gold pass owned, claimed flags.
    /// </summary>
    public class SeasonService
    {
        public event Action<int> OnSeasonCurrencyChanged;
        public event Action<int> OnLevelReached;
        public event Action OnGoldPassUnlocked;
        public event Action<int, bool> OnRewardClaimed; // level, gold
        public event Action<int> OnSeasonEnded;
        /// <summary>Rewards kept from the last season were collected or ran out.</summary>
        public event Action OnGraceChanged;

        public IEndlessLoopStrategy Endless = new NoOpEndlessLoopStrategy();

        private readonly SaveService save;
        private readonly TimeService time;
        private readonly SeasonConfig cfg;
        private SaveData D => save.Data;

        public SeasonService(SaveService save, TimeService time, SeasonConfig cfg)
        {
            this.save = save; this.time = time; this.cfg = cfg;
        }

        private long FirstStart
        {
            get
            {
                if (DateTime.TryParseExact(cfg.firstSeasonStart, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var d))
                    return TimeService.ToUnix(d);
                return 0;
            }
        }

        private long Length => (long)(Math.Max(0.01, cfg.seasonDays) * 86400);
        public int CurrentId => (int)Math.Floor((time.Now - FirstStart) / (double)Length);
        public DateTime EndsAt => TimeService.FromUnix(FirstStart + (CurrentId + 1L) * Length);
        public TimeSpan TimeLeft => EndsAt - time.UtcNow;
        public bool EndingSoon => TimeLeft.TotalHours <= cfg.endWarningHours;
        public string Name => cfg.seasonName;
        public string CurrencyName => cfg.currencyName;
        public int Points => D.seasonPoints;
        public bool GoldOwned => D.goldPassUntil > time.Now || (D.goldSeason >= 0 && D.goldSeason == CurrentId);
        public TimeSpan GoldLeft => TimeSpan.FromSeconds(Math.Max(0,
            Math.Max(D.goldPassUntil, D.goldSeason >= 0 && D.goldSeason == CurrentId ? TimeService.ToUnix(EndsAt) : 0) - time.Now));
        public enum AtEnd { Lost, Give, Grace }
        /// <summary>What happens to rewards that were not claimed when the season ends (back office).</summary>
        public AtEnd Unclaimed => cfg.unclaimedAtEnd == "give" ? AtEnd.Give : cfg.unclaimedAtEnd == "grace" && cfg.gracePeriodDays > 0 ? AtEnd.Grace : AtEnd.Lost;
        public bool AutoFree => cfg.autoClaimFree;
        public int LevelCount => cfg.levels.Count;

        /// <summary>Starts a new season when the old one is over (PRD: progress resets cleanly by season id).</summary>
        public void Refresh()
        {
            ExpireGrace();
            int id = CurrentId;
            if (D.seasonId == id) return;
            int ended = D.seasonId;
            if (ended >= 0)
            {
                // was the pass owned in the season that ended? (the app may have been closed for days since)
                bool gold = D.goldSeason == ended || D.goldPassUntil >= FirstStart + (ended + 1L) * Length;
                int level = Level, open = 0;
                for (int l = 1; l <= level; l++)
                {
                    if (!Claimed(l, false)) open += EndUnclaimed(l, false);
                    if (gold && !Claimed(l, true)) open += EndUnclaimed(l, true);
                }
                if (Unclaimed == AtEnd.Grace)
                {
                    D.graceUntil = FirstStart + (ended + 1L) * Length + (long)(cfg.gracePeriodDays * 86400); // from the season's real end, not from today
                    open += ExpireGrace();
                }
                Svc.Analytics.Log("season_ended", "level_reached", level, "gold", gold);
                if (D.seasonPoints > 0) { D.endedLevel = level; D.endedLost = open; }
            }
            D.seasonId = id;
            D.seasonPoints = 0;
            D.claimedFree.Clear();
            D.claimedGold.Clear();
            save.MarkDirty();
            if (ended >= 0) OnSeasonEnded?.Invoke(ended);
        }

        /// <summary>One unclaimed reward at the season end. Returns 1 when it is lost.</summary>
        private int EndUnclaimed(int level, bool gold)
        {
            if (Unclaimed == AtEnd.Lost) return 1;
            if (Unclaimed == AtEnd.Give) { Give(level, gold); return 0; }
            D.graceRewards.Add(gold ? LevelDef(level).gold : LevelDef(level).free);
            return 0;
        }

        // ------------------------------------------------------------------ grace period
        public int GraceCount => D.graceRewards.Count;
        public TimeSpan GraceLeft => TimeSpan.FromSeconds(Math.Max(0, D.graceUntil - time.Now));

        /// <summary>Collects the rewards kept from the last season. Returns how many.</summary>
        public int ClaimGrace()
        {
            ExpireGrace();
            int n = D.graceRewards.Count;
            if (n == 0) return 0;
            var list = new List<Reward>(D.graceRewards);
            D.graceRewards.Clear();
            foreach (var r in list)
            {
                Svc.Currency.Grant(r, "season_grace");
                Svc.Analytics.Log("reward_claimed", "track", "grace", "type", r.type, "amount", r.amount);
            }
            save.MarkDirty();
            OnGraceChanged?.Invoke();
            return n;
        }

        /// <summary>The grace period is over: what was not collected is lost. Returns how many.</summary>
        private int ExpireGrace()
        {
            int n = D.graceRewards.Count;
            if (n == 0 || time.Now < D.graceUntil) return 0;
            D.graceRewards.Clear();
            save.MarkDirty();
            Svc.Analytics.Log("season_grace_expired", "rewards", n);
            OnGraceChanged?.Invoke();
            return n;
        }

        /// <summary>Levels reached (0 = none yet).</summary>
        public int Level
        {
            get
            {
                int pts = D.seasonPoints, lvl = 0;
                foreach (var l in cfg.levels)
                {
                    if (pts < l.points) break;
                    pts -= l.points;
                    lvl++;
                }
                return lvl;
            }
        }

        /// <summary>Progress (0..1) toward the next level, and the points it still needs.</summary>
        public float ProgressToNext(out int have, out int need)
        {
            int pts = D.seasonPoints;
            foreach (var l in cfg.levels)
            {
                if (pts < l.points) { have = pts; need = l.points; return (float)pts / l.points; }
                pts -= l.points;
            }
            have = need = 0;
            return 1f;
        }

        public void AddPoints(int amount, string source)
        {
            if (amount <= 0) return;
            int before = Level;
            D.seasonPoints += amount;
            save.MarkDirty();
            Svc.Analytics.Log("season_currency_earned", "amount", amount, "source", source);
            OnSeasonCurrencyChanged?.Invoke(D.seasonPoints);
            int after = Level;
            var got = new List<string>();
            for (int l = before + 1; l <= after; l++)
            {
                Svc.Analytics.Log("level_reached", "level", l);
                if (cfg.autoClaimFree && Claim(l, false)) got.Add(LevelDef(l).free.ToString()); // PRD PB-6
                OnLevelReached?.Invoke(l);
            }
            if (after > before) Toast.Show($"Season level {after}!" + (got.Count > 0 ? " You got " + string.Join(" + ", got) : ""));
            if (after >= LevelCount && before < LevelCount) Endless.OnLastLevelReached();
        }

        public SeasonLevel LevelDef(int level) => level >= 1 && level <= cfg.levels.Count ? cfg.levels[level - 1] : null;

        public bool Claimed(int level, bool gold) => (gold ? D.claimedGold : D.claimedFree).Contains(level);
        public bool CanClaim(int level, bool gold) => level <= Level && !Claimed(level, gold) && (!gold || GoldOwned);

        public bool Claim(int level, bool gold)
        {
            if (!CanClaim(level, gold)) return false;
            Give(level, gold);
            return true;
        }

        private void Give(int level, bool gold)
        {
            var def = LevelDef(level);
            var r = gold ? def.gold : def.free;
            (gold ? D.claimedGold : D.claimedFree).Add(level);
            Svc.Currency.Grant(r, gold ? "season_gold" : "season_free");
            save.MarkDirty();
            Svc.Analytics.Log("reward_claimed", "track", gold ? "gold" : "free", "type", r.type, "amount", r.amount);
            OnRewardClaimed?.Invoke(level, gold);
        }

        public int ClaimAll()
        {
            int n = 0;
            for (int l = 1; l <= Level; l++)
            {
                if (Claim(l, false)) n++;
                if (Claim(l, true)) n++;
            }
            return n;
        }

        /// <summary>Gold rewards on levels already reached that are not claimed yet: what buying the pass opens at once (PRD PB-4).</summary>
        public int GoldWaiting
        {
            get
            {
                int n = 0;
                for (int l = 1; l <= Level; l++) if (!Claimed(l, true)) n++;
                return n;
            }
        }

        /// <summary>For the lobby's dot: a reward on the track, or one kept from the last season.</summary>
        public bool AnyClaimable => GraceCount > 0 || TrackClaimable;

        /// <summary>The number on the lobby's dot.</summary>
        public int ClaimableCount
        {
            get
            {
                int n = GraceCount;
                for (int l = 1; l <= Level; l++) n += (CanClaim(l, false) ? 1 : 0) + (CanClaim(l, true) ? 1 : 0);
                return n;
            }
        }

        public bool TrackClaimable
        {
            get
            {
                for (int l = 1; l <= Level; l++) if (CanClaim(l, false) || CanClaim(l, true)) return true;
                return false;
            }
        }

        /// <summary>After buying the gold pass: gold rewards unlock for all levels already reached (retroactive, PRD PB-4).</summary>
        public void UnlockGoldPass()
        {
            long until = Math.Max(time.Now, D.goldPassUntil) + (long)(cfg.goldPassDays * 86400);
            D.goldPassUntil = until;
            D.goldSeason = CurrentId;
            save.MarkDirty();
            Svc.Analytics.Log("gold_pass_purchased", "days", cfg.goldPassDays);
            OnGoldPassUnlocked?.Invoke();
        }

        public void DebugToggleGold()
        {
            bool own = !GoldOwned;
            D.goldPassUntil = own ? time.Now + (long)(cfg.goldPassDays * 86400) : 0;
            D.goldSeason = own ? CurrentId : -1;
            save.MarkDirty();
            OnGoldPassUnlocked?.Invoke();
        }

        public void DebugNextLevel()
        {
            ProgressToNext(out int have, out int need);
            AddPoints(need - have, "debug");
        }

        public void DebugJumpTo(int level)
        {
            level = Mathf.Min(level, LevelCount);
            if (level <= Level) return;
            int sum = 0;
            for (int l = 1; l <= level; l++) sum += LevelDef(l).points;
            AddPoints(sum - D.seasonPoints, "debug");
        }

        public void DebugEndSeason()
        {
            Svc.Time.DebugOffset += EndsAt - time.UtcNow + TimeSpan.FromSeconds(1);
            Refresh();
        }

        public string[] GoldBenefits => (cfg.goldBenefits ?? "").Split('|');
        public string GoldPrice => cfg.goldPassPrice;
        public string GoldProductId => cfg.goldPassProductId;
        public float GoldDays => cfg.goldPassDays;
    }
}
