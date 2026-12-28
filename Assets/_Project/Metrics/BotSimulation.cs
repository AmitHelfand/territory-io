using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TerritoryIO.V2
{
    /// <summary>
    /// Bot simulation mode (PRD 10): plays many games with bots only on the chosen difficulty profiles and writes
    /// their records to metrics/simulation_games.csv (tagged, never mixed with the player's games).
    /// Runs a few games per frame so the app doesn't freeze.
    /// </summary>
    public static class BotSimulation
    {
        public static bool Running { get; private set; }

        /// <summary>
        /// The bot that stands in for the player. It plays the same way in every step, so the difference between
        /// two steps comes from the difficulty profile and not from the stand-in.
        /// </summary>
        public static readonly DifficultyProfile Player = new DifficultyProfile
        {
            id = "player", aggression = 0.15f, reactionDelay = 0.2f, visionRadius = 14f, botGreed = 6f, careful = true,
        };

        public static RoundSim NewGame(DifficultyProfile profile, int number)
        {
            profile = Svc.Config.difficulty.OnLevelMap(profile, profile.fromLevel); // the map and the enemies the player gets
            var sim = new RoundSim(new RoundSetup
            {
                Mode = RoundMode.Main, Level = profile.fromLevel, Try = 1, Profile = profile, Seed = 1000 + number * 7,
                Simulation = true, MissionsCount = false, GivesProduce = false, AllowRevive = false,
            }, Svc.Config);
            sim.Metrics = new MetricsRecorder(sim);
            return sim;
        }

        /// <summary>One step of a simulated game; a game with no timer stops at simulationMaxSeconds ("time_cap").</summary>
        public static void Step(RoundSim sim)
        {
            sim.Step(1f / 30f);
            if (sim.State != RoundSim.Phase.Ended && sim.Time >= Svc.Config.metrics.simulationMaxSeconds) sim.EndNow(false, "time_cap");
        }

        public static IEnumerator Run(List<DifficultyProfile> profiles, int games, Action<string> progress, Action done)
        {
            if (Running) yield break;
            Running = true;
            foreach (var profile in profiles)
            {
                for (int g = 0; g < games; g++)
                {
                    RoundSim sim;
                    try { sim = NewGame(profile, g); }
                    catch (Exception e) { Debug.LogException(e); break; }
                    int steps = 0;
                    while (sim.State != RoundSim.Phase.Ended)
                    {
                        Step(sim);
                        if (++steps % 300 == 0) yield return null;
                    }
                    progress?.Invoke($"{profile.id}: game {g + 1} of {games}");
                    yield return null;
                }
            }
            Running = false;
            done?.Invoke();
        }
    }
}
