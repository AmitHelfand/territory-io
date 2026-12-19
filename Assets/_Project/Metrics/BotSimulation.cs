using System;
using System.Collections;
using UnityEngine;

namespace TerritoryIO.V2
{
    /// <summary>
    /// Bot simulation mode (PRD Debug tools): plays many games with bots only, using a chosen difficulty
    /// profile, and writes the summaries to metrics/simulation_games.csv (tagged, never mixed with player data).
    /// Bot 1 stands in for the player. Runs a few games per frame so the game doesn't freeze.
    /// </summary>
    public static class BotSimulation
    {
        public static bool Running { get; private set; }

        public static IEnumerator Run(DifficultyProfile profile, int games, Action<string> progress, Action done)
        {
            Running = true;
            int wins = 0;
            for (int g = 0; g < games; g++)
            {
                var setup = new RoundSetup
                {
                    Mode = RoundMode.Main, Level = profile.fromLevel, Try = 1, Profile = profile, Seed = 1000 + g * 7,
                    Simulation = true, MissionsCount = false, GivesProduce = false, AllowRevive = false,
                };
                RoundSim sim;
                try
                {
                    sim = new RoundSim(setup, Svc.Config);
                    sim.Metrics = new MetricsRecorder(sim);
                }
                catch (Exception e) { Debug.LogException(e); break; }
                const float dt = 1f / 30f;
                float cap = profile.roundSeconds > 0 ? profile.roundSeconds : 180f;
                int steps = 0;
                while (sim.State != RoundSim.Phase.Ended)
                {
                    sim.Step(dt);
                    if (sim.Time >= cap) sim.EndNow(false, "timer");
                    if (++steps % 900 == 0) yield return null;
                }
                if (sim.Result.Won) wins++;
                progress?.Invoke($"Simulation {profile.id}: game {g + 1}/{games}, wins {wins}");
                yield return null;
            }
            Running = false;
            done?.Invoke();
        }
    }
}
