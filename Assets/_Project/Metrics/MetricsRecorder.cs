using System;
using System.Collections.Generic;
using UnityEngine;

namespace TerritoryIO.V2
{
    /// <summary>PRD 8.1: one record per game (a revive is a flag, not a second game).</summary>
    [Serializable]
    public class GameSummary
    {
        /// <summary>Goes up when a number changes its meaning, so old records are not mixed with new ones.</summary>
        public const int CurrentFormat = 2;

        public int format = CurrentFormat;
        public string gameId, mode, buildVersion, profileId, feedbackVariant, abGroup, endedBy = "", deathCause = "", time;
        /// <summary>The difficulty values this game used: the profile keeps its id when its numbers change in the back office.</summary>
        public string tuning = "";
        public int level, tryNumber;
        public bool firstTry, reached100, won, simulation, abandoned;
        /// <summary>The level reached 100% by adding up several tries (PRD EX-15, the basic coins path).</summary>
        public bool accumulated100;
        public float shareEnd, bestShare, duration;
        // who and when (PRD FB-6: retention, replay rate, games per session)
        public string install = "", sessionId = "";
        public int gameInSession, dayNumber;
        public bool replay;
        // difficulty
        public float peakFreeDensity, shareAtPeakDensity, spawnDistance, roundTimer;
        public bool earlyDeath;
        public string earlyDeathCause = "";
        public int chases, chaseKills;
        public float exposedSeconds, chasesPerMinute, chaseKillShare;
        // death and revive
        public float landLost, landLostTiles, deathTime = -1f;
        public bool reviveOffered, reviveTaken, reviveDeclined;
        public string afterRevive = "";
        // excitement
        public int closeCalls, leadChanges, kills, loops, bigCaptures, events;
        public float closeCallsPerMinute, largestGain, largestGainTime, leadTime, eventsPerMinute, longestQuietGap;
        /// <summary>Lowest land and biggest gap to the leader while a rival led, before the player took the final lead (-1 = never behind).</summary>
        public float lowestShareBeforeFinalLead = -1f, largestGapBehind;
        public bool wonFromBehind;
    }

    /// <summary>
    /// Records the difficulty and excitement metrics of one game (PRD Difficulty and Excitement Metrics) and its
    /// event log. Writes both when the game ends; every few seconds it also keeps a draft, so a game cut off by
    /// closing the app still gets its record, marked as abandoned (PRD 11).
    /// </summary>
    public class MetricsRecorder
    {
        public readonly GameSummary S = new GameSummary();
        public readonly List<string> Log = new List<string>();
        public float Density, FreeDensity;
        public int EventCount => S.events;

        private readonly MetricsConfig cfg;
        private readonly float levelProgress;
        private float nextSecond, nextSample, nextDraft = 5f, lastEventTime, lastShare;
        private float lowestBehind = -1f, gapBehind;
        private bool subjectLeads, revivedOnce;
        private const float ChaseGrace = 1f; // a bot that reached the trail cuts it a moment after its chase ended
        private const int MaxLog = 3000;

        public MetricsRecorder(RoundSim sim)
        {
            cfg = sim.Cfg.metrics;
            var st = sim.Setup;
            S.gameId = Guid.NewGuid().ToString("N").Substring(0, 12);
            S.mode = st.Mode.ToString();
            S.level = st.Level; S.tryNumber = st.Try; S.firstTry = st.Try == 1;
            S.buildVersion = Application.version;
            S.profileId = st.Profile?.id ?? "";
            S.tuning = Tuning(st.Profile);
            S.abGroup = Svc.AbGroup;
            S.feedbackVariant = sim.Cfg.feedback.For(Svc.AbGroup).id;
            S.simulation = st.Simulation;
            S.replay = st.Replay;
            S.roundTimer = st.Profile?.roundSeconds ?? 0f;
            S.time = DateTime.UtcNow.ToString("u");
            levelProgress = st.LevelProgress;
            if (!S.simulation) MetricsStore.StartGame(S);
            if (sim.Me != null)
            {
                S.spawnDistance = sim.NearestRivalHead(sim.Me) / sim.Res;
                lastShare = sim.Share(sim.Me);
            }
            Add(0, $"game_start mode={S.mode} level={S.level} try={S.tryNumber}");
            Add(0, $"profile {S.profileId}: {S.tuning}");
            Add(0, $"spawn_distance {S.spawnDistance:0.0}");
        }

