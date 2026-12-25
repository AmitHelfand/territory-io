using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace TerritoryIO.V2
{
    /// <summary>
    /// PRD 11, offline: the records wait on the phone and are sent later. Off while metrics.uploadUrl is empty.
    /// Sends the player's games (never simulations) as {"games":[...]} and remembers how many lines were accepted.
    /// </summary>
    public static class MetricsUploader
    {
        private const int Batch = 50;
        private static bool busy;
        private static float next;
        private static string SentPath => Path.Combine(MetricsStore.Folder, "sent.txt");

        public static int Sent => File.Exists(SentPath) && int.TryParse(File.ReadAllText(SentPath), out int n) ? n : 0;

        public static void Tick(MonoBehaviour runner)
        {
            if (busy || string.IsNullOrEmpty(Svc.Config.metrics.uploadUrl) || !Svc.Online.IsOnline || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 60f;
            runner.StartCoroutine(Send());
        }

        /// <summary>The next records to send, as one JSON text ("" = nothing to send). count = how many lines it covers.</summary>
        public static string NextBatch(out int count)
        {
            count = 0;
            string path = MetricsStore.JsonPath(false);
            if (!File.Exists(path)) return "";
            var lines = File.ReadAllLines(path);
            var part = new List<string>();
            for (int i = Sent; i < lines.Length && count < Batch; i++, count++)
                if (lines[i].StartsWith("{") && lines[i].EndsWith("}")) part.Add(lines[i]);
            return count == 0 ? "" : "{\"games\":[" + string.Join(",", part) + "]}";
        }

        public static void Accepted(int count) => File.WriteAllText(SentPath, (Sent + count).ToString());

        private static IEnumerator Send()
        {
            string body = NextBatch(out int count);
            if (body == "") yield break;
            busy = true;
            using (var req = new UnityWebRequest(Svc.Config.metrics.uploadUrl, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = 15;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success) Accepted(count);
            }
            busy = false;
        }
    }
}
