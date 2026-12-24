using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace TerritoryIO.V2
{
    /// <summary>
    /// Saves the game records on the phone, in persistentDataPath/metrics (PRD 8):
    ///   games.csv     one row per game, opens in Excel        games.jsonl  the same, read by the review screen and the upload
    ///   logs/(id).txt the event log of each of the last games  current_game.json  the game being played now
    /// Bot simulations go to simulation_games.*, never mixed with the player's games (PRD 11).
    /// </summary>
    public static class MetricsStore
    {
        [Serializable] private class Draft { public GameSummary summary; public List<string> log = new List<string>(); }

        public static string Folder => Path.Combine(Application.persistentDataPath, "metrics");
        public static string CsvPath(bool sim) => Path.Combine(Folder, sim ? "simulation_games.csv" : "games.csv");
        public static string JsonPath(bool sim) => Path.Combine(Folder, sim ? "simulation_games.jsonl" : "games.jsonl");
        private static string LogFolder => Path.Combine(Folder, "logs");
        private static string DraftPath => Path.Combine(Folder, "current_game.json");

        // a session = playing without a break of 30 minutes
        private static string session = "";
        private static int gamesInSession;
        private static DateTime lastActive;

        private static readonly string[] Columns =
        {
            "gameId", "time", "mode", "level", "tryNumber", "firstTry", "buildVersion", "profileId", "tuning", "feedbackVariant", "abGroup",
            "install", "sessionId", "gameInSession", "dayNumber", "replay",
            "won", "reached100", "accumulated100", "endedBy", "shareEnd", "bestShare", "duration", "abandoned",
            "peakFreeDensity", "shareAtPeakDensity", "spawnDistance", "earlyDeath", "earlyDeathCause", "chases", "exposedSeconds",
            "chasesPerMinute", "chaseKills", "chaseKillShare", "roundTimer",
            "deathCause", "deathTime", "landLost", "landLostTiles", "reviveOffered", "reviveTaken", "reviveDeclined", "afterRevive",
            "closeCalls", "closeCallsPerMinute", "largestGain", "largestGainTime", "bigCaptures", "leadChanges",
            "lowestShareBeforeFinalLead", "largestGapBehind", "leadTime", "wonFromBehind",
            "kills", "loops", "events", "eventsPerMinute", "longestQuietGap",
        };

        /// <summary>Fills in who plays and when: install, session, day (PRD FB-6).</summary>
        public static void StartGame(GameSummary s)
        {
            var now = DateTime.UtcNow;
            if (session == "" || (now - lastActive).TotalMinutes > 30)
            {
                session = Guid.NewGuid().ToString("N").Substring(0, 8);
                gamesInSession = 0;
            }
            lastActive = now;
            var d = Svc.Save.Data;
            long unix = Svc.Time.Now;
            if (d.firstGameAt == 0) { d.firstGameAt = unix; Svc.Save.MarkDirty(); }
            s.install = d.installId.Substring(0, 8);
            s.sessionId = session;
            s.gameInSession = ++gamesInSession;
            s.dayNumber = (int)Math.Max(0, unix / 86400 - d.firstGameAt / 86400);
        }

        public static void Write(GameSummary s, List<string> log)
        {
            lastActive = DateTime.UtcNow;
            try
            {
                Directory.CreateDirectory(Folder);
                string json = JsonUtility.ToJson(s);
                File.AppendAllText(JsonPath(s.simulation), json + "\n");
                AppendCsv(CsvPath(s.simulation), json);
                if (s.simulation) return;
                Directory.CreateDirectory(LogFolder);
                File.WriteAllLines(LogPath(s.gameId), log);
                TrimLogs();
                File.Delete(DraftPath);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Territory.io V2 metrics: could not write (" + e.Message + ")");
            }
        }

        private static void AppendCsv(string csv, string json)
        {
            string head = string.Join(",", Columns);
            if (File.Exists(csv))
            {
                string first;
                using (var r = new StreamReader(csv)) first = r.ReadLine();
                // made by an older version with other columns: keep it under another name
                if (first != head) File.Move(csv, csv.Replace(".csv", "_old_" + DateTime.UtcNow.ToString("yyyyMMddHHmmss") + ".csv"));
            }
            var sb = new StringBuilder();
            if (!File.Exists(csv)) sb.AppendLine(head);
            var values = new List<string>();
            foreach (var c in Columns) values.Add(Field(json, c));
            sb.AppendLine(string.Join(",", values));
            File.AppendAllText(csv, sb.ToString());
        }

        private static string Field(string json, string key)
        {
            string k = "\"" + key + "\":";
            int i = json.IndexOf(k, StringComparison.Ordinal);
            if (i < 0) return "";
            i += k.Length;
            int j = i;
            if (j < json.Length && json[j] == '"') { j = json.IndexOf('"', i + 1); return json.Substring(i + 1, j - i - 1).Replace(",", ";"); }
            while (j < json.Length && json[j] != ',' && json[j] != '}') j++;
            return json.Substring(i, j - i);
        }

        // ------------------------------------------------------------------ event logs
        private static string LogPath(string gameId) => Path.Combine(LogFolder, gameId + ".txt");

        public static List<string> ReadLog(string gameId)
        {
            string p = LogPath(gameId);
            return File.Exists(p) ? new List<string>(File.ReadAllLines(p)) : new List<string>();
        }

        private static void TrimLogs()
        {
            var files = new List<FileInfo>(new DirectoryInfo(LogFolder).GetFiles("*.txt"));
            int keep = Mathf.Max(1, Svc.Config.metrics.keepGameLogs);
            if (files.Count <= keep) return;
            files.Sort((a, b) => a.LastWriteTimeUtc.CompareTo(b.LastWriteTimeUtc));
            for (int i = 0; i < files.Count - keep; i++) files[i].Delete();
        }

        // ------------------------------------------------------------------ the game being played now
        public static void KeepDraft(GameSummary s, List<string> log)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(DraftPath, JsonUtility.ToJson(new Draft { summary = s, log = log }));
            }
            catch (Exception e)
            {
                Debug.LogWarning("Territory.io V2 metrics: could not write (" + e.Message + ")");
            }
        }

        /// <summary>At app start: writes the record of a game that was cut off by closing the app (null = there was none).</summary>
        public static GameSummary RecoverDraft()
        {
            try
            {
                if (!File.Exists(DraftPath)) return null;
                var d = JsonUtility.FromJson<Draft>(File.ReadAllText(DraftPath));
                File.Delete(DraftPath);
                if (d?.summary == null || string.IsNullOrEmpty(d.summary.gameId)) return null;
                d.log.Add("         app closed: the game never ended");
                Write(d.summary, d.log);
                return d.summary;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Territory.io V2 metrics: could not read the last game (" + e.Message + ")");
                return null;
            }
        }

        // ------------------------------------------------------------------ reading
        public static List<GameSummary> ReadAll(bool sim)
        {
            var list = new List<GameSummary>();
            string path = JsonPath(sim);
            if (!File.Exists(path)) return list;
            foreach (var line in File.ReadAllLines(path))
            {
                if (!line.Contains("\"format\":" + GameSummary.CurrentFormat)) continue; // empty, or measured the old way
                try { list.Add(JsonUtility.FromJson<GameSummary>(line)); } catch (Exception) { /* a line cut by a crash */ }
            }
            return list;
        }

        /// <summary>Deletes the bot simulation records only (the player's games stay).</summary>
        public static void ClearSimulations()
        {
            File.Delete(CsvPath(true));
            File.Delete(JsonPath(true));
        }
    }
}