        /// <summary>The numbers of a difficulty profile in one short line.</summary>
        public static string Tuning(DifficultyProfile p) => p == null ? "" :
            FormattableString.Invariant($"{p.botCount} bots ({p.aggressivePercent:0}% aggressive) map {p.mapShape} {p.mapSize} aggr {p.aggression:0.##} speed {p.speedMultiplier:0.##} react {p.reactionDelay:0.##} see {p.visionRadius:0.#} greed {p.botGreed:0.#} spawn {p.minSpawnDistance:0.#} safe {p.protectedSeconds:0.#} calm {p.calmSeconds:0.#} timer {p.roundSeconds:0} revives {p.revivesPerGame}");

        private void Add(float t, string line)
        {
            if (Log.Count < MaxLog) Log.Add(FormattableString.Invariant($"{t,7:0.00}s  ") + line);
        }

        private void Event(float t)
        {
            S.events++;
            S.longestQuietGap = Mathf.Max(S.longestQuietGap, t - lastEventTime);
            lastEventTime = t;
        }

        public void Tick(RoundSim sim, float dt)
        {
            var me = sim.Me;
            if (me != null && me.Alive)
            {
                lastShare = sim.Share(me);
                if (me.Outside) S.exposedSeconds += dt;
                if (subjectLeads) S.leadTime += dt;
                else if (sim.Leader != null)
                {
                    lowestBehind = lowestBehind < 0f ? lastShare : Mathf.Min(lowestBehind, lastShare);
                    gapBehind = Mathf.Max(gapBehind, sim.Share(sim.Leader) - lastShare);
                }
            }
            if (!S.simulation && sim.Time >= nextDraft) { nextDraft = sim.Time + 5f; KeepDraft(sim); }

            // density is computed every second (PRD DF-1) and written to the log every few seconds (DF-2)
            if (sim.Time < nextSecond) return;
            nextSecond = sim.Time + 1f;
            int opp = 0;
            foreach (var p in sim.Players) if (p.Alive && me != null && !sim.SameTeam(p, me)) opp++;
            float units2 = sim.Res * sim.Res;
            Density = opp / Mathf.Max(1f, sim.Rules.InsideCount(sim) / units2);
            FreeDensity = opp / Mathf.Max(1f, sim.FreeCells / units2);
            if (FreeDensity > S.peakFreeDensity) { S.peakFreeDensity = FreeDensity; S.shareAtPeakDensity = lastShare; }
            if (sim.Time < nextSample) return;
            nextSample = sim.Time + Mathf.Max(1f, cfg.sampleSeconds);
            Add(sim.Time, $"sample density={Density:0.0000} free={FreeDensity:0.0000} share={lastShare:0.0}");
        }

        public void LoopClosed(RoundSim sim, SimPlayer p, float gain, float trailUnits, float nearestUnits, int kills)
        {
            if (!p.IsSubject) return;
            S.loops++;
            Add(sim.Time, $"loop_closed gain={gain:0.00} trail={trailUnits:0.0} nearest={nearestUnits:0.0} kills={kills}");
            if (gain > S.largestGain) { S.largestGain = gain; S.largestGainTime = sim.Time; }
            if (gain >= cfg.bigCaptureThreshold) S.bigCaptures++;
            // PRD EX-9: a capture and a close call are each an event, also when one loop is both
            if (gain >= cfg.minEventGain) Event(sim.Time);
            if (nearestUnits > cfg.closeCallRadius) return;
            S.closeCalls++;
            Add(sim.Time, $"close_call distance={nearestUnits:0.0} trail={trailUnits:0.0}");
            Event(sim.Time);
        }

        public void Kill(RoundSim sim, SimPlayer killer, SimPlayer victim, float gain, float victimTrail, bool tie)
        {
            Add(sim.Time, $"kill {killer.Name} > {victim.Name} in_loop={killer.KillsThisLoop} gain={gain:0.0} trail={victimTrail:0.0}{(tie ? " tie" : "")}");
            if (killer.IsSubject) { S.kills++; Event(sim.Time); }
            if (victim.IsSubject && killer.Bot != null && killer.Bot.LastChased == victim && sim.Time - killer.Bot.LastChaseTime <= ChaseGrace) S.chaseKills++;
        }

        public void Death(RoundSim sim, SimPlayer p, string cause, SimPlayer killer)
        {
            if (!p.IsSubject) return;
            S.deathCause = cause;
            S.deathTime = sim.Time;
            S.landLost += lastShare;
            S.landLostTiles += lastShare / 100f * sim.Grid.PlayableCount / (sim.Res * sim.Res);
            if (sim.Time <= cfg.earlyWindowSeconds && !S.earlyDeath) { S.earlyDeath = true; S.earlyDeathCause = cause; }
            if (revivedOnce) S.afterRevive = "death";
            Add(sim.Time, $"death cause={cause} land_lost={lastShare:0.0} by={(killer != null ? killer.Name : "-")}");
        }

        /// <summary>A bot turned towards the player's open trail (PRD DF-6).</summary>
        public void Chase(RoundSim sim, SimPlayer bot, SimPlayer target)
        {
            if (!target.IsSubject) return;
            S.chases++;
            Add(sim.Time, $"chase_started bot={bot.Name}");
        }

        /// <summary>The crown went to someone else. first = nobody had it yet, so it did not change hands.</summary>
        public void LeadChanged(RoundSim sim, SimPlayer top, bool first)
        {
            if (!first) S.leadChanges++;
            LeaderNow(sim);
            if (subjectLeads) { S.lowestShareBeforeFinalLead = lowestBehind; S.largestGapBehind = gapBehind; }
            Add(sim.Time, $"{(first ? "first_leader" : "lead_change")} leader={top.Name}");
        }

        /// <summary>The leader is out, or back, without the crown changing hands.</summary>
        public void LeaderNow(RoundSim sim) => subjectLeads = sim.Leader != null && sim.Me != null && sim.Leader.LandId == sim.Me.LandId;

        public void LeadTie(RoundSim sim) => Add(sim.Time, $"lead_tie leader={(sim.Leader != null ? sim.Leader.Name : "-")}");

        public void ReviveOffered(RoundSim sim) { S.reviveOffered = true; Add(sim.Time, "revive_offered"); }

        public void ReviveTaken(RoundSim sim, bool taken)
        {
            if (taken) { S.reviveTaken = true; revivedOnce = true; S.afterRevive = "playing"; }
            else S.reviveDeclined = true;
            Add(sim.Time, taken ? "revive_taken" : "revive_declined");
        }

        private void Totals(float duration)
        {
            S.duration = duration;
            float min = Mathf.Max(1f, duration) / 60f;
            S.closeCallsPerMinute = S.closeCalls / min;
            S.eventsPerMinute = S.events / min;
            S.chasesPerMinute = S.exposedSeconds > 0f ? S.chases / (Mathf.Max(1f, S.exposedSeconds) / 60f) : 0f; // while exposed (PRD DF-7)
            S.chaseKillShare = S.chases > 0 ? 100f * S.chaseKills / S.chases : 0f;
        }

        /// <summary>Keeps this game's record as if it stopped now. It is used only when the app closes before the game ends.</summary>
        public void KeepDraft(RoundSim sim)
        {
            if (S.simulation || sim.State == RoundSim.Phase.Ended) return;
            float quiet = S.longestQuietGap;
            string after = S.afterRevive;
            Totals(sim.Time);
            S.longestQuietGap = Mathf.Max(quiet, sim.Time - lastEventTime);
            S.endedBy = "app_closed"; S.abandoned = true;
            if (after == "playing") S.afterRevive = "app_closed";
            S.shareEnd = sim.Me != null && sim.Me.Alive ? lastShare : 0f;
            S.bestShare = sim.Me?.BestShare ?? 0f;
            MetricsStore.KeepDraft(S, Log);
            S.longestQuietGap = quiet; S.afterRevive = after; S.endedBy = ""; S.abandoned = false;
        }

        public void End(RoundSim sim, GameResult r)
        {
            Totals(r.Duration);
            S.endedBy = r.EndedBy; S.won = r.Won; S.reached100 = r.Reached100; S.abandoned = r.Abandoned;
            S.shareEnd = r.FinalShare; S.bestShare = r.BestShare;
            S.accumulated100 = r.Mode == RoundMode.Main && !r.Reached100 && levelProgress + r.BestShare >= 100f;
            S.longestQuietGap = Mathf.Max(S.longestQuietGap, r.Duration - lastEventTime);
            S.wonFromBehind = r.Won && subjectLeads && S.lowestShareBeforeFinalLead >= 0f && S.largestGapBehind >= cfg.comebackGap;
            if (S.afterRevive == "playing") S.afterRevive = r.Won ? "win" : r.EndedBy;
            r.GameId = S.gameId;
            Add(r.Duration, $"round_ended by={r.EndedBy} won={r.Won} share={r.FinalShare:0.0}");
            MetricsStore.Write(S, Log);
            if (S.simulation) return;
            Svc.Analytics.Log("round_ended", "mode", S.mode, "level", S.level, "by", S.endedBy, "share", Mathf.RoundToInt(S.shareEnd),
                "close_calls", S.closeCalls, "lead_changes", S.leadChanges, "largest_gain", S.largestGain.ToString("0.0"),
                "profile", S.profileId, "feedback", S.feedbackVariant);
            if (S.reached100 && S.firstTry && r.Mode == RoundMode.Main) Svc.Analytics.Log("first_try_100", "level", S.level);
        }
    }
}
